using System.Collections;
using Array=System.Array;
using UnityEngine;

public sealed partial class Expedition
{
    int errors;
    void Check(bool ok,string label)
    {
        if(!ok) { errors++; Debug.LogError("EXP FAIL "+label); }
        else Debug.Log("EXP PASS "+label);
    }
    IEnumerator Capture(string name)
    {
        yield return new WaitForEndOfFrame();
        var cam=Camera.main;
        var old=RenderTexture.active;
        var rt=RenderTexture.GetTemporary(1280,720,24);
        var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
        var layers=GetComponentsInChildren<Canvas>();
        foreach(var layer in layers)
        {
            layer.renderMode=RenderMode.ScreenSpaceCamera;
            layer.worldCamera=cam;
            layer.planeDistance=layer.sortingOrder>0?.2f:.3f;
        }
        cam.targetTexture=rt;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active=rt;
        image.ReadPixels(new Rect(0,0,1280,720),0,0);
        image.Apply();
        cam.targetTexture=null;
        foreach(var layer in layers) layer.renderMode=RenderMode.ScreenSpaceOverlay;
        RenderTexture.active=old;
        RenderTexture.ReleaseTemporary(rt);
        System.IO.File.WriteAllBytes(System.IO.Path.GetFullPath(Application.dataPath+"/../../../Logs/Exp-"+name+".png"),image.EncodeToPNG());
        Destroy(image);
    }
    void FollowMap()
    {
        for(int steps=0;page==Page.Path && steps<2;steps++)
        {
            int row=-1, best=-1;
            for(int i=0;i<3;i++)
            {
                if(!data.Next(i)) continue;
                var node=data.Node(data.NextColumn,i);
                int score=node switch {
                    Stop.Camp=>data.hp<80?9:3, Stop.Cache=>8,Stop.Forge=>7,Stop.Market=>5,
                    Stop.Elite=>1,Stop.Seal=>2,Stop.Horde=>3,_=>4
                };
                if(score>best) {best=score;row=i;}
            }
            Travel(row);
            if(page==Page.Visit)
            {
                var actions=modal.GetComponentsInChildren<UnityEngine.UI.Button>();
                // Invoke the leftmost available choice through the actual shop/camp handler.
                guardFrame=-1;
                actions[0].onClick.Invoke();
            }
        }
    }

    int PreferReward()
    {
        int best=-1,index=0;
        for(int i=0;i<choices.Length;i++)
        {
            int skill=RunData.Of(choices[i]);
            int weight=skill==1?9:skill==4?6:skill==7?5:skill==2?4:1;
            if(weight>best) {index=i;best=weight;}
        }
        return index;
    }

    IEnumerator CheckRun()
    {
        Hero.ScriptedInput=true;
        yield return null;
        Check(page==Page.Title && Blocked,"title");
        yield return Capture("title");
        Check(UnsafeAt(Vector3.zero,Vector3.zero,false) && !UnsafeAt(Vector3.right*3,Vector3.zero,false),"red zone");
        Check(!UnsafeAt(Vector3.zero,Vector3.zero,true) && UnsafeAt(Vector3.right*6,Vector3.zero,true),"gold refuge");
        Settings(Page.Title);
        Check(Bind(0,KeyCode.Mouse1) && !Bind(1,KeyCode.W),"right button and reserved keys");
        LoadBindings();
        Check(Binding(0)=="右键","key persistence");
        Show(Page.Settings);
        yield return Capture("settings");
        int w=Screen.width,h=Screen.height;
        ToggleScreen();
        yield return new WaitForSecondsRealtime(.7f);
        Check(Screen.fullScreen && PlayerPrefs.GetInt(Key+"fullscreen")==1,"borderless fullscreen");
        ToggleScreen();
        yield return new WaitForSecondsRealtime(.7f);
        Check(!Screen.fullScreen && Screen.width==w && Screen.height==h && PlayerPrefs.GetInt(Key+"fullscreen")==0,"restore window size");
        Bind(0,KeyCode.E);
        Check(keys[1]==KeyCode.Mouse1,"binding swap");
        Bind(0,KeyCode.Q);
        Bind(1,KeyCode.E);
        Begin(false);
        yield return null;
        yield return null;
        Check(!Hero.TrySkill(0) && !Hero.TrySkill(1) && !Hero.TrySkill(2) && !Hero.TrySkill(3),"unarmed start");
        Show(Page.Pause);
        Check(Time.timeScale==0,"pause");
        Show(Page.Battle);
        yield return null;
        yield return null;
        data.relics=255;
        data.known=18;
        data.first=1;
        data.second=4;
        Enter();
        yield return null;
        yield return null;
        Check(Hero.TrySkill(1) && Hero.Shield==20,"first cast ward");
        yield return new WaitForSeconds(.36f);
        Check(Hero.TrySkill(4) && Hero.Remaining[1]<.4f,"alternating casts");
        Hero.SelfDamage(500);
        Check(Hero.Health==1,"second chance relic");
        Show(Page.Relics);
        yield return Capture("relics");
        for(int skill=4;skill<8;skill++)
        {
            data=new RunData{seed=100,room=10};
            data.Take(-1-skill);
            for(int id=0;id<64;id++) if(RunData.Of(id)==skill) data.Take(id);
            Enter();
            yield return null;
            yield return null;
            Hero.transform.position=Vector3.zero;
            Check(Hero.TrySkill(skill) && !Hero.TrySkill(skill),"new skill and cooldown "+skill);
            yield return new WaitForSeconds(.09f);
            yield return Capture("spell"+skill);
            yield return new WaitForSeconds(.6f);
            Check(arena.Enemies.Exists(e=>!e || e.Health<e.MaxHealth),"damage "+skill);
        }
        Begin(false);
        foreach(bool reverse in new[]{false,true})
        {
            Enter();
            arena.ClearEnemies();
            Hero.transform.position=new Vector3(-5.7f,0,0);
            var lantern=Deploy(Vector3.forward*8,Foe.Lantern,0);
            float start=Time.time;
            while(Time.time-start<2.35f)
            {
                var movement=reverse && Time.time-start>1.02f?Vector3.left:Vector3.right;
                Hero.Steer(movement,movement);
                yield return null;
            }
            Check(lantern.SpecialCount==1 && (reverse?Hero.Health==120:Hero.Health<120),reverse?"lantern dodge after lock":"lantern lateral intercept");
        }
        foreach(var role in new[]{Foe.Seer,Foe.King,Foe.Oracle})
        {
            data=new RunData{seed=103,room=4,elite=role==Foe.Seer};
            data.Take(-6);
            data.Take(47);
            Enter();
            arena.ClearEnemies();
            var foe=Deploy(Vector3.forward*3,role,0);
            yield return new WaitForSeconds(role==Foe.Oracle?1.26f:.8f);
            var pos=foe.transform.position;
            Hero.transform.position=pos+Vector3.back*3;
            Check(foe.Casting && Hero.TrySkill(5) && !foe.Controlled && foe.Health<foe.MaxHealth &&
                Vector3.Distance(pos,foe.transform.position)<.01f,"frost pull resisted "+role);
            yield return new WaitForSeconds(1.35f);
            Check(foe.SpecialCount==1,"cast survives frost "+role);
            foe.Hit(0,1.55f);
            Check(foe.Controlled,"strong stun "+role);
            yield return new WaitForSeconds(1.12f);
            foe.Hit(0,1.55f,true);
            foe.Stagger(.42f);
            Check(!foe.Controlled,"resist chained control "+role);
        }
        Begin(false);
        foreach(var role in new[]{Foe.Lantern,Foe.Seer,Foe.Runner,Foe.Weaver,Foe.Oracle})
        {
            if(role==Foe.Oracle) data.room=11;
            Enter();
            arena.ClearEnemies();
            var foe=Deploy(Vector3.forward*3,role,0);
            var ally=role==Foe.Weaver?Deploy(new Vector3(4,0,5),Foe.Heavy,1):null;
            if(role==Foe.Oracle) foe.Hit(foe.Health*.55f/Power);
            yield return new WaitForSeconds(role==Foe.Oracle?1.5f:.78f);
            Check(foe.Casting,"windup "+role);
            yield return Capture(role.ToString());
            if(ally)
            {
                float full=ally.Health;
                ally.WaveDamage(10);
                float absorbed=full-ally.Health;
                foe.Stagger(.45f);
                float left=ally.Health;
                ally.WaveDamage(10);
                Check(!foe.Casting && absorbed>0 && left-ally.Health>absorbed*2,"link interrupted");
                continue;
            }
            yield return new WaitForSeconds(1.65f);
            Check(foe.SpecialCount>0 && Hero.Health<120,"hit "+role);
            if(role==Foe.Oracle)
            {
                yield return new WaitForSeconds(.93f);
                yield return Capture("grid");
                yield return new WaitForSeconds(1.15f);
                Check(foe.SpecialCount==2 && Mathf.Abs(foe.transform.position.x)>4,"lattice teleport");
            }
        }
        foreach(int room in new[]{6,12})
        {
            data.room=room;
            Enter();
            boss.enabled=false; // Isolate arena damage from direct attacks.
            Hero.transform.position=Vector3.right*8;
            yield return new WaitForSeconds(2.02f);
            Check(warning && warning.enabled && refuge && perimeter,"perimeter "+room);
            if(room==6) Hero.transform.position=Vector3.zero;
            yield return new WaitForSeconds(2.45f);
            Check(Hero.Health==(room==6?120:96),"perimeter resolution "+room);
        }
        data.room=5;
        data.Take(-2);
        Enter();
        float until=Time.time+10;
        while(Time.time<until && Fighting)
        {
            var p=Hero.transform.position;
            var radial=p.normalized;
            var run=(Vector3.Cross(Vector3.up,radial)+radial*Mathf.Clamp((7.8f-p.magnitude)*.75f,-1,1)).normalized;
            Enemy close=null;
            foreach(var e in arena.Enemies)
                if(e && e.Alive && (!close || (e.transform.position-p).sqrMagnitude<(close.transform.position-p).sqrMagnitude)) close=e;
            if(close && !Hero.Busy && Hero.Remaining[1]<=0 && Vector3.Distance(close.transform.position,p)<10)
            {
                Hero.Steer(Vector3.zero,(close.transform.position-p).normalized);
                Hero.TrySkill(1);
            }
            else Hero.Steer(run,run);
            yield return null;
        }
        Debug.Log("EXP COMBAT circle room 5 hp="+Hero.Health);
        Begin(false);
        data.seed=117745;
        Enter();
        yield return null;
        yield return null;
        for(int n=1;n<=RunData.Last;n++)
        {
            Check(data.Valid() && data.room==n && arena.Enemies.Count>0,"enter "+n);
            if(n==5 || n==11) { yield return new WaitForSeconds(1.65f); yield return Capture("region"+n); }
            if(n==4)
            {
                Check(!Hero.TrySkill((data.first+3)%8) || data.Active((data.first+3)%8),"only slotted skills cast");
                yield return Capture("battle");
            }
            if(data.Boss)
            {
                boss.Hit(boss.Health*.55f/Power);
                nextPulse=Time.time;
                yield return null;
                yield return null;
                Check(enraged && arena.Enemies.Count==3 && warning.enabled,"phase two "+n);
                Check(boss.Role==(n==6?Foe.King:Foe.Oracle),"ruler "+n);
                yield return new WaitForSeconds(n==6?.82f:.38f);
                if(n==6) Check(boss.Casting,"king charge");
                yield return Capture(n==6?"king":"boss");
                var before=Hero.Health+Hero.Shield;
                yield return new WaitForSeconds(1.26f);
                Check(Hero.Health+Hero.Shield<before && !warning.enabled,"pulse damage");
                if(n==6) Check(boss.SpecialCount==1,"king charge resolved");
            }
            if(n==7)
            {
                pulses=1;
                nextPulse=Time.time;
                yield return null;
                yield return null;
                Check(refuge && warning.enabled,"refuge telegraph");
                yield return Capture("refuge");
            }
            if(NeedsSeal)
            {
                for(int j=0;j<2;j++)
                {
                    foreach(var enemy in arena.Enemies) if(enemy && enemy.Alive) enemy.Hit(9999);
                    yield return new WaitForSeconds(.65f);
                    Check(reliefAt>Time.time && page==Page.Battle,"seal respawn delay "+n+"."+j);
                    if(j==0 && n==3) yield return Capture("seal");
                    yield return new WaitForSeconds(1.24f);
                    Check(reliefWave==j+1 && arena.Enemies.Count==2 && arena.Enemies.TrueForAll(e=>e && e.Alive),"seal reinforcement "+n+"."+j);
                    if(n==11 && j==1)
                    {
                        foreach(var enemy in arena.Enemies) enemy.Hit(9999);
                        yield return new WaitForSeconds(.2f);
                        Check(reliefAt>Time.time,"last seal has pending wave");
                        reliefAt=Time.time;
                    }
                    Hero.transform.position=seal.transform.position;
                    charge=3.9999f;
                    yield return null;
                    yield return null;
                }
                Check(!NeedsSeal && reliefAt<0 && reliefWave==2 && page==Page.Battle,"seal stops reinforcements before cleanup "+n);
            }
            if(NeedsWave)
            {
                foreach(var enemy in arena.Enemies) if(enemy.Alive) enemy.Hit(9999);
                yield return new WaitForSecondsRealtime(1.1f);
                Check(reinforced && arena.Enemies.Count>0,"reinforcement "+n);
            }
            foreach(var enemy in arena.Enemies) if(enemy.Alive) enemy.Hit(9999);
            yield return new WaitForSecondsRealtime(1.1f);
            if(n==RunData.Last) break;
            Check(page==Page.Reward && choices.Length==3 && (n==1?Array.TrueForAll(choices,id=>id<0):Array.FindAll(choices,id=>id<0).Length<=1),"choices "+n);
            if(n<=2) yield return Capture(n==1?"initial":"reward");
            Choose(0);
            Check(page==Page.Path && ReadSave(false)?.atMap==true,"direct to map "+n);
            if(n==1)
            {
                yield return Capture("map");
                int shop=0;
                while(shop<2 && data.Node(1,shop)!=Stop.Market) shop++;
                Travel(shop);
                saved=ReadSave(false);
                Check(saved!=null && saved.pendingVisit && saved.lane==shop && saved.column==1,"commit before visit");
                Show(Page.Path);
                Travel((shop+1)%3);
                Check(page==Page.Visit && data.lane==shop && !data.Next(shop),"cannot preview another route");
                Begin(true);
                Check(page==Page.Visit && data.Node(data.column,data.lane)==Stop.Market,"resume locked shop");
                yield return Capture("visit");
                yield return null;
                int price=data.coins;
                modal.GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
                Check(page==Page.Path && !ReadSave(false).pendingVisit && data.column==1,"visit consumed once");
                Check(data.relics!=0 && data.coins==price-18 && ReadSave(false)?.relics==data.relics,"buy relic and save");
            }
            if(n==4)
            {
                saved=ReadSave(false);
                Begin(true);
                Check(page==Page.Path,"resume route");
                Show(Page.Loadout);
                yield return Capture("loadout");
                Show(Page.Path);
            }
            FollowMap();
            yield return null;
            saved=ReadSave(false);
            Check(saved!=null && saved.room==n+1 && saved.first==data.first && !saved.atMap,"save "+n);
            yield return null;
        }
        Check(page==Page.Victory && !PlayerPrefs.HasKey(SaveKey),"victory");
        yield return Capture("victory");
        data.known=255;
        for(int i=0;i<64;i++) data.runes[i]=true;
        data.first=0;
        data.second=1;
        Show(Page.Loadout);
        yield return Capture("full");
        Begin(false);
        newEndless=true;
        Begin(false);
        for(int i=1;i<18;i++)
        {
            data.Take(data.Offer()[0]);
            data.room++;
        }
        data.column=8; data.encounter=(int)Stop.Boss;
        Enter();
        yield return null;
        yield return null;
        foreach(var enemy in arena.Enemies) enemy.Hit(99999);
        yield return new WaitForSecondsRealtime(1.1f);
        Check(page==Page.Reward && data.Boss,"endless boss 18");
        Choose(0);
        FollowMap();
        Check(ReadSave(true)?.room==19 && ReadSave(false)?.room==1,"independent saves and endless loop");
        yield return null;
        yield return null;
        Hero.SelfDamage(999);
        yield return new WaitForSecondsRealtime(3);
        Check(page==Page.Loss && ReadSave(true)==null && ReadSave(false)!=null,"isolated defeat");
        newEndless=false;
        Begin(false);
        data.seed=314159;
        while(Array.IndexOf(data.Offer(),-2)<0) data.seed++;
        Enter();
        yield return null;
        yield return null;
        Time.timeScale=3;
        bool returnedInside=false;
        float timeout=Time.realtimeSinceStartup+300;
        while(page!=Page.Victory && page!=Page.Loss && Time.realtimeSinceStartup<timeout)
        {
            if(page==Page.Reward)
            {
                Debug.Log("EXP COMBAT clear "+data.room+" hp="+Hero.Health);
                Choose(PreferReward());
                FollowMap();
                Time.timeScale=3;
                yield return null;
                continue;
            }
            Enemy nearest=null;
            float reach=100;
            foreach(var target in arena.Enemies)
            {
                if(!target || !target.Alive) continue;
                float d=Vector3.Distance(target.transform.position,Hero.transform.position);
                if(d<reach) { nearest=target; reach=d; }
            }
            var pos=Hero.transform.position;
            var radial=pos.magnitude>.1f?pos.normalized:Vector3.back;
            var tangent=Vector3.Cross(Vector3.up,radial);
            var run=(tangent+radial*Mathf.Clamp((7.8f-pos.magnitude)*.75f,-1,1)).normalized;
            var delta=warning && warning.enabled?pos-warning.transform.position:Vector3.right*10;
            delta.y=0;
            if(warning && warning.enabled && refuge)
            {
                if(perimeter && pos.magnitude>6.5f) returnedInside=true;
                var evade=pos.magnitude>4.6f?(-radial+.5f*tangent).normalized:tangent;
                Hero.Steer(evade,evade);
                if(nearest && reach<3.5f && !Hero.Busy) Hero.TrySkill(2);
            }
            else if(delta.magnitude<2.45f)
            {
                Hero.Steer(run,run);
                Hero.TryDash(run);
            }
            else if(NeedsSeal)
            {
                var goal=seal.transform.position-pos;
                goal.y=0;
                var aim=nearest?(nearest.transform.position-pos).normalized:goal.normalized;
                Hero.Steer(goal.magnitude>1?goal.normalized:Vector3.zero,aim);
                if(nearest && reach<10 && !Hero.Busy) Hero.TrySkill(1);
            }
            else if(nearest)
            {
                var aim=(nearest.transform.position-pos).normalized;
                if(data.room==1)
                {
                    Hero.Steer(reach>2?aim:Vector3.zero,aim);
                    if(reach<=2.4f) Hero.TryBasic();
                }
                else if(!Hero.Busy && Hero.Remaining[1]<=0 && reach<10)
                {
                    Hero.Steer(Vector3.zero,aim);
                    Hero.TrySkill(1);
                }
                else
                {
                    Hero.Steer(run,run);
                    if(reach<3.1f && data.Active(2) && !Hero.Busy) Hero.TrySkill(2);
                    if(reach<2.6f && nearest.Telegraphing) Hero.TryDash(run);
                }
            }
            yield return null;
        }
        Debug.Log("EXP COMBAT perimeter response="+returnedInside);
        Debug.Log("EXP COMBAT "+page+" room="+data.room+" time="+data.seconds+" hp="+Hero.Health);
        Check(page==Page.Victory,"combat completion");
        foreach(string key in new[]{"wins","record","depth","story","endless","key0","key1","fullscreen","windowW","windowH"}) PlayerPrefs.DeleteKey(Key+key);
        PlayerPrefs.Save();
        Debug.Log("EXP COMPLETE errors="+errors);
        Application.Quit(errors==0?0:1);
    }
}
