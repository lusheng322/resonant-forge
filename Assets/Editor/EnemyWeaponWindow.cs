using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

internal sealed class EnemyWeaponWindow : EditorWindow
{
    private const string AssetPath = "Assets/Resources/EnemyWeaponSockets.asset";
    private const string HammerAssetPath = "Assets/Resources/PlayerHammerPoses.asset";
    private enum Role { 轻敌短斧, 重敌长锤, 玩家落砧锤 }
    private enum Mode { 待机, 攻击预览 }
    private enum Manipulator { 移动, 旋转, 缩放 }

    [SerializeField] private Role role = Role.重敌长锤;
    [SerializeField] private Mode mode = Mode.攻击预览;
    [SerializeField] private Manipulator manipulator;
    [SerializeField] private float phase = Enemy.StrikeClipPhase;
    [SerializeField] private int hammerFrame = Fighter.SlamStrikeFrame;
    private EnemyWeaponSockets settings;
    private PlayerHammerPoses hammerPoses;
    private Scene previewScene;
    private GameObject previewRoot;
    private EnemyWeaponSceneView previewView;
    private ForgeArtActor actor;
    private VisualElement attackControls;
    private VisualElement hammerControls;
    private EnumField roles;
    private EnumField modes;
    private DropdownField manipulators;
    private Slider timeline;
    private SliderInt hammerTimeline;
    private Button deleteKey;
    private Label status;

    private bool Heavy => role == Role.重敌长锤;
    private bool PlayerHammer => role == Role.玩家落砧锤;
    private float HammerPhase => (float)hammerFrame / PlayerHammerPoses.LastFrame;
    private UnityEngine.Object EditedSettings => PlayerHammer ? (UnityEngine.Object)hammerPoses : settings;
    private bool Attacking => mode == Mode.攻击预览;

    [MenuItem("鸣炉/敌人武器姿势")]
    private static void Open() => GetWindow<EnemyWeaponWindow>("武器姿势").Show();

    [MenuItem("鸣炉/玩家落砧锤姿势")]
    private static void OpenHammer()
    {
        var window = GetWindow<EnemyWeaponWindow>("武器姿势");
        if (window.roles != null) window.roles.value = Role.玩家落砧锤;
        else window.role = Role.玩家落砧锤;
        window.Show();
    }

    private void OnEnable()
    {
        SceneView.beforeSceneGui += ConfigurePreviewRendering;
        SceneView.duringSceneGui += DrawSocket;
        Undo.undoRedoPerformed += Refresh;
        EditorApplication.playModeStateChanged += PlayModeChanged;
    }

    private void OnDisable()
    {
        SceneView.beforeSceneGui -= ConfigurePreviewRendering;
        SceneView.duringSceneGui -= DrawSocket;
        Undo.undoRedoPerformed -= Refresh;
        EditorApplication.playModeStateChanged -= PlayModeChanged;
        ClosePreview();
        if (previewView) previewView.Close();
    }

    public void CreateGUI()
    {
        if (!settings) settings = AssetDatabase.LoadAssetAtPath<EnemyWeaponSockets>(AssetPath);
        if (!settings)
        {
            settings = CreateInstance<EnemyWeaponSockets>();
            AssetDatabase.CreateAsset(settings, AssetPath);
        }

        var panel = new ScrollView();
        panel.style.paddingLeft = 10;
        panel.style.paddingRight = 10;
        panel.style.paddingTop = 8;
        rootVisualElement.Clear();
        rootVisualElement.Add(panel);

        roles = new EnumField("角色武器", role);
        roles.RegisterValueChangedCallback(evt => { role = (Role)evt.newValue; RebuildPreview(); });
        panel.Add(roles);
        modes = new EnumField("预览动作", mode);
        modes.RegisterValueChangedCallback(evt => { mode = (Mode)evt.newValue; Refresh(); });
        panel.Add(modes);
        manipulators = new DropdownField("场景手柄");
        manipulators.RegisterValueChangedCallback(evt =>
        {
            if (System.Enum.TryParse(evt.newValue, out Manipulator value)) manipulator = value;
            SceneView.RepaintAll();
        });
        panel.Add(manipulators);

        attackControls = new VisualElement();
        panel.Add(attackControls);
        timeline = new Slider("攻击进度", 0f, 1f) { showInputField = true };
        timeline.RegisterValueChangedCallback(evt => SetPhase(evt.newValue));
        attackControls.Add(timeline);
        attackControls.Add(new Button(() => SetPhase(Enemy.StrikeClipPhase)) { text = "跳到伤害帧" });

        hammerControls = new VisualElement();
        panel.Add(hammerControls);
        hammerTimeline = new SliderInt("落砧锤帧（24 fps）", 0, PlayerHammerPoses.LastFrame) { showInputField = true };
        hammerTimeline.RegisterValueChangedCallback(evt => SetHammerFrame(evt.newValue));
        hammerControls.Add(hammerTimeline);
        hammerControls.Add(new Button(() => SetHammerFrame(Fighter.SlamStrikeFrame)) { text = "跳到第 26 帧（伤害）" });
        deleteKey = new Button(DeleteHammerKey) { text = "删除当前帧关键帧" };
        hammerControls.Add(deleteKey);

        panel.Add(new Button(FrameActor) { text = "定位预览角色" });
        panel.Add(new Button(() => EditSocket(EnemyWeaponSockets.Mount.Default)) { text = "当前姿势恢复默认挂点" });
        panel.Add(new Button(() => { if (EditedSettings) AssetDatabase.SaveAssetIfDirty(EditedSettings); }) { text = "保存武器姿势" });
        status = new Label { style = { whiteSpace = WhiteSpace.Normal } };
        panel.Add(status);
        RebuildPreview();
    }

    private void PlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode) ClosePreview();
        if (change == PlayModeStateChange.EnteredEditMode && settings) RebuildPreview();
    }

    private void RebuildPreview()
    {
        ClosePreview();
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
        {
            previewScene = EditorSceneManager.NewPreviewScene();
            previewRoot = EditorUtility.CreateGameObjectWithHideFlags("武器姿势预览", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(previewRoot, previewScene);
            previewRoot.transform.localScale = Vector3.one * (PlayerHammer ? 1f : Heavy ? 1.18f : .92f);
            var light = EditorUtility.CreateGameObjectWithHideFlags("预览灯光", HideFlags.HideAndDontSave, typeof(Light));
            SceneManager.MoveGameObjectToScene(light, previewScene);
            light.transform.rotation = Quaternion.Euler(45f, -25f, 0f);
            light.GetComponent<Light>().type = LightType.Directional;
            if (PlayerHammer)
            {
                if (!hammerPoses) hammerPoses = AssetDatabase.LoadAssetAtPath<PlayerHammerPoses>(HammerAssetPath);
                if (!hammerPoses)
                {
                    hammerPoses = CreateInstance<PlayerHammerPoses>();
                    AssetDatabase.CreateAsset(hammerPoses, HammerAssetPath);
                }
                actor = ForgeArtActor.Create(previewRoot.transform, "KnightSample", 1.78f, player: true, preview: true);
                if (actor)
                {
                    actor.SetSwordVisible(false);
                    actor.MountSlamHammer();
                }
            }
            else
            {
                actor = ForgeArtActor.Create(previewRoot.transform, Heavy ? "Skeleton_Warrior" : "Skeleton_Minion",
                    Heavy ? 1.9f : 1.62f, settings: settings, preview: true);
            }
            FrameActor();
        }
        Refresh();
    }

    private void ClosePreview()
    {
        if (actor) actor.ReleaseAnimation();
        actor = null;
        if (previewView) previewView.UseScene(default);
        if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
        previewScene = default;
        previewRoot = null;
    }

    private void FrameActor()
    {
        if (!previewRoot) return;
        if (!previewView)
        {
            previewView = CreateInstance<EnemyWeaponSceneView>();
            previewView.titleContent = new GUIContent("武器挂点 · 场景");
            previewView.Show();
        }
        previewView.UseScene(previewScene);
        previewView.Frame(new Bounds(previewRoot.transform.position + Vector3.up * (PlayerHammer ? 1.3f : 1f),
            Vector3.one * (PlayerHammer ? 3.8f : 2.9f)), false);
    }

    private void SetPhase(float value)
    {
        phase = Mathf.Clamp01(value);
        Refresh();
    }

    private void Refresh()
    {
        if (!settings || timeline == null) return;
        modes.style.display = PlayerHammer ? DisplayStyle.None : DisplayStyle.Flex;
        if (PlayerHammer && manipulator == Manipulator.缩放) manipulator = Manipulator.移动;
        manipulators.choices = PlayerHammer ? new() { "移动", "旋转" } : new() { "移动", "旋转", "缩放" };
        manipulators.SetValueWithoutNotify(manipulator.ToString());
        hammerControls.style.display = PlayerHammer ? DisplayStyle.Flex : DisplayStyle.None;
        attackControls.style.display = !PlayerHammer && Attacking ? DisplayStyle.Flex : DisplayStyle.None;
        timeline.SetValueWithoutNotify(phase);
        hammerTimeline.SetValueWithoutNotify(hammerFrame);
        if (!actor || !actor.WeaponSocket)
        {
            status.text = EditorApplication.isPlayingOrWillChangePlaymode ? "退出 Play 模式后可编辑。" : "预览未能加载角色或武器挂点。";
            return;
        }

        if (PlayerHammer)
        {
            actor.PresentSlamHammer(HammerPhase, hammerPoses);
            bool keyed = hammerPoses.HasKey(hammerFrame);
            deleteKey.SetEnabled(keyed);
            status.text = $"第 {hammerFrame} 帧 · {(keyed ? "有关键帧" : "插值预览")}。拖动手柄会记录当前帧，播放时在关键帧间插值。";
            SceneView.RepaintAll();
            return;
        }
        actor.SetWeaponSocket(settings.Get(Heavy));
        if (Attacking) actor.EnemyAttack(Heavy, phase * actor.EnemyAttackDuration(Heavy));
        else actor.Pose("Idle", 0f);
        status.text = "选择移动、旋转或缩放，再拖动右手 Socket 的手柄。设置用于这个敌人的全部动作。";
        SceneView.RepaintAll();
    }

    private void SetHammerFrame(int value)
    {
        hammerFrame = Mathf.Clamp(value, 0, PlayerHammerPoses.LastFrame);
        Refresh();
    }

    private void DeleteHammerKey()
    {
        if (!PlayerHammer || !hammerPoses.HasKey(hammerFrame)) return;
        Undo.RecordObject(hammerPoses, "删除落砧锤关键帧");
        hammerPoses.RemoveKey(hammerFrame);
        EditorUtility.SetDirty(hammerPoses);
        Refresh();
    }

    private void DrawSocket(SceneView view)
    {
        if (view != previewView || !actor || !actor.WeaponSocket || EditorApplication.isPlayingOrWillChangePlaymode) return;
        Transform socket = actor.WeaponSocket;
        using (new Handles.DrawingScope(Color.cyan))
            Handles.Label(socket.position, "右手 WeaponSocket");
        var axes = Tools.pivotRotation == PivotRotation.Local ? socket.rotation : Quaternion.identity;
        var mount = PlayerHammer ? hammerPoses.Sample(HammerPhase) : settings.Get(Heavy);
        EditorGUI.BeginChangeCheck();
        switch (manipulator)
        {
            case Manipulator.移动:
                Vector3 position = Handles.PositionHandle(socket.position, axes);
                mount.position = actor.WeaponSocketPositionFromWorld(position);
                break;
            case Manipulator.旋转:
                Quaternion rotation = Handles.RotationHandle(socket.rotation, socket.position);
                mount.rotation = Quaternion.Inverse(socket.parent.rotation) * rotation;
                break;
            case Manipulator.缩放:
                if (!PlayerHammer)
                    mount.scale = Handles.ScaleHandle(mount.scale, socket.position, socket.rotation, HandleUtility.GetHandleSize(socket.position));
                break;
        }
        if (EditorGUI.EndChangeCheck()) EditSocket(mount);
    }

    private void EditSocket(EnemyWeaponSockets.Mount mount)
    {
        if (!actor || !actor.WeaponSocket || !EditedSettings) return;
        Undo.RecordObject(EditedSettings, "调整武器挂点");
        if (PlayerHammer) hammerPoses.SetKey(hammerFrame, mount);
        else settings.Set(Heavy, mount);
        EditorUtility.SetDirty(EditedSettings);
        Refresh();
    }

    private void ConfigurePreviewRendering(SceneView view)
    {
        if (view == previewView && previewScene.IsValid()) previewView.ApplySceneCullingMask();
    }

    internal static void CheckPreviewWindow(EnemyWeaponSockets testSettings)
    {
        var window = CreateInstance<EnemyWeaponWindow>();
        try
        {
            window.settings = testSettings;
            window.role = Role.重敌长锤;
            window.CreateGUI();
            window.CheckSocket(true);
            window.CapturePreview("WeaponSocket-heavy.png");
            window.role = Role.轻敌短斧;
            window.RebuildPreview();
            window.CheckSocket(false);
            window.CapturePreview("WeaponSocket-light.png");
        }
        finally { DestroyImmediate(window); }
    }

    internal static void CheckHammerWindow(bool capture)
    {
        var window = CreateInstance<EnemyWeaponWindow>();
        var poses = CreateInstance<PlayerHammerPoses>();
        var enemySettings = CreateInstance<EnemyWeaponSockets>();
        try
        {
            window.settings = enemySettings;
            window.hammerPoses = poses;
            window.role = Role.玩家落砧锤;
            window.CreateGUI();
            var actor = window.actor;
            if (!actor || !actor.WeaponSocket || actor.WeaponSocket.parent != actor.RightGrip)
                throw new System.InvalidOperationException("Player hammer preview is missing the right-hand mount.");
            Transform model = actor.WeaponSocket.GetChild(0);
            float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    float height = model.InverseTransformPoint(filter.transform.TransformPoint(vertex)).y;
                    bottom = Mathf.Min(bottom, height);
                    top = Mathf.Max(top, height);
                }
            }
            float length = (top - bottom) * Mathf.Abs(model.lossyScale.y);
            if (Mathf.Abs(length - 1.8f) > .02f)
                throw new System.InvalidOperationException($"Long hammer expected 1.80 units, got {length:F3}.");
            window.SetHammerFrame(Fighter.SlamStrikeFrame);
            Vector3 desired = actor.WeaponSocket.position + Vector3.right * .12f;
            var key = EnemyWeaponSockets.Mount.Default;
            key.position = actor.WeaponSocketPositionFromWorld(desired);
            key.rotation = Quaternion.Euler(12f, 24f, -16f);
            window.EditSocket(key);
            if (!poses.HasKey(Fighter.SlamStrikeFrame) ||
                Vector3.Distance(desired, actor.WeaponSocket.position) > .001f ||
                Quaternion.Angle(key.rotation, actor.WeaponSocket.localRotation) > .1f)
                throw new System.InvalidOperationException("Scene edits did not round trip to the player hammer key.");
            window.SetHammerFrame(13);
            if (Vector3.Distance(poses.Sample(window.HammerPhase).position, key.position * .5f) > .001f ||
                Quaternion.Angle(actor.WeaponSocket.localRotation, Quaternion.SlerpUnclamped(Quaternion.identity, key.rotation, .5f)) > .1f)
                throw new System.InvalidOperationException("The player hammer did not interpolate between frames.");
            window.SetHammerFrame(Fighter.SlamStrikeFrame);
            window.DeleteHammerKey();
            if (poses.HasKey(Fighter.SlamStrikeFrame) || actor.WeaponSocket.localPosition.sqrMagnitude > .000001f)
                throw new System.InvalidOperationException("Deleting the player hammer key did not restore the preview.");
            if (capture)
            {
                window.SetHammerFrame(15);
                window.CapturePreview("LongHammer-editor-windup.png");
                window.SetHammerFrame(Fighter.SlamStrikeFrame);
                window.CapturePreview("LongHammer-editor-impact.png");
            }
            Debug.Log("LONG HAMMER PASS 1.80-unit mesh, right-hand mount, keyframe creation, interpolation and removal.");
        }
        finally
        {
            DestroyImmediate(window);
            DestroyImmediate(poses);
            DestroyImmediate(enemySettings);
        }
    }

    private void CheckSocket(bool heavy)
    {
        if (!actor || !actor.EnemyWeapon || !actor.WeaponSocket || !previewView || previewView.camera.scene != previewScene)
            throw new System.InvalidOperationException("Scene preview failed to mount the enemy weapon.");
        var existing = settings.Get(heavy);
        Vector3 desired = actor.WeaponSocket.position + Vector3.right * .12f;
        var desiredMount = existing;
        desiredMount.position = actor.WeaponSocketPositionFromWorld(desired);
        desiredMount.rotation = Quaternion.Euler(12f, 24f, -16f);
        desiredMount.scale = Vector3.one * 1.2f;
        Vector3 originalScale = actor.WeaponSocket.localScale;
        EditSocket(desiredMount);
        if (Vector3.Distance(desired, actor.WeaponSocket.position) > .001f ||
            Quaternion.Angle(desiredMount.rotation, actor.WeaponSocket.localRotation) > .1f ||
            Vector3.Distance(originalScale * 1.2f, actor.WeaponSocket.localScale) > .0001f)
            throw new System.InvalidOperationException("Scene handle edits did not round trip to the socket.");
        EditSocket(existing);
    }

    private void CapturePreview(string filename)
    {
        Camera camera = previewView.camera;
        camera.overrideSceneCullingMask = SceneCullingMasks.MainStageSceneViewObjects;
        camera.cullingMask = 0;
        ConfigurePreviewRendering(previewView);
        Vector3 focus = previewRoot.transform.position + Vector3.up * 1.05f;
        Vector3 offset = PlayerHammer ? new Vector3(-3.8f, .8f, 2.1f) : new Vector3(2f, .6f, 3.4f);
        camera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(37, 61, 83, 255);
        camera.orthographic = true;
        camera.orthographicSize = PlayerHammer ? 1.85f : 1.4f;
        var target = RenderTexture.GetTemporary(640, 480, 24, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            var scene = image.GetPixels32();
            previewRoot.SetActive(false);
            camera.Render();
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            var empty = image.GetPixels32();
            int visible = 0;
            for (int i = 0; i < scene.Length; i++)
            {
                int difference = Mathf.Abs(scene[i].r - empty[i].r) + Mathf.Abs(scene[i].g - empty[i].g) +
                    Mathf.Abs(scene[i].b - empty[i].b);
                if (difference > 16) visible++;
            }
            if (visible < 1000)
                throw new System.InvalidOperationException($"Scene view rendered only {visible} pixels of the preview actor.");
            image.SetPixels32(scene);
            System.IO.Directory.CreateDirectory("Logs");
            System.IO.File.WriteAllBytes(System.IO.Path.Combine("Logs", filename), image.EncodeToPNG());
            Debug.Log($"WEAPON AUTHORING PASS {filename} renders {visible} actor pixels");
        }
        finally
        {
            previewRoot.SetActive(true);
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            DestroyImmediate(image);
        }
    }
}

internal sealed class EnemyWeaponSceneView : SceneView
{
    internal void UseScene(Scene scene)
    {
        customScene = scene;
        ApplySceneCullingMask();
    }

    internal void ApplySceneCullingMask()
    {
        if (!camera) return;
        if (!customScene.IsValid())
        {
            camera.overrideSceneCullingMask = 0;
            return;
        }
        camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(customScene);
        camera.cullingMask = ~0;
    }
}
