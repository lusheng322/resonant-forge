using System;

public sealed partial class Enemy
{
    public enum Control { None, Stagger, Stun, HeavyStun, Airborne, Downed }
}

internal sealed class EnemyControlState
{
    internal const float DownedPosePortion = .53f;
    internal const float HammerAfterhold = .35f;
    public Enemy.Control State { get; private set; }
    public int Episode { get; private set; }
    public float Remaining { get; private set; }
    public float Duration { get; private set; }

    private bool hammerSpent;
    public bool HeldForHammer { get; private set; }
    public bool HammerDownLocked { get; private set; }
    public bool HammerAvailable { get { return !hammerSpent &&
        (State == Enemy.Control.HeavyStun || State == Enemy.Control.Downed); } }

    public void Stun(float baseSeconds, float resistance, float heavyThreshold, float softCap, float hardCap)
    {
        if (baseSeconds <= 0 || State == Enemy.Control.Airborne || HammerDownLocked) return;
        float seconds = baseSeconds * (1f - resistance);
        if (seconds > softCap) seconds = softCap + (seconds - softCap) * .5f;
        seconds = Math.Min(seconds, hardCap);
        if (seconds <= 0 || (State == Enemy.Control.HeavyStun && Remaining >= seconds)) return;
        Enemy.Control next = seconds >= heavyThreshold ? Enemy.Control.HeavyStun : Enemy.Control.Stun;
        Set(next, Math.Max(Remaining, seconds));
    }

    public void Stagger(float seconds)
    {
        if (seconds > 0 && (State == Enemy.Control.None || State == Enemy.Control.Stagger))
            Set(Enemy.Control.Stagger, Math.Max(Remaining, seconds));
    }

    public bool Launch(float seconds)
    {
        if (seconds <= 0 || HammerDownLocked) return false;
        Set(Enemy.Control.Airborne, seconds);
        return true;
    }

    public bool Pin(float seconds)
    {
        if (State != Enemy.Control.Airborne || seconds <= 0) return false;
        Set(Enemy.Control.Downed, seconds);
        return true;
    }

    public void Slam(float seconds)
    {
        if (!HammerDownLocked) Set(Enemy.Control.Downed, seconds);
    }

    public bool TryConsumeHammer()
    {
        if (!HammerAvailable) return false;
        hammerSpent = true;
        return true;
    }

    public bool TryHoldForHammer()
    {
        if (!TryConsumeHammer()) return false;
        HeldForHammer = HammerDownLocked = true;
        Set(Enemy.Control.Downed, HammerAfterhold / DownedPosePortion);
        return true;
    }

    public void ReleaseHammerHold() { HeldForHammer = false; }

    public void Advance(float dt, float downedDuration)
    {
        if (State == Enemy.Control.None || dt <= 0 || HeldForHammer) return;
        Remaining -= dt;
        if (Remaining > 0) return;
        if (State == Enemy.Control.Airborne)
        {
            float overflow = -Remaining;
            Pin(downedDuration);
            Remaining -= overflow;
            if (Remaining > 0) return;
        }
        State = Enemy.Control.None;
        Remaining = 0;
        HammerDownLocked = false;
    }

    private void Set(Enemy.Control next, float seconds)
    {
        if (State == Enemy.Control.None)
        {
            Episode++;
            hammerSpent = false;
        }
        State = next;
        Duration = Remaining = seconds;
    }
}

internal static class EnemyStrike
{
    // Dot is the projection of the full planar target offset onto the unit facing vector.
    public static bool InArc(float distanceSquared, float dot, float radius, float cosineHalfAngle)
    {
        if (distanceSquared > radius * radius) return false;
        return distanceSquared <= .000001f || dot >= Math.Sqrt(distanceSquared) * cosineHalfAngle;
    }
}
