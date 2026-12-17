using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// This run owns the intermission and room transitions. The training workbench stays separate.
public sealed class SliceRun : MonoBehaviour
{
    public enum Phase { FirstFight, Reward, SecondFight, ExitOpen, Completed, Defeated }
    public enum Upgrade { None, LaunchSplit, HitSplit }

    static readonly Vector3 EntryPoint = new Vector3(0, 0, -5);
    public static readonly Vector3 ExitPoint = new Vector3(0, 0, 8.8f);
    const float ExitRadius = 1.25f;
    const float GuardTime = 2.5f;

    public Phase Current { get; private set; } = Phase.FirstFight;
    public Upgrade Chosen { get; private set; }
    public bool CanMove => Current == Phase.FirstFight || Current == Phase.SecondFight || Current == Phase.ExitOpen;
    public bool InputPaused => Current == Phase.Reward || confirmFrame == Time.frameCount;
    public string HudState => Current == Phase.Completed ? "Victory" : Current == Phase.Defeated ? "Defeat" : "Playing";

    ForgeArena arena;
    Action<Vector3, bool> spawnEnemy;
    Action resetPlayerAction;
    Action showSecondHall;
    float savedTimeScale, guardUntil;
    int confirmFrame = -1;
    bool guarding, ownsPause;
    GameObject gate;
    RectTransform modal;
    Text notice;
    Font font;
    bool chinese;
    string L(string zh, string en) => chinese ? zh : en;

    public void Init(ForgeArena owner, Action<Vector3, bool> spawn, Action reset, Action secondHall)
    {
        arena = owner;
        spawnEnemy = spawn;
        resetPlayerAction = reset;
        showSecondHall = secondHall;
        arena.Player.transform.position = EntryPoint;
        CreateUI();
        spawnEnemy(Vector3.zero, false);
        spawnEnemy(new Vector3(2.5f, 0, 4), false);
    }

    public void Tick(int alive)
    {
        if (Current == Phase.Completed || Current == Phase.Defeated) return;
        if (arena.Player.Health <= 0)
        {
            Current = Phase.Defeated;
            ResumeTime();
            guarding = false;
            foreach (var enemy in arena.Enemies)
                if (enemy) enemy.enabled = false;
            modal.gameObject.SetActive(false);
            notice.gameObject.SetActive(false);
            if (gate) gate.SetActive(false);
            arena.Sound("lose");
            return;
        }
        switch (Current)
        {
            case Phase.FirstFight:
                if (alive == 0) OpenReward();
                break;
            case Phase.Reward:
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.LeftArrow))
                    TryChoose(Upgrade.LaunchSplit);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.RightArrow))
                    TryChoose(Upgrade.HitSplit);
                break;
            case Phase.SecondFight:
                if (alive == 0)
                {
                    Current = Phase.ExitOpen;
                    MakeGate();
                    ShowNotice(L("出口已开放  ·  进入远端石门前的青色门框", "Exit open  ·  Enter the cyan frame in front of the far gate"));
                    break;
                }
                if (guarding && Time.time >= guardUntil)
                {
                    guarding = false;
                    foreach (var enemy in arena.Enemies)
                        if (enemy && enemy.Alive) enemy.enabled = true;
                    notice.gameObject.SetActive(false);
                }
                break;
            case Phase.ExitOpen:
                TryExit();
                break;
        }
    }

    void OpenReward()
    {
        Current = Phase.Reward;
        // A surviving bolt must never acquire a target in the next encounter.
        foreach (var wave in FindObjectsByType<ForgeWave>(FindObjectsSortMode.None))
        {
            wave.gameObject.SetActive(false);
            Destroy(wave.gameObject);
        }
        savedTimeScale = Time.timeScale;
        Time.timeScale = 0;
        ownsPause = true;
        modal.gameObject.SetActive(true);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    public bool TryChoose(Upgrade choice)
    {
        if (Current != Phase.Reward || Chosen != Upgrade.None || arena.Player.Health <= 0 ||
            (choice != Upgrade.LaunchSplit && choice != Upgrade.HitSplit)) return false;
        Chosen = choice;
        Current = Phase.SecondFight;
        confirmFrame = Time.frameCount;
        if (choice == Upgrade.HitSplit) arena.Player.Build.Add(Mod.Split);
        modal.gameObject.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        ResumeTime();
        arena.ClearEnemies();
        showSecondHall();
        arena.Player.transform.position = EntryPoint;
        resetPlayerAction();
        spawnEnemy(Vector3.zero, true);
        spawnEnemy(new Vector3(-2.6f, 0, 3), false);
        spawnEnemy(new Vector3(2.6f, 0, 3), false);
        // Both routes give the player the same opening sight line while cooldowns continue.
        guarding = true;
        guardUntil = Time.time + GuardTime;
        foreach (var enemy in arena.Enemies) enemy.enabled = false;
        ShowNotice(choice == Upgrade.LaunchSplit
            ? L("已获得发射分裂  ·  按 2 瞄准两敌之间", "Launch split acquired  ·  Aim between foes and press 2")
            : L("已获得命中分裂  ·  按 2 瞄准前排敌人", "Impact split acquired  ·  Aim at the front foe and press 2"));
        return true;
    }

    public bool TryExit()
    {
        if (Current != Phase.ExitOpen || arena.Player.Health <= 0 ||
            (arena.Player.transform.position - ExitPoint).sqrMagnitude > ExitRadius * ExitRadius) return false;
        Current = Phase.Completed;
        notice.gameObject.SetActive(false);
        arena.Sound("win");
        return true;
    }

    void ResumeTime()
    {
        if (!ownsPause) return;
        Time.timeScale = savedTimeScale;
        ownsPause = false;
    }

    void OnDestroy() => ResumeTime();

    void ShowNotice(string message)
    {
        notice.text = message;
        notice.gameObject.SetActive(true);
    }

    void MakeGate()
    {
        gate = new GameObject("筛渣台出口");
        gate.transform.SetParent(transform, false);
        gate.transform.position = ExitPoint;
        var material = Resources.Load<Material>("ForgeMetal");
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(.2f, .78f, .68f));
        tint.SetColor("_EmissionColor", new Color(.05f, .44f, .36f));
        void Beam(Vector3 position, Vector3 scale)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.transform.SetParent(gate.transform, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<Collider>().enabled = false;
            var mesh = part.GetComponent<Renderer>();
            mesh.sharedMaterial = material;
            mesh.SetPropertyBlock(tint);
        }
        Beam(new Vector3(-1.3f, 1.35f, 0), new Vector3(.14f, 2.7f, .26f));
        Beam(new Vector3(1.3f, 1.35f, 0), new Vector3(.14f, 2.7f, .26f));
        Beam(new Vector3(0, 2.7f, 0), new Vector3(2.74f, .14f, .26f));
        Beam(new Vector3(0, .035f, 0), new Vector3(2.6f, .06f, .45f));
    }

    void CreateUI()
    {
        font = arena.GetComponentInChildren<Text>(true).font;
        chinese = font.HasCharacter('炉') && font.HasCharacter('剑');
        if (!EventSystem.current)
        {
            var events = new GameObject("Reward input", typeof(EventSystem), typeof(StandaloneInputModule));
            events.transform.SetParent(transform, false);
            events.GetComponent<EventSystem>().sendNavigationEvents = false;
        }
        var canvas = new GameObject("Slice rewards", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.GetComponent<Canvas>().sortingOrder = 35;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;
        var root = (RectTransform)canvas.transform;
        notice = Label(root, "", new Vector2(0, -97), new Vector2(690, 39), 21, Color.white, TextAnchor.MiddleCenter);
        notice.rectTransform.anchorMin = notice.rectTransform.anchorMax = new Vector2(.5f, 1);
        var shadow = notice.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectColor = Color.black;
        shadow.effectDistance = new Vector2(1,-2);
        notice.gameObject.SetActive(false);
        modal = Box(root, "Reward overlay", Vector2.zero, Vector2.zero, new Color32(9, 18, 22, 224));
        modal.anchorMin = Vector2.zero;
        modal.anchorMax = Vector2.one;
        var content = Box(modal, "Reward panel", Vector2.zero, new Vector2(862, 308), new Color32(27, 43, 48, 255));
        var bronze = new Color32(236, 181, 105, 255);
        Label(content, L("筛渣台  ·  首战奖励", "Sifting floor  ·  First battle reward"), new Vector2(0, 109), new Vector2(770, 47), 31, bronze, TextAnchor.MiddleCenter);
        Label(content, L("选择一种剑气强化，带入第二战", "Choose one wave upgrade for the second battle"), new Vector2(0, 66), new Vector2(770, 35), 21, Color.white, TextAnchor.MiddleCenter);
        Card(content, -201, Upgrade.LaunchSplit, L("1   发射分裂", "1   Launch split"), L("出手即分为两道半伤剑气。\n瞄准两敌之间，覆盖左右两翼。", "Fire two half-damage waves immediately.\nAim between two foes to cover both flanks."));
        Card(content, 201, Upgrade.HitSplit, L("2   命中分裂", "2   Impact split"), L("单道剑气命中首敌，再分出两道。\n先瞄准前排，让子剑气扫向后方。", "One wave strikes the front foe, then splits.\nUse that foe to reach enemies beyond."));
        modal.gameObject.SetActive(false);
    }

    void Card(RectTransform parent, float x, Upgrade choice, string title, string body)
    {
        var r = Box(parent, choice.ToString(), new Vector2(x, -44), new Vector2(383, 148), new Color32(45, 69, 73, 255));
        var b = r.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = r.GetComponent<UnityEngine.UI.Image>();
        var colors = b.colors;
        colors.highlightedColor = new Color(.77f, 1f, .92f);
        colors.pressedColor = new Color(.56f, .83f, .76f);
        b.colors = colors;
        b.onClick.AddListener(() => TryChoose(choice));
        Label(r, title, new Vector2(0, 42), new Vector2(337, 38), 24, new Color32(150, 238, 212, 255), TextAnchor.MiddleLeft);
        Label(r, body, new Vector2(0,-17), new Vector2(337, 87), 18, Color.white, TextAnchor.MiddleLeft);
    }

    static RectTransform Rect(RectTransform parent, string name, Vector2 position, Vector2 size)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f,.5f);
        r.anchoredPosition = position;
        r.sizeDelta = size;
        return r;
    }

    static RectTransform Box(RectTransform parent, string name, Vector2 position, Vector2 size, Color tint)
    {
        var r = Rect(parent, name, position, size);
        r.gameObject.AddComponent<UnityEngine.UI.Image>().color = tint;
        return r;
    }

    Text Label(RectTransform parent, string text, Vector2 position, Vector2 size, int points, Color color, TextAnchor anchor)
    {
        var label = Rect(parent, "Label", position, size).gameObject.AddComponent<UnityEngine.UI.Text>();
        label.font = font;
        label.fontSize = points;
        label.color = color;
        label.alignment = anchor;
        label.text = text;
        label.raycastTarget = false;
        return label;
    }
}
