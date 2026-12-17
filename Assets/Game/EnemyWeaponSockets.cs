using UnityEngine;

public sealed class EnemyWeaponSockets : ScriptableObject
{
    internal const string ResourcePath = "EnemyWeaponSockets";

    [SerializeField, Tooltip("Position relative to the right-hand bone, in character model units.")]
    private Vector3 scoutPosition;
    [SerializeField, Tooltip("Position relative to the right-hand bone, in character model units.")]
    private Vector3 heavyPosition;
    [SerializeField] private Quaternion scoutRotation = Quaternion.identity;
    [SerializeField] private Quaternion heavyRotation = Quaternion.identity;
    [SerializeField] private Vector3 scoutScale = Vector3.one;
    [SerializeField] private Vector3 heavyScale = Vector3.one;

    internal struct Mount
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;

        public static Mount Default => new Mount { rotation = Quaternion.identity, scale = Vector3.one };
    }

    internal Mount Get(bool heavy)
    {
        var rotation = heavy ? heavyRotation : scoutRotation;
        var scale = heavy ? heavyScale : scoutScale;
        return new Mount
        {
            position = heavy ? heavyPosition : scoutPosition,
            rotation = Quaternion.Dot(rotation, rotation) > .0001f ? rotation.normalized : Quaternion.identity,
            scale = scale.x > 0f && scale.y > 0f && scale.z > 0f ? scale : Vector3.one
        };
    }

    internal void Set(bool heavy, Mount mount)
    {
        mount.scale = new Vector3(Mathf.Max(.01f, mount.scale.x), Mathf.Max(.01f, mount.scale.y), Mathf.Max(.01f, mount.scale.z));
        if (heavy)
        {
            heavyPosition = mount.position;
            heavyRotation = mount.rotation;
            heavyScale = mount.scale;
        }
        else
        {
            scoutPosition = mount.position;
            scoutRotation = mount.rotation;
            scoutScale = mount.scale;
        }
    }
}
