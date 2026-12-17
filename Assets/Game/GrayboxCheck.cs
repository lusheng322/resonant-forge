using System;
using System.Collections;
using System.IO;
using UnityEngine;

// Explicit Player fixture. Both cameras run the same world-space encounters.
public sealed class GrayboxCheck : MonoBehaviour
{
    ForgeArena room;
    Fighter p;
    ForgeOrbit orbit;
    Vector3 heading=Vector3.forward;
    bool failed;
    int frame;
    string frames;
    public void Run(ForgeArena arena)
    {
        room=arena;
        orbit=room.Orbit;
        p=room.Player;
        p.ScriptedInput=true;
        string[] args=Environment.GetCommandLineArgs();
        int i=Array.IndexOf(args,"-graybox-frames");
        if (i>=0 && i+1<args.Length)
        {
            frames=Path.GetFullPath(args[i+1]);
            Directory.CreateDirectory(frames);
        }
        Application.logMessageReceived+=OnLog;
        Time.captureFramerate=30;
        StartCoroutine(Exercise());
    }

    void OnLog(string message,string stack,LogType type)
    {
        if (type==LogType.Exception) Application.Quit(2);
    }
    void OnDestroy() => Application.logMessageReceived-=OnLog;

    void Check(bool ok,string name)
    {
        failed |= !ok;
        Debug.Log("GRAY "+(ok?"PASS ":"FAIL ")+name+" frame="+frame);
    }

    IEnumerator Frames(int count)
    {
        for(int i=0;i<count;i++)
        {
            yield return new WaitForEndOfFrame();
            if(frames!=null)
            {
                var shot=ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(frames,frame.ToString("D4")+".jpg"),shot.EncodeToJPG(83));
                Destroy(shot);
            }
            frame++;
            yield return null;
        }
    }

    void Face(float degrees)
    {
        heading=Quaternion.Euler(0,degrees,0)*Vector3.forward;
        if(orbit) orbit.Orbit(Vector3.SignedAngle(orbit.Heading,heading,Vector3.up)/2.8f,0);
        p.Steer(Vector3.zero,heading);
    }

    IEnumerator Exercise()
    {
        yield return null;
        Check(room.Workbench.IsOpen && p.Health==120 && room.Enemies.Count==4 && room.Enemies[3].Heavy,"A1 matching spawn and bench");
        room.Workbench.Confirm();
        yield return null;
        foreach(var e in room.Enemies) e.enabled=false;
        var left=room.Enemies[0];
        var right=room.Enemies[1];
        var heavy=room.Enemies[3];
        left.transform.position=new Vector3(-1.7f,0,1.3f);
        right.transform.position=new Vector3(1.7f,0,1.3f);
        yield return Frames(15);
        Face(-53);
        p.TryBasic();
        Face(53);
        yield return Frames(29);
        Check(left.Health==left.MaxHealth-16 && right.Health==right.MaxHealth,"A4 accepted slash stays left after turn");
        Face(53);
        p.TryBasic();
        yield return Frames(14);
        Check(right.Health==right.MaxHealth-16,"A4 retarget right");
        Face(180);
        p.TryBasic();
        yield return Frames(15);
        Check(right.Health==right.MaxHealth-16 && left.Health==left.MaxHealth-16,"A4 intentional miss");
        p.Build.Add(Mod.Split);
        p.TrySkill(1);
        yield return Frames(51);
        Check(right.Health==right.MaxHealth-16,"A4 empty wave lane");
        Face(53);
        p.TrySkill(1);
        Face(-53);
        yield return Frames(15);
        Check(right.Health<right.MaxHealth-16,"A4 wave keeps accepted direction");
        p.transform.position=new Vector3(9.6f,0,9.6f);
        Face(-135);
        yield return Frames(17);
        if(orbit)
        {
            var pos=Camera.main.transform.position;
            Check(pos.x<10.75f && pos.z<10.75f && Vector2.Distance(new Vector2(pos.x,pos.z),new Vector2(9.6f,9.6f))<2,"A3 corner camera inside perimeter");
        }
        p.TryDash(new Vector3(1,0,1));
        yield return Frames(12);
        Check(Vector3.Distance(p.transform.position,new Vector3(10,0,10))<.01f,"A3 diagonal dodge stops at safe root");
        Face(-135);
        p.TryBasic();
        yield return Frames(14);
        Face(90);
        if(orbit) Check(Vector3.Distance(orbit.Movement(Vector3.forward),Vector3.right)<.001f &&
            Mathf.Abs(orbit.Movement(Vector3.one-Vector3.up).magnitude-1)<.001f,"A2 quarter turn and normalized diagonal");
        if(orbit)
        {
            Check(Vector3.Distance(orbit.Movement(Vector3.right),Vector3.back)<.001f &&
                  Vector3.Distance(orbit.Movement(Vector3.back),Vector3.left)<.001f,"A2 quarter turn right and back");
        }
        Face(180);
        if(orbit) Check(Vector3.Distance(orbit.Movement(Vector3.right),Vector3.left)<.001f && Vector3.Distance(orbit.Movement(Vector3.forward),Vector3.back)<.001f && Mathf.Abs(orbit.Movement(Vector3.forward+Vector3.right).magnitude-1)<.001f,"A2 half turn W D diagonal");
        yield return Frames(25);
        Vector3 old=p.transform.position;
        p.TryDash(orbit?orbit.Heading:heading);
        yield return Frames(12);
        Check((p.transform.position-old-Vector3.back*2.45f).magnitude<.01f,"A2 idle forward dodge");
        left.transform.position=new Vector3(10,0,4.5f);
        right.transform.position=p.transform.position+Quaternion.Euler(0,35,0)*Vector3.back*3.05f;
        Face(180);
        Check(room.SelectTarget(p.transform.position,heading,7)==left && p.TrySkill(0),"A5 choose frontal of two equidistant targets");
        left.Hit(999);
        float otherHealth=right.Health;
        yield return Frames(21);
        Check(!p.Busy && right.Health==otherHealth && Fighter.Confine(p.transform.position)==p.transform.position,"A5 lost target returns control without redirect");
        p.Remaining[0]=0;
        right.transform.position=p.transform.position+Vector3.back*2.8f;
        Face(180);
        Check(p.TrySkill(0),"A5 moving target leap accepted");
        right.transform.position+=Vector3.left*5;
        yield return Frames(20);
        Check(!p.Busy && right.Health==otherHealth && p.Remaining[0]>0,"A5 escaped target misses and consumes cooldown");
        p.transform.position=Vector3.zero;
        // The first light target was destroyed during the interrupted leap.
        right.transform.position=new Vector3(-6,0,6);
        heavy.transform.position=new Vector3(0,0,2);
        p.Build.SetForm(0,Form.Execute);
        p.Build.Add(Mod.SpinLaunch);
        p.Remaining[0]=0;
        Face(0);
        p.TrySkill(2);
        yield return Frames(9);
        Face(75);
        yield return Frames(9);
        Check(p.ExecutionReady && p.Executions==0 && p.TrySkill(0),"A5 confirm spin opportunity after orbit");
        yield return Frames(21);
        Check(p.Executions==1 && heavy.Health==16 && p.Remaining[0]>0,"A5 spin binds original heavy after orbit");
        p.transform.position=Vector3.zero;
        heavy.transform.position=new Vector3(8,0,8);
        var attacker=room.Enemies[2];
        attacker.transform.position=Vector3.forward*2;
        p.Build.SetForm(3,Form.Echo);
        p.Build.Add(Mod.Counter);
        p.Remaining[0]=0;
        Face(0);
        p.TrySkill(3);
        Face(-75);
        p.Receive(attacker,14);
        yield return Frames(14);
        Check(p.Counters==1 && p.Executions==1 && p.ExecutionReady && p.TrySkill(0),"A5 confirm parry opportunity after independent counter");
        yield return Frames(20);
        Check(room.Parries==1 && p.Counters==1 && p.Executions==2 && (!attacker || !attacker.Alive),"A5 parry counter and bound free execution");
        p.transform.position=Vector3.zero;
        right.transform.position=new Vector3(-1.4f,0,1.7f);
        heavy.transform.position=new Vector3(1.3f,0,2.5f);
        Face(0);
        right.enabled=heavy.enabled=true;
        yield return Frames(46);
        right.transform.position=Vector3.forward*1.4f;
        heavy.transform.position=Vector3.forward*2.3f;
        yield return Frames(58);
        room.Workbench.Open();
        Check(room.Workbench.IsOpen && !p.TryBasic(),"A2 bench suppresses attack");
        room.Workbench.Cancel();
        Check(!room.Workbench.IsOpen && !p.TryBasic(),"A2 menu close frame suppresses attack");
        Debug.Log("GRAY DONE "+frame+" frames");
        Application.Quit(failed?1:0);
    }
}
