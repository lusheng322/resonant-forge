using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class EnemyWeaponPoses : ScriptableObject
{
    internal const string ResourcePath = "EnemyWeaponPoses";

    [Serializable]
    internal struct Offset
    {
        public Vector3 position;
        public Quaternion rotation;

        public static Offset Identity => new Offset { rotation = Quaternion.identity };

        public static Offset Interpolate(Offset a, Offset b, float t) => new Offset
        {
            position = Vector3.Lerp(a.position, b.position, t),
            rotation = Quaternion.Slerp(a.rotation, b.rotation, t)
        };
    }

    [Serializable]
    internal struct Key
    {
        public float phase;
        public Offset offset;
    }

    [Serializable]
    internal sealed class Weapon
    {
        public Offset carry = Offset.Identity;
        public List<Key> attack = new();

        public Offset Evaluate(float phase)
        {
            var before = new Key { offset = Offset.Identity };
            foreach (var after in attack)
            {
                if (Mathf.Approximately(after.phase, phase)) return after.offset;
                if (after.phase > phase)
                    return Offset.Interpolate(before.offset, after.offset, Mathf.InverseLerp(before.phase, after.phase, phase));
                before = after;
            }
            return Offset.Interpolate(before.offset, Offset.Identity, Mathf.InverseLerp(before.phase, 1f, phase));
        }

        public int KeyAt(float phase) => attack.FindIndex(key => Mathf.Abs(key.phase - phase) < .0005f);

        public void SetKey(float phase, Offset offset)
        {
            int index = KeyAt(phase);
            var key = new Key { phase = phase, offset = offset };
            if (index < 0) attack.Add(key);
            else attack[index] = key;
            attack.Sort((a, b) => a.phase.CompareTo(b.phase));
        }
    }

    [SerializeField] private Weapon scout = new();
    [SerializeField] private Weapon heavy = new();
    [SerializeField] internal Vector3 hammerRightGrip = Vector3.up * .46f;
    [SerializeField] internal Vector3 hammerLeftGrip = Vector3.up * .18f;

    internal Weapon For(bool isHeavy) => isHeavy ? heavy : scout;
}
