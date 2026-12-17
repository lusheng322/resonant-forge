using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Only attached when a developer explicitly launches the Windows player with -forge-check.
public sealed class ForgeCheck : MonoBehaviour
{
    static int run;
    int passed;
    bool failed;
    void Check(bool ok,string name)
    {
        if(ok) {passed++;Debug.Log("FORGE PASS "+name);}
        else {failed=true;Debug.LogError("FORGE FAIL "+name);}
    }
    public void Run(ForgeArena arena) => StartCoroutine(Exercise(arena));

    // A hidden desktop window may have no presented backbuffer. Render the actual
    // scene and HUD into a fixed-size target for repeatable graphical inspection.
    void Capture()
    {
        var camera=Camera.main;
        var canvas=FindFirstObjectByType<Canvas>();
        var previous=RenderTexture.active;
        var target=RenderTexture.GetTemporary(1280,720,24);
        var picture=new Texture2D(1280,720,TextureFormat.RGB24,false);
        try
        {
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=camera;
            canvas.planeDistance=1;
            camera.targetTexture=target;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active=target;
            picture.ReadPixels(new Rect(0,0,1280,720),0,0);
            picture.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"..","combat-check.png"),picture.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            camera.targetTexture=null;
            RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(picture);
        }
    }
    IEnumerator Exercise(ForgeArena arena)
    {
        Fighter p=arena.Player;
        p.ScriptedInput=true;
        if(run==2)
        {
            Check(p.Health==Fighter.MaxHealth && arena.Enemies.Count==4,"fresh run");
            yield return new WaitForSeconds(22);
            Check(p.Health==0 && !arena.Playing,"AI defeat");
            Debug.Log("FORGE CHECK FINISH");
            Application.Quit(failed?1:0);
            yield break;
        }
        if(run==1)
        {
            float end=Time.time+75;
            while(arena.Playing && Time.time<end)
            {
                Enemy closest=null;
                float distance=float.MaxValue;
                foreach(var enemy in arena.Enemies)
                {
                    if(!enemy || !enemy.Alive) continue;
                    float gap=Vector3.Distance(enemy.transform.position,p.transform.position);
                    if(gap<distance) {distance=gap; closest=enemy;}
                }
                if(closest)
                {
                    Vector3 toward=(closest.transform.position-p.transform.position).normalized;
                    Vector3 move=distance>2 ? toward : Vector3.Cross(Vector3.up,toward);
                    p.Steer(move,toward);
                    if(distance<3.2f && p.TrySkill(2)) { }
                    else if(distance<7 && p.TrySkill(0)) { }
                    else if(distance<10 && p.TrySkill(1)) { }
                    else if(distance<2.3f) p.TryBasic();
                }
                yield return null;
            }
            Check(!arena.Playing && p.Health>0,"active combat victory");
            if(failed) {Application.Quit(1);yield break;}
            run++;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            yield break;
        }
        // Isolate each skill at fixed positions. The restart above runs unmodified enemy AI.
        foreach(var e in arena.Enemies) e.enabled=false;
        Enemy a=arena.Enemies[0], b=arena.Enemies[1], c=arena.Enemies[2], heavy=arena.Enemies[3];
        a.transform.position=Vector3.forward*2;
        b.transform.position=Vector3.forward*4;
        Check(p.TrySkill(1),"wave starts");
        yield return new WaitForSeconds(.9f);
        yield return new WaitForEndOfFrame();
        Capture();
        Check(a.Health==a.MaxHealth-23 && b.Health==b.MaxHealth,"first wave contact only");
        Check(!p.TrySkill(1),"cooldown blocks repeat");
        Check(p.TrySkill(0),"leap starts");
        yield return new WaitForSeconds(.8f);
        Check((!a || !a.Alive) && p.transform.position.z>1,"leap moves and strikes");
        b.transform.position=p.transform.position+Vector3.forward;
        c.transform.position=p.transform.position+Vector3.right;
        Check(p.TrySkill(2),"spin starts");
        yield return new WaitForSeconds(.75f);
        Check(b.Health==b.MaxHealth-27 && c.Health==c.MaxHealth-27,"single spin two targets");
        Check(p.TryBasic(),"swing starts");
        yield return new WaitForSeconds(.55f);
        Check(b.Health==b.MaxHealth-27-16 && c.Health==c.MaxHealth-27,"swing arc");
        Check(p.TrySkill(3),"parry opens");
        p.Receive(heavy,18);
        Check(arena.Parries==1 && p.Health==Fighter.MaxHealth && heavy.Controlled,"parry staggers and blocks");
        p.Receive(b,9);
        Check(p.Health==Fighter.MaxHealth-9,"unguarded damage");
        yield return new WaitForSeconds(.55f);
        Vector3 before=p.transform.position;
        Check(p.TryDash(Vector3.left),"dodge starts");
        p.Receive(heavy,18);
        yield return new WaitForSeconds(.3f);
        Check(p.Health==Fighter.MaxHealth-9 && before.x-p.transform.position.x>2,"dodge moves and evades");
        foreach(var e in arena.Enemies) if(e) e.Hit(999);
        yield return null;yield return null;
        Check(!arena.Playing && p.Health>0,"victory");
        if(failed) {Application.Quit(1);yield break;}
        run++;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}

