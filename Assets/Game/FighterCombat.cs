using System.Collections;
using UnityEngine;

public enum CombatSignal { Launch, AttackInterrupted, ParrySucceeded, Guarded, CounterHit }

public sealed partial class Fighter
{
    public event System.Action<CombatSignal,Enemy,long> CombatEvent;

    void LateUpdate()
    {
        if (Health<=0)
        {
            PresentDeath();
            return;
        }
        if (current==Hammer)
        {
            PresentHammer();
            return;
        }
        if (!art || !arena.Playing || arena.InputPaused) return;
        float moved = Vector3.Distance(artPosition, transform.position);
        artPosition = transform.position;
        artTime += Time.deltaTime;
        if (!Busy)
        {
            float moveSpeed = moved / Mathf.Max(Time.deltaTime, .0001f);
            var gait = moveSpeed < .05f ? ForgeArtActor.Gait.Idle :
                moveSpeed < speed * .55f ? ForgeArtActor.Gait.Walk : ForgeArtActor.Gait.Run;
            artStride += moved / (gait == ForgeArtActor.Gait.Walk ? 1.45f : 2.85f);
            art.Locomotion(gait, gait == ForgeArtActor.Gait.Idle ? artTime : artStride);
            return;
        }

        float progress = Mathf.Clamp01(elapsed / duration);
        switch (current)
        {
            case Dodge:
                art.Pose("Dodge_Forward", progress);
                break;
            case Basic:
                string attack = combo == 0 ? "1H_Melee_Attack_Slice_Diagonal" :
                    combo == 1 ? "1H_Melee_Attack_Slice_Horizontal" : "1H_Melee_Attack_Chop";
                art.Pose(attack, StrikePhase(progress, .31f),
                    progress > .16f && progress < .48f);
                break;
            case 0:
                PresentArtLeap(progress);
                break;
            case 1:
                art.Pose("1H_Melee_Attack_Stab", StrikePhase(progress,.31f),
                    progress > .15f && progress < .5f);
                break;
            case 2:
                art.Pose(IsChannel ? "2H_Melee_Attack_Spinning" : "2H_Melee_Attack_Spin",
                    IsChannel ? Mathf.Repeat(elapsed/.4f,1f) : progress, true);
                break;
            case 3:
                if (IsGuard) art.Pose("Blocking", Mathf.Repeat(progress * 2f, 1f));
                else if (form == Form.Pommel) art.Pose("Block_Attack", progress);
                else art.PresentParry(elapsed, duration, ParryWindow, parryContact, parryHeavy);
                break;
        }
    }

    void BeginDeath()
    {
        diedAt=Time.time;
        deathPoseSettled=false;
        deathStart=rig.localPosition;
        deathFacing=Quaternion.LookRotation(actorFacing);
        if(current==0 && form==Form.Execute && !revealed)
        {
            transform.position=start;
            deathStart=Vector3.zero;
        }
        if(Busy) EndAction();
        triggers.Clear();
        if(art) art.ClearBladeTrail();
    }

    void PresentDeath()
    {
        if(deathPoseSettled) return;
        float elapsed=Time.time-diedAt;
        float buckle=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,.23f,elapsed));
        float fall=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.16f,DeathDuration,elapsed));
        if(art)
        {
            rig.localPosition = Vector3.Lerp(deathStart, Vector3.zero, buckle);
            rig.rotation = deathFacing;
            art.Pose("Death_A", Mathf.Clamp01(elapsed / DeathDuration));
        }
        else
        {
            rig.localPosition=Vector3.Lerp(deathStart,Vector3.up*.27f-actorFacing*.26f,fall);
            rig.rotation=deathFacing*Quaternion.Euler(-12f*buckle-74f*fall,0f,12f*fall);
        }
        deathPoseSettled=elapsed>=DeathDuration;
    }

    private void PresentArtLeap(float progress)
    {
        if (form == Form.Execute)
        {
            if (aborting)
            {
                art.Pose("Jump_Land",progress);
                return;
            }
            if (!revealed) return;
            if (elapsed <= GroundContact+.035f)
            {
                art.PresentReverseGrip(PressFacing, PressDrive, !struck);
            }
            else art.Pose("Jump_Land",Mathf.InverseLerp(GroundContact,PressEnd,elapsed));
            return;
        }
        art.Pose("1H_Melee_Attack_Jump_Chop", StrikePhase(progress, .64f),
            progress > .48f && progress < .8f);
    }

    private static float StrikePhase(float progress,float contact) => progress <= contact
        ? Mathf.Lerp(0,.56f,progress/contact)
        : Mathf.Lerp(.56f,1f,Mathf.InverseLerp(contact,1f,progress));

    void Signal(CombatSignal type,Enemy target,SkillChain source,long eventId)
    {
        CombatEvent?.Invoke(type,target,source.Id);
        switch(type)
        {
            case CombatSignal.AttackInterrupted: Interrupts++; break;
            case CombatSignal.Guarded: GuardBlocks++; break;
            case CombatSignal.CounterHit: Counters++; break;
            case CombatSignal.ParrySucceeded:
                arena.Parries++;
                if(form==Form.Echo) QueueExecution(target,source,eventId,true);
                break;
            case CombatSignal.Launch: QueueExecution(target,source,eventId,false); break;
        }
    }
    void TickAction(float dt)
    {
        elapsed+=dt;
        if (current==0 && form==Form.Execute) { TickPress(); return; }
        if (current==Hammer) { TickHammer(); return; }
        float u=Mathf.Clamp01(elapsed/duration);
        var facing=Quaternion.LookRotation(direction);
        if(current==Dodge) transform.position=Vector3.Lerp(start,landing,u);
        if(current==0)
        {
            float leap=Mathf.Clamp01(u/.64f);
            transform.position=Vector3.Lerp(start,landing,leap);
            rig.localPosition=Vector3.up*(Mathf.Sin(leap*Mathf.PI)*1.5f);
        }
        if(current==2) rig.rotation=art ? facing : facing*Quaternion.Euler(0,IsChannel?elapsed*900:360*u,0);
        if(current==Basic) rig.rotation=art ? facing : facing*Quaternion.Euler(0,Mathf.Lerp(-65,75,u)*(combo==1?-1:1),0);
        weapon.localRotation=Quaternion.Euler(current==3?-55:current==0?-55*(1-u):0,0,0);

        if(IsChannel)
        {
            // Advance whole rotations even if a slow frame crosses two boundaries.
            while(circles<6 && elapsed+.0001f >= (circles+1)*.4f)
            {
                circles++;
                bool final=finishing || circles==6;
                SpinImpact(final,final?22:13);
                if(fused!=null)
                {
                    var offset=Quaternion.Euler(0,circles*60,0)*Vector3.right;
                    arena.Fire(transform.position+offset*1.1f,direction,fused);
                }
                if(final)
                {
                    // The final hit and fused blade resolve before recovery can cancel.
                    struck=true;
                    duration=circles*.4f+.12f;
                    finishing=true;
                    circles=6;
                    break;
                }
            }
            if(finishing && circles==6 && elapsed>=duration) EndAction();
            return;
        }
        if(!struck && u>=(current==0?.64f:.31f))
        {
            struck=true;
            if(current==Basic && combo==2 && arena.Run && arena.Run.Holds(3)) Thunder(transform.position);
            if(current==Basic) arena.Area(transform.position,direction,2.5f,67,combo==2?24:16);
            if(current==0) { LeapImpact(); OnLanding(); }
            if(current==1)
            {
                if(R(18)) Bolts(transform.position,3,24,direction);
                else arena.Fire(transform.position,direction);
            }
            if(current==2) SpinImpact(true,27);
            if(current==3 && form==Form.Pommel)
            {
                var e=arena.SelectTarget(transform.position,direction,2.5f);
                if(e)
                {
                    if(e.Telegraphing) Signal(CombatSignal.AttackInterrupted,e,chain,triggers.NextEvent());
                    e.Hit(13,Build.Has(Mod.LongStun)?1.92f:.28f);
                    arena.Sound("hit");
                }
            }
        }
        if(elapsed>=duration) EndAction();
    }

    void QueueExecution(Enemy target,SkillChain source,long eventId,bool bypass)
    {
        if(Build.GetForm(0)!=Form.Execute || Remaining[0]>0 || !target || !target.Alive) return;
        triggers.Enqueue(source,eventId,0,target,bypass?110:100,float.MaxValue,bypass,bypass?.45f:0,target.LaunchVersion);
    }

    void SpinImpact(bool final,float damage)
    {
        bool hitAny=false;
        float radius=R(22)?4.8f:3.45f;
        bool pull=Build.Has(Mod.Pull);
        bool launch=final && Build.Has(Mod.SpinLaunch);
        long evt=triggers.NextEvent();
        foreach(var e in arena.Enemies)
        {
            if(!e || !e.Alive) continue;
            if(pull && InRange(e,transform.position,4.65f) && e.CurrentControl!=Enemy.Control.Airborne)
                e.Displace(Vector3.MoveTowards(e.transform.position,transform.position,.85f));
            if(!InRange(e,transform.position,radius)) continue;
            hitAny=true;
            e.Hit(damage,0,launch);
            if(launch && e.Alive) Signal(CombatSignal.Launch,e,chain,evt);
        }
        OnSpin(final,hitAny);
        arena.Ripple(transform.position,radius,launch?new Color(1,.67f,.2f):new Color(.18f,.85f,.74f));
    }

    static bool InRange(Enemy e,Vector3 origin,float radius) =>
        Vector3.Distance(e.transform.position,origin)<=radius+(e.Heavy?.7f:.4f);

    void LeapImpact()
    {
        float stun=Build.Has(Mod.LeapStun)?.74f:0;
        bool wide=Build.Has(Mod.LeapArea);
        bool launch=Build.Has(Mod.ShockLaunch);
        Vector3 hit=transform.position;
        if(form==Form.Spike)
        {
            if(wide) arena.Area(hit,direction,2.25f,180,17,stun);
            else
            {
                Enemy direct=arena.SelectTarget(hit,direction,1.5f);
                if(direct) direct.Hit(17,stun);
            }
            StartCoroutine(DelayedShock(hit,chain,launch,stun));
            return;
        }
        if(locked && locked.Alive && InRange(locked,hit,1.8f))
        {
            locked.Hit(39,stun);
        }
        if(wide) LeapSplash(hit,wide,launch,stun);
    }

    void LeapSplash(Vector3 hit,bool wide,bool launch,float stun)
        {
            long evt=triggers.NextEvent();
            foreach(var e in arena.Enemies)
            {
                if(!e || !e.Alive || e==locked || !InRange(e,hit,2.5f)) continue;
                e.Hit(wide?19:0,stun,launch);
                if(launch && e.Alive) Signal(CombatSignal.Launch,e,chain,evt);
            }
            arena.Ripple(hit,2.5f,new Color(1,.67f,.2f));
    }

    IEnumerator DelayedShock(Vector3 origin,SkillChain source,bool launch,float stun)
    {
        yield return new WaitForSeconds(.32f);
        if(!arena.Playing || Health<=0) yield break;
        long evt=triggers.NextEvent();
        foreach(var e in arena.Enemies)
        {
            if(!e || !e.Alive || !InRange(e,origin,3.25f)) continue;
            e.Hit(25,stun,launch);
            if(launch && e.Alive) Signal(CombatSignal.Launch,e,source,evt);
        }
        arena.Ripple(origin,3.25f,new Color(1,.67f,.2f));
        arena.Sound("hit");
    }

    public void Receive(Enemy attacker,float damage)
    {
        if(!arena.Playing || Health<=0 || arena.InputPaused || Time.time<invulnerableUntil) return;
        if(IsGuard)
        {
            Signal(CombatSignal.Guarded,attacker,chain,triggers.NextEvent());
            float prevented=damage*.65f;
            SelfDamage(damage-prevented);
            if(Build.Has(Mod.Counter) && attacker && attacker.Alive) Counter(attacker,prevented*.6f);
            return;
        }
        if(Time.time<parryUntil && Vector3.Angle(direction,attacker.transform.position-transform.position)<=95)
        {
            parryUntil=0;
            parryContact=elapsed;
            parryHeavy=attacker.Heavy;
            if (art) arena.ParrySparks(art.ParryBladeCenter, direction, parryHeavy);
            attacker.Stagger(attacker.Heavy?.48f:.92f,true);
            Signal(CombatSignal.AttackInterrupted,attacker,chain,triggers.NextEvent());
            Signal(CombatSignal.ParrySucceeded,attacker,chain,triggers.NextEvent());
            if(arena.Run)
            {
                OnRiposte();
                if(arena.Run.Rune(10)) Health=Mathf.Min(MaxHealth,Health+6);
                int other=arena.Run.OtherSkill;
                if(other>=0 && arena.Run.Rune(11)) Remaining[other]=Mathf.Max(0,Remaining[other]-2);
            }
            arena.Sound("parry");
            if(Build.Has(Mod.Counter)) Counter(attacker,16);
            return;
        }
        SelfDamage(damage);
        if(current==2 && attacker.Heavy && !Build.Has(Mod.Armor)) EndAction();
    }

    void Counter(Enemy attacker,float damage)
    {
        Signal(CombatSignal.CounterHit,attacker,chain,triggers.NextEvent());
        if(Build.Has(Mod.WideCounter))
            arena.Area(attacker.transform.position,direction,1.85f,180,damage);
        else attacker.Hit(damage);
        arena.Sound("hit");
    }

    internal void Hazard(float damage)
    {
        if(Time.time>=invulnerableUntil) SelfDamage(damage);
    }

    internal void Scorch()
    {
        if(Time.time>=invulnerableUntil) SelfDamage(16);
    }

    public void SelfDamage(float damage)
    {
        if(!arena.Playing || arena.InputPaused || damage<=0 || Health<=0) return;
        if(current==2 && Build.Has(Mod.Invincible)) return;
        if(arena.Run && current==2 && Build.Has(Mod.Armor)) damage*=.55f;
        float absorbed=Mathf.Min(Shield,damage);
        Shield-=absorbed;
        if(absorbed>0 && Shield<=0 && arena.Run.Holds(7)) Push(transform.position);
        if(arena.Run && arena.Run.Holds(2) && !savedOnce && damage-absorbed>=Health)
        {
            savedOnce=true;
            Health=1;
            invulnerableUntil=Time.time+1.6f;
            arena.Ripple(transform.position,3,Fire);
            return;
        }
        Health=Mathf.Max(0,Health-(damage-absorbed));
        if(Health<=0) BeginDeath();
        arena.Sound("hurt");
    }
}
