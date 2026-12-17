using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Enabled only by the explicit Windows regression switch.
public sealed class BuildChecks : MonoBehaviour
{
    static int stage;
    bool failed;
    public void Run(ForgeArena arena) => StartCoroutine(CheckRoom(arena));
    void Assert(bool ok,string label)
    {
        if(ok) Debug.Log("LAB PASS "+label);
        else {failed=true;Debug.LogError("LAB FAIL "+label);}
    }
    IEnumerator CheckRoom(ForgeArena room)
    {
        Fighter p=room.Player;
        p.ScriptedInput=true;
        var menu=room.Workbench;
        yield return null;
        Assert(menu.IsOpen && Time.timeScale==0,"loadout pauses new room");
        if(stage==0)
        {
            yield return new WaitForEndOfFrame();
            CaptureMenu(menu);
            var preset=Array.Find(menu.GetComponentsInChildren<Button>(),x=>x.name=="Option 1");
            preset.onClick.Invoke();
            Assert(p.Build.GetForm(0)==Form.Base,"staged preset isolated");
            menu.Confirm();
            Assert(!menu.IsOpen && p.Build.GetForm(0)==Form.Execute && p.Build.Has(Mod.SpinLaunch),"apply execution recipe");
            yield return null;
            menu.Open();
            var basic=Array.Find(menu.GetComponentsInChildren<Button>(),x=>x.name=="Option 0");
            basic.onClick.Invoke();
            menu.Cancel();
            Assert(p.Build.GetForm(0)==Form.Execute,"cancel preserves live equipment");
        }
        else if(stage==5 || stage==6)
        {
            int index=stage==5?1:2;
            Array.Find(menu.GetComponentsInChildren<Button>(),x=>x.name=="Option "+index).onClick.Invoke();
            menu.Confirm();
            yield return null;
            yield return Fight(room,stage==5);
            FinishRoom();
            yield break;
        }
        else menu.Cancel();
        yield return null;
        Enemy heavy=room.Enemies[3];
        foreach(var e in room.Enemies) {e.enabled=false; e.transform.position=new Vector3(-8,0,-8);}
        heavy.transform.position=Vector3.forward*2;
        if(stage==0)
        {
            p.Build.Add(Mod.ShockLaunch);
            Assert(!p.TrySkill(0) && p.Remaining[0]==0,"execution rejects key without opportunity");
            Assert(p.TrySkill(2),"launch spin starts");
            yield return new WaitForSeconds(.08f);
            Assert(!p.TrySkill(0) && !p.ExecutionPending,"L2 pre-impact press is rejected");
            yield return ExecutionChecks.WaitReady(p);
            Assert(heavy.CurrentControl==Enemy.Control.Airborne,"spin lifts target before execution");
            Assert(p.Busy && p.ExecutionPending && p.ExecutionReady,"L2 launch enables execution during spin recovery");
            Assert(p.Executions==0 && p.TrySkill(0),"L2 new press cancels spin recovery into execution");
            yield return new WaitForSeconds(.55f);
            Assert(p.Executions==1 && p.LastExecutionChain>0 && heavy.CurrentControl==Enemy.Control.Downed,"confirmed execution pins same target");
            Assert(heavy.Health==16 && p.Remaining[0]>0,"execution damage and cooldown");
        }
        if(stage==1)
        {
            p.Build.SetForm(0,Form.Execute);
            p.Build.SetForm(3,Form.Echo);
            p.Build.Add(Mod.Counter);
            Assert(p.TrySkill(3),"echo parry starts");
            p.Receive(heavy,14);
            yield return ExecutionChecks.WaitReady(p);
            Assert(p.Counters==1 && heavy.Health==84 && p.Executions==0 && p.TrySkill(0),"L3 independent counter before confirmation");
            yield return new WaitForSeconds(.58f);
            Assert(room.Parries==1 && p.Counters==1 && p.Executions==1 && heavy.Health==27,"riposte and free grounded execution");
            p.Remaining[3]=0;
            Assert(p.TrySkill(3),"second parry starts");
            p.Receive(heavy,14);
            yield return new WaitForSeconds(.7f);
            Assert(!p.ExecutionReady && !p.TrySkill(0) && p.Executions==1 && p.Counters==2,"free cast respects execution cooldown");
        }
        if(stage==2)
        {
            p.Build.SetForm(2,Form.Channel);
            p.Build.Add(Mod.Fusion); p.Build.Add(Mod.Armor); p.Build.Add(Mod.SpinLaunch);
            Assert(p.TrySkill(2) && p.Remaining[1]>0 && p.Remaining[2]==0,"fusion pays wave cooldown on entry");
            p.Receive(heavy,8);
            Assert(p.Busy && p.Health==112,"armor resists interrupt but takes damage");
            p.Build.Add(Mod.Invincible);
            p.Receive(heavy,8);
            Assert(p.Health==112,"invincibility prevents damage");
            p.TrySkill(2);
            yield return new WaitForSeconds(.26f);
            Assert(p.Busy && heavy.Health==heavy.MaxHealth,"early release waits for circle");
            yield return new WaitForSeconds(.2f);
            Assert(heavy.Health<heavy.MaxHealth && FindObjectsByType<ForgeWave>(FindObjectsSortMode.None).Length>0,"finisher emits fused wave");
            yield return new WaitForSeconds(.22f);
            Assert(!p.Busy && p.Remaining[2]>0,"recovery ends channel and charges cooldown");
            p.Remaining[2]=0;
            p.Build.Remove(Mod.Armor);p.Build.Remove(Mod.Invincible);
            p.TrySkill(2);p.Receive(heavy,7);
            Assert(!p.Busy && p.Remaining[2]>0,"interrupted channel pays cooldown");
            p.Remaining[2]=0;
            p.Build.Add(Mod.Invincible);
            float before=p.Health;
            p.TrySkill(2);p.Receive(heavy,7);
            Assert(!p.Busy && p.Health==before,"invulnerability alone allows interruption");
            p.Remaining[2]=0;p.Remaining[1]=8;
            Assert(p.TrySkill(2),"channel starts while fusion wave cooling");
            yield return new WaitForSeconds(2.7f);
            Assert(!p.Busy && p.Remaining[2]>3 && p.Remaining[1]>4,"natural six-circle finish preserves wave cooldown");
        }
        if(stage==3)
        {
            p.Build.SetForm(0,Form.Execute);p.Build.SetForm(3,Form.Guard);p.Build.Add(Mod.Counter);
            p.TrySkill(3);p.Receive(heavy,20);
            Assert(!p.ExecutionPending && !p.ExecutionReady && p.GuardBlocks==1 && room.Parries==0 && Mathf.Approximately(p.Health,113) && heavy.Health<100,"guard reflects without parry");
            p.TrySkill(3);
            Assert(!p.Busy && p.Remaining[3]>0,"guard end charges cooldown");
            p.Build.SetForm(3,Form.Pommel);p.Build.Add(Mod.LongStun);p.Remaining[3]=0;
            p.TrySkill(3);
            yield return new WaitForSeconds(.23f);
            Assert(!p.ExecutionReady && !p.ExecutionPending && heavy.CurrentControl==Enemy.Control.HeavyStun && p.Remaining[3]>3 && room.Parries==0,"pommel stun crosses heavy threshold");
            yield return new WaitForSeconds(.3f);
            p.Build.SetForm(0,Form.Spike);p.Build.Add(Mod.LeapArea);p.Build.Add(Mod.ShockLaunch);
            float before=heavy.Health;
            p.TrySkill(0);
            yield return new WaitForSeconds(.46f);
            Assert(heavy.Health==before-17,"spike initial hit");
            yield return new WaitForSeconds(.37f);
            Assert(heavy.Health==before-42 && heavy.CurrentControl==Enemy.Control.Airborne,"spike delayed shock launches");
        }
        if(stage==4)
        {
            yield return WaveChecks.Run(room,Assert);
        }
        if(stage>=7) yield return ExecutionChecks.Run(stage, room, Assert);
        FinishRoom();
    }
    void FinishRoom()
    {
        if(failed || stage==11)
        {
            Debug.Log("LAB FINISH stage="+stage+" success="+!failed);
            Application.Quit(failed?1:0);
            return;
        }
        stage++;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    IEnumerator Fight(ForgeArena room,bool execution)
    {
        var p=room.Player;
        int waves=0;
        float deadline=Time.time+70f;
        while(room.Playing && Time.time<deadline)
        {
            Enemy nearest=null;
            float distance=float.PositiveInfinity;
            foreach(var e in room.Enemies)
            {
                if(!e || !e.Alive) continue;
                float gap=Vector3.Distance(e.transform.position,p.transform.position);
                if(gap<distance) {nearest=e;distance=gap;}
            }
            if(nearest)
            {
                Vector3 toward=(nearest.transform.position-p.transform.position).normalized;
                Vector3 tangent=Vector3.Cross(Vector3.up,toward);
                Vector3 move=distance>(execution?2.2f:5f)?toward:tangent;
                p.Steer(move,toward);
                if (execution && p.ExecutionReady && p.TrySkill(0))
                {
                    yield return null;
                    continue;
                }
                bool opening=execution && p.Executions==0;
                bool spinning=execution && distance<3.4f && p.TrySkill(2);
                if(!opening && !spinning)
                {
                    if(distance<10 && p.TrySkill(1)) waves++;
                    else if(distance<2.4f) p.TryBasic();
                }
            }
            yield return null;
        }
        bool won=!room.Playing && p.Health>0;
        Debug.Log($"LAB BATTLE execution={execution} health={p.Health} executions={p.Executions} waves={waves} won={won}");
        Assert(won && (execution?p.Executions>0:waves>0),execution?"execution recipe live AI victory":"relay recipe live AI victory");
    }

    void CaptureMenu(ForgeWorkbench menu)
    {
        var camera=Camera.main;
        var canvases=menu.GetComponentsInChildren<Canvas>();
        var old=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1280,720,24);
        var picture=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try
        {
            foreach(var c in canvases) {c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=camera;c.planeDistance=c.sortingOrder>0?1:2;}
            camera.targetTexture=rt;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active=rt;
            picture.ReadPixels(new Rect(0,0,1280,720),0,0);
            picture.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"..","workbench.png"),picture.EncodeToPNG());
        }
        finally
        {
            foreach(var c in canvases) c.renderMode=RenderMode.ScreenSpaceOverlay;
            camera.targetTexture=null;
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(picture);
        }
    }
}
