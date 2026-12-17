using System;

static class SkillBuildChecks
{
    static int passed;

    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        passed++;
        Console.WriteLine("PASS " + label);
    }

    static void Build()
    {
        var build = new SkillBuild();
        Check(build.GetForm(0) == Form.Base && !build.Owns(Mod.Pierce), "empty loadout");
        Check(build.Add(Mod.Pierce) && !build.Add(Mod.Pierce), "unique module ownership");
        build.Add(Mod.Relay);
        Check(!build.Has(Mod.Relay), "multi-target relay needs homing");
        build.Add(Mod.Seek);
        Check(build.Has(Mod.Relay), "piercing homing relay active");
        build.Remove(Mod.Pierce);
        Check(!build.Has(Mod.Relay) && build.Owns(Mod.Relay), "relay goes dormant on loss of piercing");
        build.Add(Mod.Orbit);
        build.Add(Mod.WideOrbit);
        build.Add(Mod.Return);
        Check(build.Has(Mod.Return) && build.Has(Mod.WideOrbit), "flying ring can return");
        build.Remove(Mod.Seek);
        Check(!build.Has(Mod.Return) && build.Owns(Mod.Return), "static orbit retains dormant return");
        build.Remove(Mod.Orbit);
        Check(build.Has(Mod.Return) && !build.Has(Mod.WideOrbit), "remove orbit wakes return and sleeps radius");
        build.Add(Mod.ShockLaunch);
        build.Add(Mod.LeapArea);
        Check(!build.Has(Mod.ShockLaunch) && build.Has(Mod.LeapArea), "wave needs a wave shape");
        Check(build.SetForm(0, Form.Spike) && build.Has(Mod.ShockLaunch), "spike activates launch");
        Check(build.SetForm(0, Form.Execute) && build.Has(Mod.ShockLaunch) &&
            build.Has(Mod.LeapArea), "execute replaces spike and retains common upgrades");
        Check(!build.SetForm(1, Form.Execute) && !build.SetForm(3, Form.Spike) &&
            !build.SetForm(4, Form.Echo), "invalid slot or form rejected");
        build.Add(Mod.LongStun);
        build.Add(Mod.LeapStun);
        build.Add(Mod.WideCounter);
        Check(!build.Has(Mod.LongStun) && !build.Has(Mod.WideCounter), "pommel trade and wide counter prerequisites");
        build.Add(Mod.Counter);
        build.SetForm(3, Form.Pommel);
        Check(build.Has(Mod.LongStun) && build.Has(Mod.WideCounter), "pommel trade and wide counter activate");
        build.SetForm(3, Form.Echo);
        Check(!build.Has(Mod.LongStun) && build.Has(Mod.Counter) && build.GetForm(0) == Form.Execute,
            "echo shares only its own form slot");
        build.Add(Mod.Armor);
        build.Add(Mod.Invincible);
        build.Add(Mod.Fusion);
        build.Add(Mod.Pull);
        build.Add(Mod.Swift);
        Check(build.Has(Mod.Armor) && build.Has(Mod.Invincible) && build.Has(Mod.Pull) &&
            !build.Has(Mod.Swift) && !build.Has(Mod.Fusion), "base spin control and defense");
        build.SetForm(2, Form.Channel);
        Check(build.Has(Mod.Swift) && build.Has(Mod.Fusion), "channel activates movement and fusion");
        var copy = new SkillBuild();
        copy.Add(Mod.Blast);
        copy.CopyFrom(build);
        build.SetForm(2, Form.Base);
        build.Remove(Mod.Fusion);
        copy.CopyFrom(copy);
        Check(copy.Has(Mod.Fusion) && !copy.Owns(Mod.Blast) && copy.Owns(Mod.LongStun), "copy snapshots active and dormant upgrades");
        copy.Clear();
        Check(!copy.Owns(Mod.LongStun) && copy.GetForm(3) == Form.Base, "reset clears forms and ownership");
    }

    static void Queue()
    {
        var q = new SkillTriggers<string>();
        var root = q.Begin(3);
        long ev = q.NextEvent();
        SkillTrigger<string> first;
        Check(q.Enqueue(root, ev, 0, "a", 10, 2f, true), "enqueue parry-triggered execution");
        Check(!q.Enqueue(root, ev, 0, "a", 10, 2f), "single event target skill signature");
        Check(q.Enqueue(root, ev, 0, "b", 10, 2f), "one event can affect different targets");
        Check(q.Enqueue(root, ev, 2, "a", 0, 1f), "one event can trigger a second skill");
        Check(!q.Enqueue(root, ev, 3, "a", 4, 2f), "no self-trigger on active root");
        Check(q.TryTake(.5f, null, null, out first) && first.Target == "a" && first.Skill == 0 &&
            first.Free && first.Chain.Id == root.Id && first.EventId == ev, "priority, stable tie and event lineage");
        Check(!q.Enqueue(root, ev, 0, "a", 10, 2f), "dedup survives dequeue");
        Check(!q.Enqueue(first.Chain, q.NextEvent(), 3, "b", 2, 3f, true), "free dispatch cannot recurse through ancestor");
        Check(q.Enqueue(first.Chain, q.NextEvent(), 4, "a", 20, 2f), "execution can trigger hammer");
        Check(q.TryTake(.9f, null, t => t.Skill != 4, out first) && first.Target == "b",
            "unready high priority waits and ready sibling runs");
        Check(q.TryTake(1f, null, null, out first) && first.Skill == 4 && q.Count == 0,
            "hammer dispatched and expired sibling purged");
        q.Enqueue(root, q.NextEvent(), 2, "dead", 0, 3f);
        Check(!q.TryTake(1f, t => t.Target != "dead", null, out first) && q.Count == 0,
            "target revalidation drops stale work");
        q.Enqueue(root, q.NextEvent(), 2, "a", 1, 3f);
        Check(!q.TryTake(2f, null, t => false, out first) && q.Count == 1, "action lock retains request");
        Check(!q.TryTake(3f, null, null, out first) && q.Count == 0, "exact expiry boundary");
        q.Enqueue(root, q.NextEvent(), 2, "a", 1, 5f);
        q.DiscardPending();
        Check(q.Count == 0 && q.Enqueue(root, q.NextEvent(), 4, "b", 0, 5f) &&
            !q.Enqueue(root, ev, 0, "a", 10, 5f), "spent opportunity retains room ledger and event dedup");
        q.Clear();
        Check(q.Count == 0 && !q.Enqueue(root, q.NextEvent(), 0, "a", 0, 5f), "room cleanup rejects delayed old-chain events");
        var next = q.Begin(-1);
        Check(next.Id != root.Id && q.Enqueue(next, q.NextEvent(), 3, "a", 0, 5f), "independent chain can reuse skill");
    }

    public static void Main()
    {
        Build();
        Queue();
        Console.WriteLine("Skill build and trigger checks passed: " + passed);
    }
}
