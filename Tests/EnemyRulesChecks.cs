using System;

// Run with Tests/RunEnemyChecks.ps1 from PowerShell.
internal static class EnemyRulesChecks
{
    private static int passed;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
        passed++;
    }

    private static bool Near(float a, float b) { return Math.Abs(a - b) < .0001f; }

    private static void Main()
    {
        var control = new EnemyControlState();
        control.Stun(1.2f, 0, 1.2f, 2, 3);
        Check(control.State == Enemy.Control.HeavyStun, "threshold includes equality");
        Check(control.TryConsumeHammer(), "heavy stun enables hammer");
        control.Launch(.75f);
        Check(!control.TryConsumeHammer(), "launch in same episode preserves spent hammer");
        control.Stun(4, 0, 1.2f, 2, 3);
        Check(control.State == Enemy.Control.Airborne, "ordinary stun preserves airborne state");
        Check(control.Pin(.5f), "pin converts airborne to downed");
        Check(!control.Pin(.5f) && control.Episode == 1, "grounded pin rejected without new episode");
        control.Advance(.5f, .5f);
        Check(control.State == Enemy.Control.None, "downed state ends on deadline");

        control.Stun(1.2f, .35f, 1.2f, 2, 3);
        Check(control.State == Enemy.Control.Stun && Near(control.Remaining, .78f), "heavy target resistance before classification");
        Check(!control.TryConsumeHammer(), "ordinary stun cannot consume hammer");
        control.Stun(3, 0, 1.2f, 2, 3);
        Check(Near(control.Remaining, 2.5f), "soft cap halves excess duration");
        control.Stun(9, 0, 1.2f, 2, 3);
        Check(Near(control.Remaining, 3), "hard cap");
        control.Stun(.15f, 0, 1.2f, 2, 3);
        Check(control.State == Enemy.Control.HeavyStun && Near(control.Remaining, 3), "short stun preserves remaining heavy stun");
        control.Stagger(.5f);
        Check(control.State == Enemy.Control.HeavyStun && control.Episode == 2, "stagger preserves stronger state");
        control.Advance(3.2f, .5f);
        control.Stagger(2.4f);
        Check(control.State == Enemy.Control.Stagger && !control.TryConsumeHammer(), "stagger duration never grants heavy control");
        control.Launch(.75f);
        Check(!control.TryConsumeHammer(), "airborne reserves execution window before hammer");
        control.Advance(.9f, .5f);
        Check(control.State == Enemy.Control.Downed && Near(control.Remaining, .35f), "natural landing carries frame remainder");
        Check(control.TryConsumeHammer(), "next episode can consume hammer after landing");
        control.Advance(.4f, .5f);
        control.Launch(.75f);
        control.Advance(5f, .5f);
        Check(control.State == Enemy.Control.None, "long frame expires launch and landing");
        control.Stun(-1, 0, 1.2f, 2, 3);
        Check(control.State == Enemy.Control.None, "invalid stun does not start an episode");

        control.Stun(2, 0, 1.2f, 2, 3);
        int hammerEpisode = control.Episode;
        Check(control.TryHoldForHammer() && control.State == Enemy.Control.Downed && control.Episode == hammerEpisode,
            "hammer forces heavy stun into downed and keeps the same control episode");
        control.Advance(5f, .5f);
        Check(!control.Launch(.75f) && control.HeldForHammer && !control.HammerAvailable,
            "the hold freezes the timer and prevents launch and repeat consumption");
        control.ReleaseHammerHold();
        control.Advance(EnemyControlState.HammerAfterhold - .01f, .5f);
        Check(control.State == Enemy.Control.Downed && control.HammerDownLocked &&
            control.Remaining / control.Duration > 1 - EnemyControlState.DownedPosePortion,
            "release keeps the downed pose for the grace period before standing");
        control.Advance(.5f, .5f);
        Check(control.State == Enemy.Control.None && !control.HammerDownLocked && control.Launch(.75f),
            "the target returns to normal control handling after standing");

        Check(EnemyStrike.InArc(4, 2, 2, .5f), "target exactly on outer edge");
        Check(EnemyStrike.InArc(4, 1, 2, .5f), "target exactly on arc edge");
        Check(!EnemyStrike.InArc(4, .99f, 2, .5f), "target just outside angle");
        Check(!EnemyStrike.InArc(4.1f, 2.02f, 2, .5f), "target just outside distance");
        Check(!EnemyStrike.InArc(1, -1, 2, .5f), "target behind attacker");
        Check(EnemyStrike.InArc(0, 0, 2, .5f), "coincident target");
        Console.WriteLine(passed + " checks passed");
    }
}
