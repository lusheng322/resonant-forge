using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Each case starts with a fresh Foundry and the same camera yaw. Only the selected
// actor runs AI. The event that opens the ground branch is an injected parry hit.
public sealed class PressChecks : MonoBehaviour
{
    static int stage, passes;
    static readonly string[] Cases={"base","heavy","light","echo","decline","corner","lost","far","death","reload","fresh"};
    ForgeArena room;
    Fighter player;
    Enemy target;
    string output;
    bool failed;

    public void Run(ForgeArena owner)
    {
        room=owner;
        player=room.Player;
        player.ScriptedInput=true;
        Time.captureFramerate=60;
        string[] args=Environment.GetCommandLineArgs();
        int index=Array.IndexOf(args,"-press-frames");
        if(index>=0 && index+1<args.Length)
        {
            output=Path.Combine(args[index+1],Cases[stage]);
            Directory.CreateDirectory(output);
        }
        Application.logMessageReceived+=OnLog;
        StartCoroutine(Case());
    }

    void OnLog(string message,string stack,LogType type)
    {
        if(type==LogType.Exception) Application.Quit(2);
    }
    void OnDestroy() => Application.logMessageReceived-=OnLog;
    void Check(bool ok,string label)
    {
        Debug.Log($"PRESS {(ok?"PASS":"FAIL")} {Cases[stage]} {label}");
        if(ok) passes++;
        else failed=true;
    }

    IEnumerator Case()
    {
        yield return null;
        if(room.Workbench) room.Workbench.Confirm();
        yield return null;
        Check(!player.Busy && !player.ExecutionPending && player.Executions==0,"clean room");
        if(stage==10){Debug.Log($"PRESS DONE {passes}");Application.Quit(failed?1:0);yield break;}
        bool baseLeap=stage==0, echo=stage==3 || stage==4;
        target=room.Enemies[stage==2?0:3];
        foreach(var enemy in room.Enemies)
        {
            enemy.enabled=false;
            enemy.transform.position=new Vector3(-8,0,-8);
        }
        var origin=stage==5?new Vector3(9.8f,0,9.8f):Vector3.zero;
        var face=stage==5?new Vector3(-1,0,-1).normalized:Vector3.forward;
        if(room.Orbit && stage==5) room.Orbit.Orbit(-135f/2.8f,0);
        player.transform.position=origin;
        target.transform.position=origin+face*2.3f;
        target.enabled=true;
        player.Steer(Vector3.zero,face);
        if(!baseLeap)
        {
            player.Build.SetForm(0,Form.Execute);
            if(echo)
            {
                player.Build.SetForm(3,Form.Echo);
                player.Build.Add(Mod.Counter);
                Check(player.TrySkill(3),"parry accepted");
                player.Receive(target,12);
            }
            else
            {
                player.Build.Add(Mod.SpinLaunch);
                Check(player.TrySkill(2),"spin accepted");
            }
            yield return ExecutionChecks.WaitReady(player);
            Check(player.ExecutionReady && player.Executions==0,"opportunity waits for fresh press");
        }
        if(stage>=6 && stage<=8)
        {
            player.Build.Add(Mod.LeapArea);
            player.Build.Add(Mod.ShockLaunch);
            // Put a bystander inside the old landing zone only after the spin. An
            // accidental area impact on abort would now be observable.
            room.Enemies[1].transform.position=target.transform.position+Vector3.right*.65f;
        }
        float hp=target.Health;
        int generation=target.LaunchVersion;
        bool decline=stage==4;
        if(!decline) Check(player.TrySkill(0),"fresh leap press accepted");
        if(stage==9)
        {
            Check(player.Busy && player.Remaining[0]>0,"reload while bound");
            Next();
            yield break;
        }

        var rig=player.transform.Find("剑士");
        var chassis=target.transform.Find("Stamped chassis");
        float peak=0;
        int damageFrames=0, sharedFallFrames=0;
        float oldPlayerY=rig.position.y, oldEnemyY=chassis.position.y;
        bool contactMatched=false, held=false;
        float previous=hp;
        bool safe=true;
        bool disappeared=false, movedWhileHidden=false, appearedAbove=false, firstGrip=false;
        bool sampledReveal=false, descendingOnReveal=false, checkedNextVisible=false, nextFrameDescended=false;
        for(int i=0;i<75;i++)
        {
            if(i==5)
            {
                if(stage==6) target.Hit(999);
                if(stage==7) target.transform.position=new Vector3(-9,0,-9);
                if(stage==8) player.SelfDamage(999);
            }
            yield return new WaitForEndOfFrame();
            float lift=rig.position.y;
            peak=Mathf.Max(peak,lift);
            float health=target?target.Health:0;
            float enemyY=chassis?chassis.position.y:0;
            held |= target && target.ExecutionHeld;
            float descent=oldPlayerY-lift;
            if(descent>.001f && oldEnemyY-enemyY>.001f) sharedFallFrames++;
            oldPlayerY=lift;
            oldEnemyY=enemyY;
            if(health<previous)
            {
                damageFrames++;
                contactMatched=player.ExecutionContacts==1 && (!target || !target.Alive ||
                    (target.CurrentControl==Enemy.Control.Downed && Mathf.Abs(enemyY)<.04f));
            }
            previous=health;
            var root=player.transform.position;
            if (!rig.gameObject.activeSelf)
            {
                disappeared=true;
                movedWhileHidden |= (root-origin).sqrMagnitude>.0025f;
            }
            else if (disappeared && !sampledReveal)
            {
                sampledReveal=true;
                appearedAbove=target && lift>1.5f && (root-target.transform.position).sqrMagnitude<.80f;
                firstGrip=player.ReverseGripReady;
                descendingOnReveal=descent>.02f;
            }
            else if(sampledReveal && !checkedNextVisible)
            {
                checkedNextVisible=true;
                nextFrameDescended=player.ExecutionContacts==0 && descent>.02f;
            }
            var lens=Camera.main.transform.position;
            safe &= Mathf.Abs(root.x)<=10.001f && Mathf.Abs(root.z)<=10.001f;
            if(stage==5 && room.ThirdPerson) safe &= Mathf.Abs(lens.x)<10.76f && Mathf.Abs(lens.z)<10.76f;
            if(i<55)
            {
                Debug.Log($"PRESS FRAME {Cases[stage]} n={i} unity={Time.frameCount} playerY={lift:F3} enemyY={(chassis?chassis.position.y:0):F3} hp={health:F1} control={(target?target.CurrentControl.ToString():"dead")} cd={player.Remaining[0]:F2}");
                if(output!=null)
                {
                    var image=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(output,i.ToString("D3")+".jpg"),image.EncodeToJPG(84));
                    Destroy(image);
                }
            }
            yield return null;
        }
        Check(!target || !target.ExecutionHeld,"target ownership released");
        Check(safe && !player.Busy,"safe root and released action");
        Check(rig.gameObject.activeSelf,"character visibility restored after action");
        if (baseLeap || decline) Check(!disappeared,"no disappearance without an accepted execution");
        if(decline) Check(player.Executions==0 && damageFrames==0 && player.Counters==1 && player.Remaining[0]==0,"decline leaves only counter");
        else if(stage<=5)
        {
            Check(peak>.35f && damageFrames==1 && Mathf.Abs(previous-Mathf.Max(0,hp-(baseLeap?39:57)))<.01f,"one impact and airborne player pose");
            if(!baseLeap)
            {
                Check(held && contactMatched && player.ExecutionContacts==1,"downed ground pose and damage share contact frame");
                Check(disappeared && movedWhileHidden && appearedAbove,"repositions while hidden and reappears overhead");
                Check(descendingOnReveal && nextFrameDescended,"already descending on first visible frame and continues on next");
                if (room.AssetSample) Check(firstGrip,"both hands on hilt and blade points down on reveal");
                if(!echo) Check(sharedFallFrames>=2,"player and victim descend together on successive frames");
            }
            if(!baseLeap && target) Check(target.LaunchVersion==generation,"no synthetic launch event");
        }
        else
        {
            Check(player.ExecutionContacts==0 && player.Remaining[0]>0 && (stage==6?damageFrames==1:damageFrames==0),"cancel retains cooldown without impact");
            Check(room.Enemies[1].Health==room.Enemies[1].MaxHealth,"no redirected collateral");
        }
        Next();
    }

    void Next()
    {
        if(failed){Application.Quit(1);return;}
        stage++;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
