using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ForgeArena : MonoBehaviour
{
    public readonly List<Enemy> Enemies = new List<Enemy>();
    public Fighter Player { get; private set; }
    public SliceRun Slice { get; private set; }
    public Expedition Run {get; private set;}
    public bool Playing => Run ? Run.Fighting : Slice ? Slice.CanMove : state == "Playing";
    public ForgeWorkbench Workbench {get; private set;}
    public SkillLab Lab { get; private set; }
    public bool InputPaused => Run ? Run.Blocked : Slice ? Slice.InputPaused :
        (Workbench && (Workbench.IsOpen || Workbench.ClosedFrame==Time.frameCount)) || (Lab && Lab.BlocksInput);
    public ForgeOrbit Orbit { get; private set; }
    public bool ThirdPerson { get; private set; }
    public bool AssetSample { get; private set; }
    internal bool SkillLabMode { get; private set; }
    public int Parries;
    string state="Playing";
    ForgeView view;
    Transform labEffects;
    static readonly Vector3[] spawns = {
        new Vector3(-3,0,4), new Vector3(4,0,6), new Vector3(-6,0,7), new Vector3(1,0,9)
    };

    void Start()
    {
        Application.targetFrameRate=60;
        var args=System.Environment.GetCommandLineArgs();
        bool labCheck=System.Array.IndexOf(args,"-skill-lab-check")>=0;
        bool labBuild=Application.dataPath.EndsWith("/SkillLab_Data",System.StringComparison.OrdinalIgnoreCase);
        bool campaign=Application.dataPath.EndsWith("/Resonance_Data",System.StringComparison.OrdinalIgnoreCase)
            || System.Array.IndexOf(args,"-expedition")>=0;
#if UNITY_EDITOR
        campaign=true;
#endif
        if(campaign) Run=gameObject.AddComponent<Expedition>();
        AssetSample = campaign || System.Array.IndexOf(args,"-art-sample")>=0 ||
            labBuild || Application.dataPath.EndsWith("/ForgeArt_Data",System.StringComparison.OrdinalIgnoreCase);
        Player=new GameObject("巡铸者").AddComponent<Fighter>();
        Player.Init(this);
        view=gameObject.AddComponent<ForgeView>();
        bool regression = System.Array.IndexOf(args,"-forge-check")>=0 || System.Array.IndexOf(args,"-forge-build-check")>=0;
        ThirdPerson = System.Array.IndexOf(args,"-overhead")<0 && (!regression || System.Array.IndexOf(args,"-third-person")>=0);
        bool sliceCheck=System.Array.IndexOf(args,"-slice-check")>=0;
        bool sliceBuild=Application.dataPath.EndsWith("/SlagSlice_Data",System.StringComparison.OrdinalIgnoreCase);
        if(!Run && (sliceCheck || System.Array.IndexOf(args,"-slice")>=0 || (sliceBuild && !regression && System.Array.IndexOf(args,"-graybox-check")<0)))
        {
            Slice=gameObject.AddComponent<SliceRun>();
            ThirdPerson=true;
        }
        bool pressCheck=System.Array.IndexOf(args,"-press-check")>=0;
        bool grayboxCheck=System.Array.IndexOf(args,"-graybox-check")>=0;
        SkillLabMode=!Slice && (labCheck || System.Array.IndexOf(args,"-skill-lab")>=0 ||
            (labBuild && !regression && !pressCheck && !grayboxCheck));
        if(Run) ThirdPerson=true;
        view.Init(Player, AssetSample, Slice != null || Run);
        if (ThirdPerson)
        {
            Orbit=gameObject.AddComponent<ForgeOrbit>();
            Orbit.Init(this,Camera.main);
        }
        if(Slice)
        {
            Slice.Init(this, SpawnEnemy, ResetEncounter, view.ShowSecondHall);
            if(sliceCheck) gameObject.AddComponent<SliceChecks>().Run(this);
            return;
        }
        if(Run) { Run.Init(this); return; }
        if (!SkillLabMode)
            for(int i=0;i<spawns.Length;i++) SpawnEnemy(spawns[i],i==3);
        if(System.Array.IndexOf(args,"-forge-check")>=0)
            gameObject.AddComponent<ForgeCheck>().Run(this);
        else
        {
            Workbench=gameObject.AddComponent<ForgeWorkbench>();
            Workbench.Init(this);
            if(SkillLabMode)
            {
                Lab=gameObject.AddComponent<SkillLab>();
                Lab.Init(this);
                ResetSkillLab();
                if(labCheck) gameObject.AddComponent<SkillLabChecks>().Run(this);
            }
            else if(System.Array.IndexOf(args,"-forge-build-check")>=0)
                gameObject.AddComponent<BuildChecks>().Run(this);
            else if(pressCheck)
                gameObject.AddComponent<PressChecks>().Run(this);
            else if(grayboxCheck)
                gameObject.AddComponent<GrayboxCheck>().Run(this);
        }
    }

    void SpawnEnemy(Vector3 position,bool heavy)
    {
        var enemy=new GameObject(heavy?"守炉卫":"巡炉偶").AddComponent<Enemy>();
        enemy.transform.position=position;
        enemy.Init(Player,heavy);
        enemy.UseCharacterArt();
        Enemies.Add(enemy);
    }

    internal Enemy SpawnLabEnemy(Vector3 position,bool heavy)
    {
        SpawnEnemy(position,heavy);
        return Enemies[Enemies.Count-1];
    }

    internal void ResetSkillLab()
    {
        Player.ResetForSkillLab();
        StopAllCoroutines();
        if(labEffects)
        {
            labEffects.gameObject.SetActive(false);
            Destroy(labEffects.gameObject);
        }
        labEffects=new GameObject("训练场临时效果").transform;
        labEffects.SetParent(transform,false);
        ClearEnemies();
        state="Playing";
        Parries=0;
        Lab.Spawn();
        if(Orbit) Orbit.ResetView();
    }

    internal void ClearEnemies()
    {
        foreach(var enemy in Enemies)
        {
            if(!enemy) continue;
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }
        Enemies.Clear();
    }

    internal void TrackEffect(Transform effect)
    {
        if(labEffects) effect.SetParent(labEffects,true);
    }

    void ResetEncounter()
    {
        Player.ResetEncounter();
        Orbit.ResetView();
    }

    void Update()
    {
        if(Run)
        {
            int remaining=0;
            foreach(var enemy in Enemies) if(enemy && enemy.Alive) remaining++;
            Run.Tick(remaining);
            Display(remaining,"Playing");
            return;
        }
        if(!InputPaused && Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
        if(Input.GetKeyDown(KeyCode.R))
        {
            if(!Lab) { SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); return; }
            if(!InputPaused) ResetSkillLab();
        }
        int alive=0;
        foreach(var enemy in Enemies) if(enemy && enemy.Alive) alive++;
        if(Slice)
        {
            Slice.Tick(alive);
            Display(alive,Slice.HudState);
            return;
        }
        if(Playing && (Player.Health<=0 || (!Lab && alive==0)))
        {
            state=Player.Health<=0?"Defeat":"Victory";
            Sound(state=="Victory"?"win":"lose");
            foreach(var enemy in Enemies) if(enemy) enemy.enabled=false;
        }
        Display(alive,state);
    }

    void Display(int alive,string hudState)
    {
        if(hudState=="Defeat" && !Player.DeathPresentationComplete) hudState="Playing";
        view.Display(Player.Health,Fighter.MaxHealth,alive,Enemies.Count,hudState,Player.Remaining);
    }

    public void Sound(string id) => view.Cue(id);
    internal bool CanSee(Enemy target) => view.CanSee(target);
    internal float CenterOffset(Enemy target) => view.CenterOffset(target);

    public Enemy SelectTarget(Vector3 from,Vector3 direction,float reach)
    {
        Enemy best=null;
        float bestScore=float.MaxValue, bestDistance=float.MaxValue;
        foreach(var e in Enemies)
        {
            if(!e || !e.Alive) continue;
            Vector3 gap=e.transform.position-from;
            float angle=Vector3.Angle(direction,gap);
            if(gap.magnitude>reach || angle>85) continue;
            float score=gap.magnitude+.075f*angle;
            if(ThirdPerson)
            {
                if(angle<bestScore || (angle==bestScore && gap.sqrMagnitude<bestDistance))
                { best=e; bestScore=angle; bestDistance=gap.sqrMagnitude; }
            }
            else if(score<bestScore) {best=e;bestScore=score;}
        }
        return best;
    }

    public void Area(Vector3 origin,Vector3 facing,float radius,float angle,float damage,float stun=0)
    {
        bool hit=false;
        foreach(var e in Enemies)
        {
            if(!e || !e.Alive) continue;
            Vector3 gap=e.transform.position-origin;
            if(gap.magnitude>radius+(e.Heavy?.7f:.4f) || Vector3.Angle(facing,gap)>angle) continue;
            e.Hit(damage,stun);
            hit=true;
        }
        if(hit) Sound("hit");
    }

    public void Ripple(Vector3 origin,float radius,Color color)
    {
        StartCoroutine(ExpandRing(origin,radius,color));
    }

    internal void ParrySparks(Vector3 contact, Vector3 facing, bool heavy)
    {
        StartCoroutine(ScatterParrySparks(contact, facing, heavy));
    }

    private IEnumerator ScatterParrySparks(Vector3 contact, Vector3 facing, bool heavy)
    {
        var flash = new GameObject("弹反火星");
        flash.transform.SetParent(transform, false);
        flash.transform.position = contact;
        TrackEffect(flash.transform);
        var material = Resources.Load<Material>("ForgeMetal");
        var tint = new MaterialPropertyBlock();
        var sparks = new LineRenderer[heavy ? 9 : 6];
        var directions = new Vector3[sparks.Length];
        Vector3 right = Vector3.Cross(Vector3.up, facing);
        for (int i = 0; i < sparks.Length; i++)
        {
            var spark = new GameObject("Spark").AddComponent<LineRenderer>();
            spark.transform.SetParent(flash.transform, false);
            spark.useWorldSpace = false;
            spark.positionCount = 2;
            spark.sharedMaterial = material;
            spark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            spark.receiveShadows = false;
            float angle = (i + .37f) * Mathf.PI * 2f / sparks.Length;
            directions[i] = (right * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle) + facing * .22f) *
                ((heavy ? .79f : .59f) * (i % 2 == 0 ? 1f : .68f));
            sparks[i] = spark;
        }
        const float duration = .14f;
        for (float time = 0; time < duration; time += Time.deltaTime)
        {
            float phase = time / duration;
            Color color = Color.Lerp(new Color(1f, .94f, .72f), new Color(.85f, .33f, .05f), phase);
            tint.SetColor("_Color", color);
            tint.SetColor("_EmissionColor", color * (.8f * (1f - phase)));
            for (int i = 0; i < sparks.Length; i++)
            {
                sparks[i].SetPropertyBlock(tint);
                sparks[i].startWidth = .045f * (1f - phase);
                sparks[i].endWidth = .010f * (1f - phase);
                sparks[i].SetPosition(0, directions[i] * (.07f + phase * .85f));
                sparks[i].SetPosition(1, directions[i] * (.36f + phase * .78f));
            }
            yield return null;
        }
        Destroy(flash);
    }

    IEnumerator ExpandRing(Vector3 origin,float radius,Color color)
    {
        var ring=new GameObject("冲击波").AddComponent<LineRenderer>();
        ring.transform.position=origin+Vector3.up*.12f;
        TrackEffect(ring.transform);
        ring.useWorldSpace=false;
        ring.loop=true;
        ring.positionCount=48;
        ring.widthMultiplier=.085f;
        ring.sharedMaterial=Resources.Load<Material>("ForgeMetal");
        var block=new MaterialPropertyBlock();
        block.SetColor("_Color",color);
        ring.SetPropertyBlock(block);
        for(int i=0;i<48;i++)
        {
            float a=i*Mathf.PI/24;
            ring.SetPosition(i,new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius);
        }
        for(float t=0;t<.22f;t+=Time.deltaTime)
        {
            ring.transform.localScale=Vector3.one*Mathf.Lerp(.2f,1,t/.22f);
            yield return null;
        }
        Destroy(ring.gameObject);
    }

    public void Fire(Vector3 origin,Vector3 facing,WaveBudget budget=null)
    {
        if(Slice && Slice.Chosen==SliceRun.Upgrade.LaunchSplit)
        {
            ForgeWave.LaunchPair(this,origin+Vector3.up*.95f,facing);
            return;
        }
        var blade=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        blade.name="离刃剑气";
        Destroy(blade.GetComponent<Collider>());
        blade.transform.SetPositionAndRotation(origin+Vector3.up*.95f, Quaternion.LookRotation(facing));
        blade.transform.localScale=new Vector3(1.15f,.13f,.57f);
        var tint=new MaterialPropertyBlock();
        tint.SetColor("_Color",new Color(.25f,.98f,1));
        var mesh=blade.GetComponent<Renderer>();
        mesh.sharedMaterial=Resources.Load<Material>("ForgeMetal");
        mesh.SetPropertyBlock(tint);
        var wave=blade.AddComponent<ForgeWave>();
        if(budget==null) wave.Init(this,facing);
        else wave.Init(this,facing,budget);
    }
}

