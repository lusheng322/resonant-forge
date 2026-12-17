using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class Expedition : MonoBehaviour
{
    enum Page { Title, Confirm, Battle, Reward, Loadout, Settings, Bind, Path, Visit, Relics, Pause, Victory, Loss }
    Page page;
    ForgeArena arena;
    RunData data, saved, story, endlessSave;
    bool newEndless;
    string SaveKey => Key+(data.endless?"endless":"story");
    internal bool Holds(int index) => data!=null && data.Holds(index);
    int Income => (data.elite?36:data.Boss?40:18)+(Holds(4)?12:0);
    int RecoveryHP => (data.Boss?28:12)+(Holds(6)?8:0);
    public string SkillTitle(int skill) => data==null?"空槽":data.Title(skill);
    internal int Level(int index) => data.ranks[index];
    public bool Equipped(int skill) => data!=null && data.Active(skill);
    public float Recovery(int skill) => data.Cooldown(skill);
    internal bool Rune(int id) => data!=null && data.Has(id) && data.Active(RunData.Of(id));
    internal int OtherSkill => data.first==3?data.second:data.first;
    int[] choices;
    int picked=-1, guardFrame, startCount;
    string recent;
    float clearedAt, nextPulse;
    Enemy boss;
    LineRenderer warning;
    const float RefugeRadius=5.4f;
    bool refuge,perimeter;
    float outerTime;
    int pulses;
    readonly MaterialPropertyBlock pulseTint=new MaterialPropertyBlock();
    bool enraged, checking;
    string Key => checking ? "Forge.Test.Expedition." : "Forge.Expedition.v3.";
    public float Sensitivity {get; private set;}
    public bool AtTitle => page==Page.Title || page==Page.Confirm;
    public bool Fighting => page==Page.Battle;
    public bool Blocked => !Fighting || guardFrame==Time.frameCount;
    Fighter Hero => arena.Player;

    public void Init(ForgeArena owner)
    {
        arena=owner;
        checking=Array.IndexOf(Environment.GetCommandLineArgs(),"-run-check")>=0;
        AudioListener.volume=PlayerPrefs.GetFloat(Key+"audio",.7f);
        Sensitivity=PlayerPrefs.GetFloat(Key+"look",1);
        LoadBindings();
        fullScreen=Screen.fullScreen;
        if(!checking && PlayerPrefs.HasKey(Key+"fullscreen"))
            ApplyScreen(PlayerPrefs.GetInt(Key+"fullscreen")==1);
        if(!checking)
        {
            story=ReadSave(false);
            endlessSave=ReadSave(true);
        }
        GetComponent<ForgeDungeon>().BuildSkyline();
        SetupUI();
        Hero.EnterRoom(120);
        arena.Orbit.ResetView();
        Show(Page.Title);
        if(checking) StartCoroutine(CheckRun());
        else if(replay) { replay=false; newEndless=replayEndless; Begin(false); }
    }

    void OnApplicationFocus(bool focused)
    {
        if(arena && !focused && Fighting && !checking) Show(Page.Pause);
    }
    void OnDestroy() { Time.timeScale=1; }

    RunData ReadSave(bool endless)
    {
        var key=Key+(endless?"endless":"story");
        if(!PlayerPrefs.HasKey(key)) return null;
        try
        {
            var record=JsonUtility.FromJson<RunData>(PlayerPrefs.GetString(key));
            if(record!=null && record.endless==endless && record.Valid()) return record;
        }
        catch(ArgumentException) { Debug.LogWarning("Invalid expedition save"); }
        return null;
    }

    void SelectMode(bool endless)
    {
        newEndless=endless;
        saved=endless?endlessSave:story;
        if(saved!=null) Show(Page.Confirm);
        else Begin(false);
    }

    void Begin(bool resume)
    {
        if(warning) { Destroy(warning.gameObject); warning=null; }
        picked=-1;
        recent=null;
        data=resume ? saved : new RunData{endless=newEndless,seed=UnityEngine.Random.Range(100000,1000000)};
        if(data.atMap) Show(data.pendingVisit?Page.Visit:Page.Path);
        else Enter();
    }

    LineRenderer seal;
    float charge;
    int sealedCount;
    bool reinforced;
    public string ModeTitle => data==null?"鸣炉":(data.endless?"无尽":"远征")+"   /   "+Region(data.Cycle);
    internal bool SealRoom => data!=null && data.encounter==(int)Stop.Seal;
    bool NeedsSeal => SealRoom && sealedCount<2;
    bool NeedsWave => data.encounter==(int)Stop.Horde && !reinforced;

    void PlaceSeal()
    {
        if(!seal)
        {
            seal=new GameObject("炉印").AddComponent<LineRenderer>();
            seal.useWorldSpace=false;
            seal.loop=true;
            seal.positionCount=64;
            seal.widthMultiplier=.14f;
            seal.sharedMaterial=Resources.Load<Material>("ForgeMetal");
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_EmissionColor",new Color(.02f,.68f,.55f));
            seal.SetPropertyBlock(tint);
            for(int i=0;i<64;i++)
            {
                float a=i*Mathf.PI/32;
                seal.SetPosition(i,new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*2.7f);
            }
        }
        seal.enabled=NeedsSeal;
        if(NeedsSeal) seal.transform.position=new Vector3(sealedCount==0?-5:5,.09f,sealedCount==0?0:5);
    }

    const float ReliefDelay=1.6f;
    float reliefAt;
    int reliefWave;

    void ChargeSeal(int alive)
    {
        if(alive==0 && reliefAt<0) reliefAt=Time.time+ReliefDelay;
        var delta=seal.transform.position-Hero.transform.position;
        bool inside=delta.sqrMagnitude<=2.7f*2.7f;
        if(inside) charge+=Time.deltaTime;
        float angle=Vector3.SignedAngle(arena.Orbit.Heading,delta,Vector3.up);
        string way=Mathf.Abs(angle)>135?"后方":Mathf.Abs(angle)<25?"前方":angle<0?"左侧":"右侧";
        int percent=Mathf.Min(100,(int)(charge*25));
        string message=inside?"正在点亮   "+percent+"%":"进入青色圆环   /   "+way+" "+Mathf.CeilToInt(delta.magnitude)+" m";
        message+=reliefAt<0?"    ·    占完两处停止增援":$"    ·    增援 {Mathf.Max(0,reliefAt-Time.time):0.0} 秒";
        if(hint.text!=message) hint.text=message;
        if(charge<4)
        {
            if(alive==0 && Time.time>=reliefAt) SendRelief();
            return;
        }
        arena.Sound("parry");
        arena.Ripple(seal.transform.position,2.7f,Color.cyan);
        charge=0;
        sealedCount++;
        PlaceSeal();
        if(!NeedsSeal) reliefAt=-1;
        lastHP=-1;
    }

    void SendRelief()
    {
        // Spawn on the far side of the room, away from the player and both seals.
        arena.Enemies.RemoveAll(e=>!e || !e.Alive);
        float z=Hero.transform.position.z>0?-8:8;
        var specialist=(reliefWave%3) switch
        {
            0=>Foe.Lantern, 1=>Foe.Runner, _=>Foe.Seer
        };
        for(int i=0;i<2;i++)
        {
            var p=new Vector3(i==0?-4:4,0,z);
            Deploy(p,i==reliefWave%2?specialist:Foe.Scout,i);
            arena.Ripple(p,1.2f,Color.yellow);
        }
        reliefWave++;
        startCount+=2;
        reliefAt=-1;
        arena.Sound("wave");
    }

    void Reinforce()
    {
        reinforced=true;
        // Keep total concurrent enemies within the six HUD slots.
        int survivors=arena.Enemies.FindAll(e=>e && e.Alive).Count;
        arena.Enemies.RemoveAll(e=>!e || !e.Alive);
        int size=Mathf.Min(6-survivors,2+data.Stage/2);
        for(int i=0;i<size;i++)
        {
            var point=new Vector3(6-3*i,0,8);
            if((point-Hero.transform.position).sqrMagnitude<16) point.z=-7;
            Deploy(point,Formation(i,size,true),i);
            arena.Ripple(point,1.2f,Color.yellow);
            startCount++;
        }
        clearedAt=-1;
        arena.Sound("wave");
        lastHP=-1;
    }

    float Power => 1+.01f*data.Bonus;
    float Vitality => 1+.075f*(data.room-1)+(data.elite?.12f:0);
    float Force => .96f+.035f*(data.room-1);
    void SaveRun()
    {
        PlayerPrefs.SetString(SaveKey,JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    void Enter()
    {
        SaveRun();
        if(warning) warning.enabled=false;
        boss=null;
        enraged=false;
        arena.ClearEnemies();
        pulses=0;
        refuge=perimeter=false;
        outerTime=0;
        reinforced=false;
        reliefAt=-1;
        reliefWave=0;
        sealedCount=0;
        charge=0;
        PlaceSeal();
        foreach(var wave in FindObjectsByType<ForgeWave>(FindObjectsSortMode.None))
        {
            wave.gameObject.SetActive(false);
            Destroy(wave.gameObject);
        }
        Hero.EnterRoom(data.hp);
        Hero.InitRunes(data.ward);
        data.Equip(Hero.Build);
        arena.Parries=data.parries;
        arena.Orbit.ResetView();
        lastPlayerPosition=Hero.transform.position;
        velocity=Vector3.zero;
        GetComponent<ForgeDungeon>().Dress(Glacier,data.Boss);
        var sun=GetComponentInChildren<Light>();
        if(sun && sun.type==LightType.Directional)
            sun.color=Glacier?new Color32(184,222,255,255):data.Boss?
                new Color32(255,148,97,255):new Color32(255,213,167,255);
        var rng=new System.Random(data.seed ^ data.room);
        int n=data.Stage;
        int count=data.Boss ? 1 : Mathf.Min(6,2+n/2+(data.elite?1:0)+Mathf.Min(2,data.Cycle));
        for(int i=0;i<count;i++)
        {
            bool final=data.Boss;
            Foe role=Formation(i,count,false);
            float x=i==0 ? 0 : (i%2==0 ? 1:-1)*(2+i*.7f);
            var enemy=Deploy(new Vector3(x,0,i==0?1:rng.Next(2,8)),role,i);
            if(final) boss=enemy;
        }
        if(boss || data.Cycle>0) nextPulse=Time.time+(boss && !Glacier?2.1f:4.2f);
        startCount=count;
        clearedAt=-1;
        Show(Page.Battle);
        arena.Sound("wave");
    }

    void Choose(int index)
    {
        if(page!=Page.Reward) return;
        picked=RunData.Of(choices[index]);
        data.Take(choices[index]);
        recent=choices[index]<0?RunData.Skills[picked]+(data.Active(picked)?" 已装备":" 已入库，可换装"):
            data.Title(picked)+" 获得「"+RunData.Gift(choices[index])+"」";
        data.atMap=true;
        data.hp=Mathf.Min(120,Hero.Health+RecoveryHP);
        data.coins+=Income;
        if(data.elite) data.heat++;
        SaveRun();
        Show(Page.Path);
    }

    public void Tick(int alive)
    {
        if(guardFrame==Time.frameCount) return;
        if(page==Page.Bind) { PollBinding(); return; }
        if(Input.GetKeyDown(KeyCode.Escape))
        {
            if(Fighting) { Show(Page.Pause); return; }
            if(page==Page.Pause) { Show(Page.Battle); return; }
            if(page==Page.Settings) { Show(settingsFrom); return; }
            if(page==Page.Loadout || page==Page.Relics) { Show(Page.Path); return; }
            if(page==Page.Confirm) { Show(Page.Title); return; }
        }
        if(!Fighting) return;
        if(Time.deltaTime>0)
        {
            var step=(Hero.transform.position-lastPlayerPosition)/Time.deltaTime;
            lastPlayerPosition=Hero.transform.position;
            velocity=Vector3.Lerp(velocity,Vector3.ClampMagnitude(step,5.7f),1-Mathf.Exp(-10*Time.deltaTime));
        }
        data.seconds+=Time.deltaTime;
        if(Hero.Health<=0)
        {
            if(warning) warning.enabled=false;
            foreach(var enemy in arena.Enemies) if(enemy) enemy.enabled=false;
            if(Hero.DeathPresentationComplete) Finish(false,alive);
            return;
        }
        if(alive>0 && (boss && boss.Alive || !data.Boss && data.Cycle>0)) Pulse();
        else if(warning) warning.enabled=false;
        UpdateBanner();
        if(NeedsSeal) { ChargeSeal(alive); return; }
        if(alive!=0) return;
        if(clearedAt<0) clearedAt=Time.time;
        if(Time.time-clearedAt<.75f) return;
        if(NeedsWave) { Reinforce(); return; }
        if(data.endless) RecordDepth(data.room);
        if(!data.endless && data.room==RunData.Last) { Finish(true,0); return; }
        data.kills+=startCount;
        data.parries=arena.Parries;
        choices=data.Offer();
        arena.Sound("parry");
        Show(Page.Reward);
    }

    void Finish(bool win,int alive)
    {
        data.kills+=startCount-alive;
        data.parries=arena.Parries;
        PlayerPrefs.DeleteKey(SaveKey);
        if(win)
        {
            PlayerPrefs.SetInt(Key+"wins",PlayerPrefs.GetInt(Key+"wins")+1);
            PlayerPrefs.SetFloat(Key+"record",Mathf.Min(data.seconds,PlayerPrefs.GetFloat(Key+"record",float.MaxValue)));
        }
        PlayerPrefs.Save();
        arena.Sound(win?"win":"lose");
        Show(win?Page.Victory:Page.Loss);
    }

    void RecordDepth(int depth)
    {
        if(depth>PlayerPrefs.GetInt(Key+"depth"))
        {
            PlayerPrefs.SetInt(Key+"depth",depth);
            PlayerPrefs.Save();
        }
    }

    static bool replay,replayEndless;
    void Restart()
    {
        replayEndless=data.endless;
        replay=true;
        Title();
    }

    void Title()
    {
        Time.timeScale=1;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    static bool UnsafeAt(Vector3 player,Vector3 center,bool refuge)
    {
        float d=Vector3.ProjectOnPlane(player-center,Vector3.up).sqrMagnitude;
        return refuge ? d>RefugeRadius*RefugeRadius : d<=2.1f*2.1f;
    }

    void Pulse()
    {
        if(boss && !enraged && boss.Health<=boss.MaxHealth*.5f)
        {
            enraged=true;
            arena.Sound("press-impact");
            arena.Ripple(boss.transform.position,4,Color.red);
            for(int side=-1;side<=1;side+=2)
            {
                Deploy(new Vector3(6*side,0,6),side<0?(Glacier?Foe.Weaver:Foe.Scout):Glacier?Foe.Runner:Foe.Lantern,side+2);
                startCount++;
            }
        }
        // A committed warning stays fixed. The perimeter response shares the
        // pulse channel so it cannot demand contradictory movement.
        bool preparing=!warning || !warning.enabled;
        if(preparing && boss && boss.Alive)
        {
            outerTime=Hero.transform.position.sqrMagnitude>6.5f*6.5f?outerTime+Time.deltaTime:0;
            if(outerTime>=1.85f) nextPulse=Time.time;
        }
        if(Time.time<nextPulse) return;
        if(!warning)
        {
            warning=new GameObject("炉心烙印").AddComponent<LineRenderer>();
            warning.widthMultiplier=.13f;
            warning.loop=true;
            warning.useWorldSpace=false;
            warning.positionCount=64;
            warning.sharedMaterial=Resources.Load<Material>("ForgeMetal");
            for(int i=0;i<64;i++)
            {
                float a=i*Mathf.PI/32;
                warning.SetPosition(i,new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*2.1f);
            }
            warning.enabled=false;
        }
        if(!warning.enabled)
        {
            warning.enabled=true;
            perimeter=outerTime>=1.85f;
            outerTime=0;
            refuge=perimeter || (data.Cycle>0 && ++pulses%2==0);
            warning.transform.position=(refuge?Vector3.zero:Hero.transform.position)+Vector3.up*.09f;
            warning.transform.localScale=Vector3.one*(refuge?RefugeRadius/2.1f:1f);
            pulseTint.SetColor("_Color",refuge?Color.yellow:new Color(1,.16f,.025f));
            pulseTint.SetColor("_EmissionColor",refuge?new Color(.83f,.54f,.07f):new Color(.42f,.035f,.01f));
            warning.SetPropertyBlock(pulseTint);
            arena.Sound("leap");
            nextPulse=Time.time+(perimeter?2.35f:refuge?2.8f:enraged?1.12f:1.5f);
        }
        else
        {
            warning.enabled=false;
            var center=warning.transform.position;
            arena.Ripple(center,refuge?RefugeRadius:2.1f,refuge?Color.yellow:new Color(1,.35f,.08f));
            arena.Sound("press-impact");
            if(UnsafeAt(Hero.transform.position,center,refuge))
            {
                if(perimeter) Hero.Hazard(24);
                else Hero.Scorch();
            }
            nextPulse=Time.time+(!boss?4.5f:enraged?1.65f:2.8f);
        }
    }
}
