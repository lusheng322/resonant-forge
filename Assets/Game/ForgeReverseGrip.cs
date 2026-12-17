using System;
using UnityEngine;

// Retargets only this strike. The arm lengths and sword axes come from the imported rig.
internal sealed class ForgeReverseGrip
{
    private readonly Transform sword;
    private readonly Arm right;
    private readonly Arm left;
    private readonly Vector3 swordPosition;
    private readonly Quaternion swordRotation;
    private readonly Quaternion swordAxes;
    private readonly Quaternion swordToRightHand;
    private readonly Quaternion swordToLeftHand;
    private readonly LineRenderer bladeLight;
    private bool active;

    internal bool Ready { get; private set; }

    private ForgeReverseGrip(Transform sword, Bounds bounds, Arm right, Arm left)
    {
        this.sword = sword;
        this.right = right;
        this.left = left;
        swordPosition = sword.localPosition;
        swordRotation = sword.localRotation;
        swordToRightHand = Quaternion.Inverse(sword.rotation) * right.Hand.rotation;
        swordToLeftHand = Quaternion.Inverse(sword.rotation) * left.Hand.rotation;
        Vector3 size = bounds.size;
        int longest = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
        int shortest = size.x < size.y && size.x < size.z ? 0 : size.y < size.z ? 1 : 2;
        Vector3 blade = Vector3.zero;
        blade[longest] = bounds.center[longest] >= 0 ? 1 : -1;
        Vector3 face = Vector3.zero;
        face[shortest] = 1;
        swordAxes = Quaternion.Inverse(Quaternion.LookRotation(blade, face));
        Vector3 tip = bounds.center;
        tip[longest] = blade[longest] > 0 ? bounds.max[longest] : bounds.min[longest];
        bladeLight = CreateBladeLight(sword, tip);
    }

    internal static ForgeReverseGrip Create(Transform model, Transform sword)
    {
        if (!sword.TryGetComponent(out MeshFilter mesh) || !mesh.sharedMesh ||
            !Arm.TryFind(model, ".r", out Arm right) || !Arm.TryFind(model, ".l", out Arm left))
        {
            Debug.LogError("ART reverse grip requires both arm skeletons and the sword mesh");
            return null;
        }
        return new ForgeReverseGrip(sword, mesh.sharedMesh.bounds, right, left);
    }

    internal void Apply(Vector3 facing, float descent)
    {
        Vector3 across = Vector3.Cross(Vector3.up, facing).normalized;
        Vector3 shoulders = (right.Upper.position + left.Upper.position) * .5f;
        Vector3 handle = shoulders + facing * .34f + Vector3.up * Mathf.Lerp(.10f, -.095f, descent);
        Vector3 rightGrip = handle + Vector3.up * .058f;
        Vector3 leftGrip = handle - Vector3.up * .058f;
        Quaternion down = Quaternion.LookRotation(Vector3.down, facing) * swordAxes;
        right.Reach(rightGrip, across - Vector3.up * .65f, down * swordToRightHand);
        left.Reach(leftGrip, -across - Vector3.up * .65f, down * swordToLeftHand);
        sword.SetPositionAndRotation(handle, down);
        bladeLight.enabled = true;
        Ready = Vector3.Distance(right.Hand.position, rightGrip) < .09f &&
            Vector3.Distance(left.Hand.position, leftGrip) < .09f &&
            Vector3.Dot(sword.TransformDirection(Quaternion.Inverse(swordAxes) * Vector3.forward), Vector3.down) > .96f;
        active = true;
    }

    internal void Restore()
    {
        if (!active) return;
        sword.SetLocalPositionAndRotation(swordPosition, swordRotation);
        bladeLight.enabled = false;
        Ready = active = false;
    }

    private static LineRenderer CreateBladeLight(Transform sword, Vector3 tip)
    {
        var outline = new GameObject("贯地剑光").AddComponent<LineRenderer>();
        outline.transform.SetParent(sword,false);
        outline.useWorldSpace = false;
        outline.sharedMaterial = Resources.Load<Material>("ForgeMetal");
        outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        outline.receiveShadows = false;
        outline.positionCount = 2;
        outline.SetPosition(0,tip*.28f);
        outline.SetPosition(1,tip*1.06f);
        outline.startWidth = .088f;
        outline.endWidth = .025f;
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color",new Color(.44f,1f,1f));
        outline.SetPropertyBlock(tint);
        outline.enabled = false;
        return outline;
    }

    internal readonly struct Arm
    {
        internal readonly Transform Upper, Elbow, Hand;

        private Arm(Transform upper, Transform elbow, Transform hand)
        {
            Upper = upper;
            Elbow = elbow;
            Hand = hand;
        }

        internal static bool TryFind(Transform model, string side, out Arm arm)
        {
            Transform upper = null, elbow = null, hand = null;
            foreach (Transform bone in model.GetComponentsInChildren<Transform>())
            {
                if (string.Equals(bone.name, "upperarm" + side, StringComparison.OrdinalIgnoreCase)) upper = bone;
                if (string.Equals(bone.name, "lowerarm" + side, StringComparison.OrdinalIgnoreCase)) elbow = bone;
                if (string.Equals(bone.name, "hand" + side, StringComparison.OrdinalIgnoreCase)) hand = bone;
            }
            arm = new Arm(upper, elbow, hand);
            return upper && elbow && hand;
        }

        internal void Reach(Vector3 point, Vector3 pole, Quaternion wrist)
        {
            Vector3 origin = Upper.position;
            Vector3 delta = point - origin;
            float upperLength = Vector3.Distance(origin, Elbow.position);
            float lowerLength = Vector3.Distance(Elbow.position, Hand.position);
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upperLength - lowerLength) + .001f,
                upperLength + lowerLength - .001f);
            Vector3 axis = delta.normalized;
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2 * distance);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 elbowDirection = axis * along + Vector3.ProjectOnPlane(pole, axis).normalized * bend;
            Upper.rotation = Quaternion.FromToRotation(Elbow.position - origin, elbowDirection) * Upper.rotation;
            Elbow.rotation = Quaternion.FromToRotation(Hand.position - Elbow.position,
                origin + axis * distance - Elbow.position) * Elbow.rotation;
            Hand.rotation = wrist;
        }
    }
}

