using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class PlayerHammerPoses : ScriptableObject
{
    internal const string ResourcePath = "PlayerHammerPoses";
    internal const int LastFrame = 68;

    [Serializable]
    private struct Key
    {
        public int frame;
        public Vector3 position;
        public Quaternion rotation;

        public EnemyWeaponSockets.Mount Mount => new() { position = position, rotation = rotation, scale = Vector3.one };
    }

    [SerializeField] private List<Key> keys = new();

    internal bool HasKey(int frame) => keys.Exists(key => key.frame == frame);

    internal void SetKey(int frame, EnemyWeaponSockets.Mount mount)
    {
        RemoveKey(frame);
        keys.Add(new Key { frame = frame, position = mount.position, rotation = mount.rotation });
        keys.Sort((a, b) => a.frame.CompareTo(b.frame));
    }

    internal void RemoveKey(int frame) => keys.RemoveAll(key => key.frame == frame);

    internal EnemyWeaponSockets.Mount Sample(float phase)
    {
        float frame = Mathf.Clamp01(phase) * LastFrame;
        Key previous = new() { frame = 0, rotation = Quaternion.identity };
        Key next = new() { frame = LastFrame, rotation = Quaternion.identity };
        foreach (Key key in keys)
        {
            if (key.frame <= frame) previous = key;
            else { next = key; break; }
        }
        if (previous.frame == next.frame) return previous.Mount;
        float t = Mathf.InverseLerp(previous.frame, next.frame, frame);
        return new EnemyWeaponSockets.Mount
        {
            position = Vector3.Lerp(previous.position, next.position, t),
            rotation = Quaternion.Slerp(previous.rotation, next.rotation, t),
            scale = Vector3.one
        };
    }
}
