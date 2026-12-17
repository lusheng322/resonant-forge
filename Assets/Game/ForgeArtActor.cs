using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>Samples the imported skeleton from the existing combat clock.</summary>
public sealed class ForgeArtActor : MonoBehaviour
{
    internal enum Gait { Idle, Walk, Run }

    internal const string Folder = "ActionSample/";
    internal const string GreatswordSlam = "Melee_2H_Slam";
    private static readonly Vector3 SlamGripAxis = new Vector3(-.22f, .975f, 0f);
    private readonly Dictionary<string, AnimationClip> clips = new();
    private AnimationMixerPlayable mixer;
    private AnimationClipPlayable playable;
    private AnimationClipPlayable previous;
    private PlayableGraph graph;
    private AnimationClip current;
    private int slot;
    private float blend;
    private bool locomotion;
    private Transform motionRoot;
    private Transform swordModel;
    private Transform slamHammer;
    private PlayerHammerPoses hammerPoses;
    internal Transform RightGrip { get; private set; }
    internal Transform LeftGrip { get; private set; }
    internal Transform WeaponSocket { get; private set; }
    internal Transform EnemyWeapon { get; private set; }
    private float WeaponEditScale => Mathf.Abs(transform.lossyScale.x);
    private Vector3 motionOrigin;
    private TrailRenderer trail;
    private ForgeReverseGrip reverseGrip;
    private ForgeParryPose parryPose;
    private Renderer parryBlade;

    internal bool ReverseGripReady => reverseGrip != null && reverseGrip.Ready;
    internal Transform Head { get; private set; }
    internal string ActiveClip { get; private set; }
    internal float ActiveClipTime { get; private set; }
    internal static string EnemyAttackClip(bool heavy) => heavy ? "2H_Melee_Attack_Chop" : "1H_Melee_Attack_Chop";
    internal float EnemyAttackDuration(bool heavy) => clips.TryGetValue(EnemyAttackClip(heavy), out var clip) ? clip.length : 0f;
    internal float GreatswordSlamDuration => clips.TryGetValue(GreatswordSlam, out var clip) ? clip.length : 0f;

    internal static ForgeArtActor Create(Transform visual, string name, float height, bool player = false,
        EnemyWeaponSockets settings = null, bool preview = false)
    {
        GameObject source = Resources.Load<GameObject>(Folder + name);
        Material material = Resources.Load<Material>(Folder + name + "Palette");
        if (!source || !material)
        {
            Debug.LogError($"ART missing model or material: {name}");
            return null;
        }

        Renderer[] placeholders = visual.GetComponentsInChildren<Renderer>();
        GameObject model = Instantiate(source, visual, false);
        var actor = model.AddComponent<ForgeArtActor>();
        var animator = model.GetComponent<Animator>();
        if (!animator) animator = model.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var body = model.GetComponentsInChildren<Renderer>();
        if (body.Length == 0)
        {
            Debug.LogError($"ART no renderers: {name}");
            if (preview) DestroyImmediate(model); else Destroy(model);
            return null;
        }

        float bottom = float.PositiveInfinity;
        float top = float.NegativeInfinity;
        Transform sword = null, axe = null, rightHand = null;
        foreach (Renderer mesh in body)
        {
            mesh.sharedMaterial = material;
            // Ignore accessories when measuring the body at bind pose.
            if (mesh is SkinnedMeshRenderer || mesh.name.EndsWith("_Body", StringComparison.Ordinal))
            {
                bottom = Mathf.Min(bottom, mesh.bounds.min.y);
                top = Mathf.Max(top, mesh.bounds.max.y);
            }
            if (player && mesh.name == "1H_Sword") sword = mesh.transform;
            if (mesh.name == "Skeleton_Axe") axe = mesh.transform;
        }

        if (!(top > bottom))
        {
            bottom = float.PositiveInfinity;
            top = float.NegativeInfinity;
            foreach (Renderer mesh in body)
            {
                bottom = Mathf.Min(bottom, mesh.bounds.min.y);
                top = Mathf.Max(top, mesh.bounds.max.y);
            }
        }

        float size = (top - bottom) / Mathf.Abs(visual.lossyScale.y);
        float scale = height / Mathf.Max(.1f, size);
        model.transform.localScale = Vector3.one * scale;
        model.transform.localPosition = Vector3.up * ((visual.position.y - bottom) / Mathf.Abs(visual.lossyScale.y) * scale);

        actor.graph = PlayableGraph.Create(name);
        actor.graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        actor.mixer = AnimationMixerPlayable.Create(actor.graph, 2);
        var output = AnimationPlayableOutput.Create(actor.graph, name, animator);
        output.SetSourcePlayable(actor.mixer);
        actor.graph.Play();

        foreach (Transform bone in model.GetComponentsInChildren<Transform>())
        {
            if (string.Equals(bone.name, "head", StringComparison.OrdinalIgnoreCase)) actor.Head = bone;
            if (bone.name == "handslot.r") rightHand = bone;
            if (player && bone.name == "handslot.l") actor.LeftGrip = bone;
            if (!actor.motionRoot && string.Equals(bone.name, "root", StringComparison.OrdinalIgnoreCase))
            {
                actor.motionRoot = bone;
                actor.motionOrigin = bone.localPosition;
            }
        }

        foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(Folder + name))
        {
            const string rigSuffix = "_Rig";
            int end = clip.name.LastIndexOf(rigSuffix, StringComparison.Ordinal);
            if (end <= 0) end = clip.name.Length;
            int separator = clip.name.LastIndexOf('|', end - 1);
            actor.clips[clip.name.Substring(separator + 1, end - separator - 1)] = clip;
        }

        if (!actor.clips.ContainsKey("Idle") || (player && !sword))
        {
            Debug.LogError($"ART import missing Idle or hand sword: {name}. Clips: {string.Join(", ", actor.clips.Keys)}");
            if (preview) DestroyImmediate(model); else Destroy(model);
            return null;
        }

        foreach (Renderer placeholder in placeholders) placeholder.enabled = false;
        if (sword)
        {
            actor.RightGrip = rightHand;
            var slam = Resources.Load<AnimationClip>(Folder + GreatswordSlam);
            if (slam) actor.clips[GreatswordSlam] = slam;
            actor.swordModel=sword;
            actor.AddTrail(sword);
            actor.reverseGrip = ForgeReverseGrip.Create(model.transform,sword);
            actor.parryBlade = sword.GetComponent<Renderer>();
            var chest = Array.Find(model.GetComponentsInChildren<Transform>(), bone => bone.name == "chest");
            if (chest && ForgeReverseGrip.Arm.TryFind(model.transform, ".r", out var parryArm))
                actor.parryPose = new ForgeParryPose(visual, chest, parryArm);
        }
        if (!player) actor.AttachEnemyWeapon(rightHand, axe, name == "Skeleton_Warrior", settings);
        actor.Pose("Idle", 0f);
        Debug.Log($"ART ready {name} renderers={body.Length} clips={actor.clips.Count} sword={sword != null} size={size:F2}");
        return actor;
    }

    internal void Locomotion(Gait gait, float phase)
    {
        string clip = gait == Gait.Idle ? "Idle" : gait == Gait.Walk ? "Walking_A" : "Running_A";
        Sample(clip, Mathf.Repeat(phase, 1f), false, true);
    }

    internal void Pose(string name, float phase, bool swinging = false) => Sample(name, phase, swinging, false);

    internal void EnemyAttack(bool heavy, float seconds)
    {
        string name = EnemyAttackClip(heavy);
        if (clips.TryGetValue(name, out var clip) && clip.length > 0f)
            Sample(name, seconds / clip.length, false, false, preserveClipRoot: true);
    }

    private void Sample(string name, float phase, bool swinging, bool isLocomotion, bool preserveClipRoot = false)
    {
        parryPose?.Restore();
        RestoreGrip();
        if (!clips.TryGetValue(name, out AnimationClip clip))
        {
            name = "Idle";
            clip = clips[name];
        }
        ActiveClip = name;
        if (current != clip)
        {
            EndBlend();
            if (playable.IsValid() && locomotion && isLocomotion)
            {
                previous = playable;
                blend = 0f;
                slot = 1 - slot;
            }
            else if (playable.IsValid())
            {
                graph.Disconnect(mixer, slot);
                graph.DestroyPlayable(playable);
            }
            playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            playable.SetApplyPlayableIK(false);
            playable.SetSpeed(0);
            graph.Connect(playable, 0, mixer, slot);
            current = clip;
        }
        if (!isLocomotion) EndBlend();
        if (previous.IsValid())
        {
            blend = Mathf.Min(1f, blend + Time.deltaTime / .10f);
            mixer.SetInputWeight(1 - slot, 1f - blend);
            mixer.SetInputWeight(slot, blend);
            if (blend >= 1f) EndBlend();
        }
        else mixer.SetInputWeight(slot, 1f);
        locomotion = isLocomotion;
        ActiveClipTime = Mathf.Min(Mathf.Clamp01(phase) * clip.length, Mathf.Max(0, clip.length - .0001f));
        playable.SetTime(ActiveClipTime);
        graph.Evaluate(0);
        if (motionRoot && !preserveClipRoot) motionRoot.localPosition = motionOrigin;
        if (trail) trail.emitting = swinging;
    }

    internal Vector3 ParryBladeCenter => parryBlade ? parryBlade.bounds.center :
        transform.position + transform.forward * .45f + Vector3.up * 1.05f;

    internal void PresentParry(float elapsed, float duration, float window, float contact, bool heavy)
    {
        const float raised = .46f;
        float recovery = contact < 0f ? window : contact + .075f;
        float raise = contact >= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .065f, elapsed));
        float lower = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(recovery, duration, elapsed));
        float phase = Mathf.Lerp(raised * raise, 1f, lower);
        Pose("Block", phase);
        parryPose?.Apply(raise * (1f - lower), contact < 0f ? -1f : elapsed - contact, heavy);
    }

    private void AttachEnemyWeapon(Transform hand, Transform axe, bool heavy, EnemyWeaponSockets settings)
    {
        var hammer = heavy ? Resources.Load<GameObject>(Folder + "WarHammer") : null;
        if (!hand || (heavy ? !hammer : !axe))
        {
            Debug.LogError($"ART missing right-hand socket or enemy weapon: {name}");
            return;
        }

        WeaponSocket = new GameObject("WeaponSocket").transform;
        WeaponSocket.SetParent(hand, false);
        WeaponSocket.localScale = Vector3.one * (WeaponEditScale / Mathf.Abs(hand.lossyScale.x));
        if (heavy)
        {
            // Match the authored two-handed weapon's +Y shaft on the KayKit hand socket.
            Transform alignmentRoot = new GameObject("HammerMount").transform;
            alignmentRoot.SetParent(WeaponSocket, false);
            alignmentRoot.localPosition = Vector3.down * .46f;
            EnemyWeapon = Instantiate(hammer, alignmentRoot, false).transform;
        }
        else
        {
            axe.SetParent(WeaponSocket, true);
            EnemyWeapon = axe;
        }

        settings = settings ? settings : Resources.Load<EnemyWeaponSockets>(EnemyWeaponSockets.ResourcePath);
        SetWeaponSocket(settings ? settings.Get(heavy) : EnemyWeaponSockets.Mount.Default);
    }

    internal void SetWeaponSocket(EnemyWeaponSockets.Mount mount)
    {
        Transform hand = WeaponSocket.parent;
        Vector3 position = hand.InverseTransformVector(hand.rotation * (mount.position * WeaponEditScale));
        WeaponSocket.SetLocalPositionAndRotation(position, mount.rotation);
        WeaponSocket.localScale = mount.scale * (WeaponEditScale / Mathf.Abs(hand.lossyScale.x));
    }

    internal Vector3 WeaponSocketPositionFromWorld(Vector3 position)
    {
        Transform hand = WeaponSocket.parent;
        return Quaternion.Inverse(hand.rotation) * (position - hand.position) / WeaponEditScale;
    }

    private void EndBlend()
    {
        if (!previous.IsValid()) return;
        graph.Disconnect(mixer, 1 - slot);
        mixer.SetInputWeight(1 - slot, 0f);
        graph.DestroyPlayable(previous);
        previous = default;
    }

    internal void PresentReverseGrip(Vector3 facing,float descent,bool swinging)
    {
        Pose("1H_Melee_Attack_Chop",Mathf.Lerp(.24f,.40f,descent),swinging);
        reverseGrip?.Apply(facing,descent);
    }

    internal void RestoreGrip() => reverseGrip?.Restore();

    internal void SetSwordVisible(bool visible)
    {
        if(swordModel) swordModel.gameObject.SetActive(visible);
    }

    internal Transform MountSlamHammer()
    {
        if (slamHammer) return WeaponSocket;
        var model = Resources.Load<GameObject>(Folder + "PlayerSlamHammer");
        if (!RightGrip || !model || !clips.ContainsKey(GreatswordSlam)) return null;

        WeaponSocket = new GameObject("SlamHammerSocket").transform;
        WeaponSocket.SetParent(RightGrip, false);
        SetWeaponSocket(EnemyWeaponSockets.Mount.Default);
        slamHammer = new GameObject("HammerMeshMount").transform;
        slamHammer.SetParent(WeaponSocket, false);
        slamHammer.localRotation = Quaternion.FromToRotation(Vector3.up, SlamGripAxis);
        slamHammer.localScale = Vector3.one / WeaponEditScale;
        Instantiate(model, slamHammer, false);
        hammerPoses = Resources.Load<PlayerHammerPoses>(PlayerHammerPoses.ResourcePath);
        return WeaponSocket;
    }

    internal void PresentSlamHammer(float phase, PlayerHammerPoses poses = null)
    {
        Pose(GreatswordSlam, phase);
        var settings = poses ? poses : hammerPoses;
        SetWeaponSocket(settings ? settings.Sample(phase) : EnemyWeaponSockets.Mount.Default);
    }

    internal void ClearBladeTrail()
    {
        if (!trail) return;
        trail.emitting = false;
        trail.Clear();
    }

    private void AddTrail(Transform sword)
    {
        var tip = new GameObject("Blade trail").transform;
        tip.SetParent(sword, false);
        if (sword.TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh)
        {
            Bounds bounds = mesh.sharedMesh.bounds;
            Vector3 extents = bounds.extents;
            int axis = extents.x > extents.y && extents.x > extents.z ? 0 : extents.y > extents.z ? 1 : 2;
            Vector3 end = bounds.center;
            end[axis] += (Mathf.Abs(bounds.max[axis]) > Mathf.Abs(bounds.min[axis]) ? 1 : -1) * extents[axis] * .68f;
            tip.localPosition = end;
        }
        trail = tip.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = Resources.Load<Material>("ForgeMetal");
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(.37f, .9f, .92f));
        trail.SetPropertyBlock(tint);
        trail.widthMultiplier = .085f;
        trail.time = .115f;
        trail.minVertexDistance = .035f;
        trail.emitting = false;
    }

    internal void ReleaseAnimation()
    {
        if (graph.IsValid()) graph.Destroy();
    }

    private void OnDestroy() => ReleaseAnimation();
}

