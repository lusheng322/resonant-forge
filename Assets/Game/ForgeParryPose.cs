using UnityEngine;

internal sealed class ForgeParryPose
{
    private readonly Transform body, chest;
    private readonly ForgeReverseGrip.Arm arm;
    private Quaternion chestRotation, shoulderRotation, elbowRotation, handRotation;
    private bool applied;

    internal ForgeParryPose(Transform body, Transform chest, ForgeReverseGrip.Arm arm)
    {
        this.body = body;
        this.chest = chest;
        this.arm = arm;
    }

    internal void Apply(float guard, float age, bool heavy)
    {
        float recoil = age < 0f ? 0f : 1f - Ease(.012f, .047f, age);
        float deflect = age < 0f ? 0f : Ease(.022f, .072f, age) * (1f - Ease(.075f, .138f, age));
        if (guard + recoil + deflect <= 0f) return;

        chestRotation = chest.localRotation;
        shoulderRotation = arm.Upper.localRotation;
        elbowRotation = arm.Elbow.localRotation;
        handRotation = arm.Hand.localRotation;
        applied = true;

        Vector3 right = body.right, forward = body.forward;
        Vector3 grip = arm.Hand.position;
        Quaternion wrist = arm.Hand.rotation;
        float weight = heavy ? 1f : .62f;
        chest.rotation = Quaternion.AngleAxis(20f * deflect - 9f * recoil * weight, Vector3.up) *
            Quaternion.AngleAxis(4f * guard - 10f * recoil * weight, right) * chest.rotation;
        grip += Vector3.up * (.20f * guard) + right * (.31f * deflect + .06f * guard) +
            forward * (.07f * guard + .08f * deflect - .14f * recoil * weight) +
            Vector3.down * (.045f * (deflect + recoil * weight));
        wrist = Quaternion.AngleAxis(48f * deflect - 8f * recoil, Vector3.up) *
            Quaternion.AngleAxis(24f * deflect - 13f * guard, forward) * wrist;
        arm.Reach(grip, right + Vector3.down * .60f, wrist);
    }

    internal void Restore()
    {
        if (!applied) return;
        chest.localRotation = chestRotation;
        arm.Upper.localRotation = shoulderRotation;
        arm.Elbow.localRotation = elbowRotation;
        arm.Hand.localRotation = handRotation;
        applied = false;
    }

    private static float Ease(float from, float to, float age) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, age));
}
