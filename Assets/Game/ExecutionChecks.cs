using System;
using System.Collections;
using UnityEngine;

// Extra rooms in -forge-build-check exercise the same cast gate as a fresh 1 keydown.
// Stationary fixtures disable enemy AI; the window measurement and parries use live enemies.
public static class ExecutionChecks
{
    static IEnumerator Until(Func<bool> predicate,float timeout)
    {
        float deadline=Time.time+timeout;
        while (!predicate() && Time.time<deadline) yield return null;
    }

    public static IEnumerator WaitReady(Fighter p) => Until(()=>p.ExecutionReady,1.5f);

    public static IEnumerator Run(int stage,ForgeArena room,Action<bool,string> check)
    {
        var p=room.Player;
        var heavy=room.Enemies[3];
        var scout=room.Enemies[0];
        p.Build.SetForm(0,Form.Execute);
        p.Build.Add(Mod.SpinLaunch);
        p.Build.SetForm(3,Form.Echo);

        if(stage==7)
        {
            check(!p.TrySkill(0) && p.TrySkill(2),"L1 early key has no opportunity; spin starts");
            heavy.enabled=true;
            yield return new WaitForSeconds(.08f);
            check(!p.TrySkill(0) && !p.ExecutionPending,"L2 pre-impact press cannot buffer");
            yield return Until(()=>heavy.CurrentControl==Enemy.Control.Airborne,1);
            check(heavy.CurrentControl==Enemy.Control.Airborne && p.Busy && p.ExecutionReady,
                "L2 execution opens as soon as the launch resolves");
            yield return WaitReady(p);
            float opened=Time.time;
            check(p.ExecutionReady && p.Executions==0 && heavy.Health==73,"L1 no automatic cast at first legal frame");
            yield return Until(()=>!p.ExecutionReady,1.5f);
            Debug.Log($"EXEC WINDOW heavy airborne ready until landing {Time.time-opened:F3} s");
            check(heavy.CurrentControl!=Enemy.Control.Airborne && !p.TrySkill(0) && p.Remaining[0]==0 &&
                p.Executions==0 && heavy.Health==73,"L1 L2 no press until landing expires with no execution damage or cooldown");
        }
        if(stage==8)
        {
            p.Build.Add(Mod.Counter);
            heavy.enabled=true;
            for(int trial=0;trial<2;trial++)
            {
                p.Remaining[3]=0;
                yield return Until(()=>heavy.Telegraphing,4);
                check(heavy.Telegraphing,"L3 live heavy attack windup "+trial);
                // Open the existing parry window relative to the live clip's contact time.
                yield return Until(()=>heavy.Telegraphing && heavy.TimeUntilStrike<=.17f,2f);
                check(heavy.Telegraphing && p.TrySkill(3),"L3 accepted parry during live windup "+trial);
                yield return WaitReady(p);
                check(room.Parries==trial+1 && p.Counters==trial+1 && p.ExecutionReady,
                    "L3 live hit produced independent counter and opportunity "+trial);
                if(trial==0)
                {
                    float opened=Time.time;
                    yield return Until(()=>!p.Busy,.25f);
                    room.Workbench.Open();
                    check(room.Workbench.IsOpen,"L3 bench opens with unused echo");
                    yield return new WaitForSecondsRealtime(.55f);
                    room.Workbench.Cancel();
                    yield return null;
                    check(p.ExecutionReady,"L3 paused wall time preserves echo opportunity");
                    yield return Until(()=>!p.ExecutionReady,1.2f);
                    Debug.Log($"EXEC WINDOW echo ready until expiry {Time.time-opened:F3} s");
                    check(!p.TrySkill(0) && p.Executions==0 && p.Remaining[0]==0 && heavy.Health==84,
                        "L3 decline echo leaves only counter and no cooldown");
                }
                else
                {
                    check(p.TrySkill(0) && !p.TrySkill(0),"L3 one fresh press consumes grounded opportunity");
                    yield return new WaitForSeconds(.58f);
                    check(heavy.Health==11 && p.Executions==1 && p.Remaining[0]>0,"L3 accepted echo deals 57 after two counters");
                }
            }
        }
        if(stage==9)
        {
            scout.transform.position=Vector3.forward*2;
            heavy.transform.position=Vector3.right*2;
            p.Build.Add(Mod.ShockLaunch);
            p.Steer(Vector3.zero,Vector3.forward);
            long launchChain=0;
            p.CombatEvent+=(kind,target,id)=>{if(kind==CombatSignal.Launch && target==heavy) launchChain=id;};
            p.TrySkill(2);
            yield return Until(()=>!p.Busy,1.5f);
            check(scout.CurrentControl==Enemy.Control.Airborne && heavy.CurrentControl==Enemy.Control.Airborne,
                "L4 same spin produces two live candidates");
            check(p.ExecutionReady && p.TrySkill(0) && !p.TrySkill(0) && p.LastExecutionChain==launchChain,
                "L4 visible higher-max target selects once and preserves source chain");
            // Clear CD once to force the ancestor guard, independently of cooldown suppression.
            p.Remaining[0]=0;
            yield return new WaitForSeconds(.6f);
            check(heavy.Health==16 && heavy.CurrentControl==Enemy.Control.Downed && scout.Health==19 &&
                scout.CurrentControl==Enemy.Control.Airborne && !p.ExecutionReady && !p.TrySkill(0) && p.Executions==1,
                "L4 right target pinned; neighbor wave cannot grant recursive or stale execution");
        }
        if(stage==10)
        {
            // Generate stationary, grounded opportunities without attrition. Every step must permanently discard its candidate.
            p.TrySkill(3);
            p.Receive(heavy,10);
            yield return WaitReady(p);
            check(p.ExecutionReady,"L4 source ready before target moves");
            heavy.transform.position=Vector3.right*9;
            yield return null;
            heavy.transform.position=Vector3.forward*2;
            check(!p.ExecutionReady && !p.TrySkill(0),"L4 exit then return to range cannot restore prior opportunity");
            yield return Until(()=>!p.Busy,.5f);
            p.Remaining[3]=0;
            p.TrySkill(3);
            p.Receive(heavy,10);
            yield return WaitReady(p);
            check(p.ExecutionReady,"L4 source ready before form swap");
            p.Build.SetForm(0,Form.Base);
            yield return null;
            p.Build.SetForm(0,Form.Execute);
            check(!p.ExecutionReady && !p.TrySkill(0),"L4 unequip then restore form discards old opportunity");
            yield return Until(()=>!p.Busy,.5f);
            scout.transform.position=Vector3.forward*2;
            scout.Hit(scout.Health-10);
            p.Build.Add(Mod.Counter);
            p.Remaining[3]=0;
            p.TrySkill(3);
            p.Receive(scout,10);
            yield return new WaitForSeconds(.45f);
            check((!scout || !scout.Alive) && p.Counters==1 && !p.ExecutionReady && !p.TrySkill(0),
                "L3 killing counter invalidates its grounded attacker");
            p.Remaining[3]=0;
            p.TrySkill(3);
            p.Receive(heavy,10);
            yield return WaitReady(p);
            check(p.ExecutionReady,"L4 old room has an unspent opportunity immediately before reload");
        }
        if(stage==11)
        {
            check(!p.ExecutionReady && !p.TrySkill(0) && p.Executions==0,"L4 reload flushes opportunities");
            scout.transform.position=Vector3.forward*2;
            heavy.transform.position=Vector3.right*2;
            p.Steer(Vector3.zero,Vector3.forward);
            p.TrySkill(2);
            yield return Until(()=>!p.Busy,1.5f);
            // Bind the echo to the heavy to the right, while the regular launch candidate is straight ahead.
            p.Steer(Vector3.zero,Vector3.right);
            check(p.TrySkill(3),"L4 parry after multi-launch starts");
            p.Receive(heavy,10);
            yield return Until(()=>!p.Busy,1);
            p.Steer(Vector3.zero,Vector3.forward);
            check(p.ExecutionReady && p.TrySkill(0),"L4 mixed-priority candidates accept one press");
            yield return new WaitForSeconds(.6f);
            check(heavy.Health==16 && scout.Health==19,"L4 echo attacker outranks better aligned launch candidate");
            p.Remaining[0]=p.Remaining[3]=0;
            p.transform.position=Vector3.zero;
            p.Steer(Vector3.zero,Vector3.forward);
            p.TrySkill(3);
            p.Receive(scout,10);
            yield return WaitReady(p);
            check(p.TrySkill(0),"L4 accepts bound scout before death during leap");
            scout.Hit(999);
            float before=heavy.Health;
            yield return new WaitForSeconds(.62f);
            check(!p.Busy && p.Executions==2 && p.Remaining[0]>0 && heavy.Health==before &&
                Fighter.Confine(p.transform.position)==p.transform.position,"L4 death during leap returns control; cooldown kept with no redirect");
        }
    }
}
