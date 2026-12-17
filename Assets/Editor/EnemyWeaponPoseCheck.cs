using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class EnemyWeaponPoseCheck
{
    public static void RunWindow()
    {
        var settings = ScriptableObject.CreateInstance<EnemyWeaponSockets>();
        try { EnemyWeaponWindow.CheckPreviewWindow(settings); }
        finally { UnityEngine.Object.DestroyImmediate(settings); }
    }

    public static void Run()
    {
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/EnemyWeaponSocketCheck.asset");
        Scene scene = EditorSceneManager.NewPreviewScene();
        ForgeArtActor actor = null;
        try
        {
            var settings = ScriptableObject.CreateInstance<EnemyWeaponSockets>();
            AssetDatabase.CreateAsset(settings, path);
            var root = EditorUtility.CreateGameObjectWithHideFlags("Weapon Check", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(root, scene);
            actor = ForgeArtActor.Create(root.transform, "Skeleton_Warrior", 1.9f, settings: settings, preview: true);
            Require(actor && actor.EnemyWeapon && actor.WeaponSocket, "heavy enemy loads the source rig, socket and hammer");
            CheckHammerAlignment(root.transform, actor.WeaponSocket);

            float duration = actor.EnemyAttackDuration(true);
            actor.EnemyAttack(true, duration * Enemy.StrikeClipPhase);
            Transform hand = actor.WeaponSocket.parent;
            Pose handPose = new Pose(hand.position, hand.rotation);
            Vector3 target = actor.WeaponSocket.position + Vector3.right * .11f;
            Quaternion oldRotation = actor.EnemyWeapon.rotation;
            JsonUtility.FromJsonOverwrite("{\"heavyPosition\":{\"x\":0.12,\"y\":0,\"z\":0},\"heavyRotation\":{\"x\":0,\"y\":0,\"z\":0,\"w\":0},\"heavyScale\":{\"x\":0,\"y\":0,\"z\":0}}", settings);
            var mount = settings.Get(true);
            Require(Mathf.Abs(mount.position.x - .12f) < .0001f && mount.rotation == Quaternion.identity && mount.scale == Vector3.one,
                $"existing position-only settings keep their offsets with neutral rotation and scale ({mount.position}, {mount.rotation}, {mount.scale})");
            mount.position = actor.WeaponSocketPositionFromWorld(target);
            settings.Set(true, mount);
            actor.SetWeaponSocket(mount);
            actor.EnemyAttack(true, duration * Enemy.StrikeClipPhase);
            Require(Vector3.Distance(actor.WeaponSocket.position, target) < .001f &&
                Quaternion.Angle(oldRotation, actor.EnemyWeapon.rotation) < .1f,
                "scene handle translation changes only the fixed socket position");
            Require(Vector3.Distance(hand.position, handPose.position) < .001f && Quaternion.Angle(hand.rotation, handPose.rotation) < .1f,
                "socket translation does not alter the sampled arm pose");

            Vector3 originalScale = actor.WeaponSocket.localScale;
            mount.rotation = Quaternion.Euler(15f, -30f, 8f);
            mount.scale = new Vector3(1.1f, 1.2f, .9f);
            settings.Set(true, mount);
            actor.SetWeaponSocket(mount);
            actor.EnemyAttack(true, duration * Enemy.StrikeClipPhase);
            Require(Quaternion.Angle(actor.WeaponSocket.localRotation, mount.rotation) < .1f &&
                Vector3.Distance(actor.WeaponSocket.localScale, Vector3.Scale(originalScale, mount.scale)) < .0001f &&
                Vector3.Distance(actor.WeaponSocket.position, target) < .001f,
                "socket rotation and scale apply without shifting the mount");
            Require(Vector3.Distance(hand.position, handPose.position) < .001f && Quaternion.Angle(hand.rotation, handPose.rotation) < .1f,
                "socket rotation and scale leave the source bone pose intact");

            Vector3 localPosition = actor.WeaponSocket.localPosition;
            actor.EnemyAttack(true, duration * .82f);
            Require(actor.ActiveClip == ForgeArtActor.EnemyAttackClip(true) &&
                Mathf.Abs(actor.ActiveClipTime - duration * .82f) < .001f &&
                Vector3.Distance(actor.WeaponSocket.localPosition, localPosition) < .0001f &&
                Quaternion.Angle(actor.WeaponSocket.localRotation, mount.rotation) < .1f,
                "source clip samples at the requested time and preserves the socket through the swing");

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            var copy = ScriptableObject.CreateInstance<EnemyWeaponSockets>();
            try
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(settings), copy);
                var saved = copy.Get(true);
                Require(Vector3.Distance(saved.position, mount.position) < .001f &&
                    Quaternion.Angle(saved.rotation, mount.rotation) < .1f && Vector3.Distance(saved.scale, mount.scale) < .0001f &&
                    copy.Get(false).position == Vector3.zero && copy.Get(false).scale == Vector3.one,
                    "enemy socket positions, rotations and scales serialize independently");
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
        }
        finally
        {
            if (actor) actor.ReleaseAnimation();
            EditorSceneManager.ClosePreviewScene(scene);
            AssetDatabase.DeleteAsset(path);
        }
        RunWindow();
    }

    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException(label);
        Debug.Log("WEAPON SOCKET PASS " + label);
    }

    private static void CheckHammerAlignment(Transform parent, Transform hammerSocket)
    {
        var source = Resources.Load<GameObject>("ActionSample/BarbarianSample");
        var reference = UnityEngine.Object.Instantiate(source, parent, false);
        try
        {
            var axe = Array.Find(reference.GetComponentsInChildren<MeshFilter>(), mesh => mesh.name == "2H_Axe");
            Transform hand = Array.Find(reference.GetComponentsInChildren<Transform>(), bone => bone.name == "handslot.r");
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (Vector3 vertex in axe.sharedMesh.vertices)
            {
                Vector3 local = hand.InverseTransformPoint(axe.transform.TransformPoint(vertex));
                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
            }
            Vector3 size = max - min;
            Vector3 hammerAxis = hammerSocket.InverseTransformDirection(hammerSocket.Find("HammerMount").up);
            Debug.Log($"WEAPON REFERENCE axe in socket: min={min:F3}, max={max:F3}");
            Require(size.y > size.x && size.y > size.z && max.y > -min.y && Vector3.Dot(hammerAxis, Vector3.up) > .99f,
                "fixed hammer shaft follows the original two-handed weapon's hand-slot axis");
        }
        finally { UnityEngine.Object.DestroyImmediate(reference); }
    }
}
