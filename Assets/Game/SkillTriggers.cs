using System;
using System.Collections.Generic;

// Requests from a multi-target hit share a root ledger while each accepted branch
// retains its own ancestry. The ledger lives as long as that chain's attacks do.
public sealed class SkillChain
{
    internal readonly object Owner;
    internal readonly SkillChain Parent;
    internal readonly int Skill;
    internal readonly HashSet<SkillEventKey> Seen;
    public readonly long Id;

    internal SkillChain(object owner, long id, int skill, SkillChain parent)
    {
        Owner = owner;
        Id = id;
        Skill = skill;
        Parent = parent;
        Seen = parent == null ? new HashSet<SkillEventKey>() : parent.Seen;
    }

    internal bool Contains(int skill)
    {
        for (SkillChain node = this; node != null; node = node.Parent)
            if (node.Skill == skill) return true;
        return false;
    }
}

internal struct SkillEventKey : IEquatable<SkillEventKey>
{
    readonly long eventId;
    readonly int skill;
    readonly object target;

    public SkillEventKey(long eventId, int skill, object target)
    {
        this.eventId = eventId;
        this.skill = skill;
        this.target = target;
    }

    public bool Equals(SkillEventKey other)
    {
        return eventId == other.eventId && skill == other.skill && Equals(target, other.target);
    }

    public override bool Equals(object other)
    {
        return other is SkillEventKey && Equals((SkillEventKey)other);
    }

    public override int GetHashCode()
    {
        unchecked { return (eventId.GetHashCode() * 397 ^ skill) * 397 ^ (target == null ? 0 : target.GetHashCode()); }
    }
}

public sealed class SkillTrigger<T>
{
    public readonly SkillChain Chain;
    public readonly long EventId;
    public readonly int Skill;
    public readonly T Target;
    public readonly int Priority;
    public float ExpiresAt { get; internal set; }
    internal float ReadyWindow;
    public readonly int TargetVersion;
    public readonly bool Free;

    internal SkillTrigger(SkillChain chain, long eventId, int skill, T target,
        int priority, float expiresAt, bool free, float readyWindow, int targetVersion)
    {
        Chain = chain;
        EventId = eventId;
        Skill = skill;
        Target = target;
        Priority = priority;
        ExpiresAt = expiresAt;
        Free = free;
        ReadyWindow = readyWindow;
        TargetVersion = targetVersion;
    }
}

public sealed class SkillTriggers<T>
{
    readonly List<SkillTrigger<T>> pending = new List<SkillTrigger<T>>();
    object owner = new object();
    long lastChain, lastEvent;
    public int Count { get { return pending.Count; } }

    public SkillChain Begin(int sourceSkill) { return new SkillChain(owner, ++lastChain, sourceSkill, null); }
    public long NextEvent() { return ++lastEvent; }

    public bool Enqueue(SkillChain parent, long eventId, int skill, T target,
        int priority, float expiresAt, bool free = false, float readyWindow = 0, int targetVersion = 0)
    {
        if (parent == null || parent.Owner != owner || eventId <= 0 || skill < 0 ||
            float.IsNaN(expiresAt) || float.IsInfinity(expiresAt) || parent.Contains(skill)) return false;
        if (!parent.Seen.Add(new SkillEventKey(eventId, skill, target))) return false;
        var child = new SkillChain(owner, parent.Id, skill, parent);
        pending.Add(new SkillTrigger<T>(child, eventId, skill, target, priority, expiresAt, free, readyWindow, targetVersion));
        return true;
    }

    public bool TryTake(float now, Predicate<SkillTrigger<T>> valid,
        Predicate<SkillTrigger<T>> ready, out SkillTrigger<T> item)
    {
        int best=Find(now,valid,ready,null,out item);
        if(best<0) return false;
        pending.RemoveAt(best);
        return true;
    }

    public int Find(float now, Predicate<SkillTrigger<T>> valid,
        Predicate<SkillTrigger<T>> ready, Comparison<SkillTrigger<T>> compare, out SkillTrigger<T> item)
    {
        int best=-1;
        item=null;
        for(int i=0;i<pending.Count;)
        {
            var candidate=pending[i];
            if(now>=candidate.ExpiresAt || (valid!=null && !valid(candidate)))
            {
                pending.RemoveAt(i);
                continue;
            }
            if(ready==null || ready(candidate))
            {
                if(ready!=null && candidate.ReadyWindow>0)
                {
                    candidate.ExpiresAt=now+candidate.ReadyWindow;
                    candidate.ReadyWindow=0;
                }
                if(best<0 || candidate.Priority>item.Priority ||
                   (candidate.Priority==item.Priority && compare!=null && compare(candidate,item)<0))
                {best=i; item=candidate;}
            }
            i++;
        }
        return best;
    }
    // Spending one opportunity drops its alternatives but keeps the accepted branch
    // in this room's event ledger. Only room teardown invalidates its ownership.
    public void DiscardPending() { pending.Clear(); }

    public void Clear()
    {
        pending.Clear();
        owner = new object(); // Late events from the old room cannot enqueue into the new room.
    }
}
