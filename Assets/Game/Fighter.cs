using System.Collections;
using UnityEngine;

public sealed partial class Fighter : MonoBehaviour
{
    public float Health { get; private set; } = 120;
    public const float MaxHealth = 120;
    public float[] Remaining { get; } = new float[8];
    [SerializeField] float speed = 5.7f;
    [SerializeField] float[] cooldown = { 2.8f, 1.6f, 3.8f, 2.3f };
    ForgeArena arena;
    Transform rig, weapon;
    ForgeArtActor art;
    Vector3 artPosition;
    float artTime, artStride;
    Vector3 actorFacing = Vector3.forward;
    float nextDash, invulnerableUntil, parryUntil;
    const float ParryWindow = .25f;
    float parryContact = -1f;
    bool parryHeavy;
    const float DeathDuration=.68f;
    float diedAt;
    bool deathPoseSettled;
    Vector3 deathStart;
    Quaternion deathFacing;
    internal bool DeathPresentationComplete => Health<=0 && Time.time>=diedAt+DeathDuration;

    int combo;
    float lastSwing;
    public bool ScriptedInput { get; set; }

    public void Init(ForgeArena owner)
    {
        arena = owner;
        rig = new GameObject("剑士").transform;
        rig.SetParent(transform, false);
        Part("斗篷", PrimitiveType.Capsule, new Vector3(0,.91f,0), new Vector3(.76f,.76f,.64f), new Color(.08f,.42f,.45f));
        Part("面盔", PrimitiveType.Sphere, new Vector3(0,1.68f,.04f), Vector3.one*.53f, new Color(.83f,.65f,.36f));
        Part("盔缨", PrimitiveType.Cube, new Vector3(0,1.94f,-.03f), new Vector3(.095f,.18f,.39f), Color.cyan);
        weapon = Part("鸣刃", PrimitiveType.Cube, new Vector3(.47f,.97f,.49f), new Vector3(.11f,.17f,1.55f), new Color(.65f,1,1));
        art = ForgeArtActor.Create(rig, "KnightSample", 1.78f, true);
    }

    Transform Part(string label, PrimitiveType type, Vector3 pos, Vector3 size, Color color, Transform parent=null)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.name = label;
        obj.transform.SetParent(parent?parent:rig,false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = size;
        Destroy(obj.GetComponent<Collider>());
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color",color);
        var mesh=obj.GetComponent<Renderer>();
        mesh.sharedMaterial=Resources.Load<Material>("ForgeMetal");
        mesh.SetPropertyBlock(block);
        return obj.transform;
    }

    public static Vector3 Confine(Vector3 p) => new Vector3(Mathf.Clamp(p.x,-10,10),0,Mathf.Clamp(p.z,-10,10));


    public SkillBuild Build { get; } = new SkillBuild();
    readonly SkillTriggers<Enemy> triggers = new SkillTriggers<Enemy>();
    public bool Busy => current != Idle;
    public bool Sustaining(int slot) => current==slot && (IsChannel || IsGuard);
    const int Idle = -3, Dodge = -2, Basic = -1, Hammer = 4;
    int current = Idle;
    float elapsed, duration;
    Vector3 start, landing, direction;
    Enemy locked;
    SkillChain chain;
    Form form;
    bool struck, finishing;
    int circles;
    WaveBudget fused;
    public int Executions { get; private set; }
    public int GuardBlocks { get; private set; }
    public int Interrupts { get; private set; }
    public int Counters { get; private set; }
    public long LastExecutionChain { get; private set; }
    bool IsChannel => current==2 && form==Form.Channel;
    bool IsGuard => current==3 && form==Form.Guard;

    void Update()
    {
        if(arena==null || arena.InputPaused) return;
        if(!arena.Playing || Health<=0) { if(Busy) EndAction(); triggers.Clear(); return; }
        float dt=Time.deltaTime;
        for(int i=0;i<Remaining.Length;i++) Remaining[i]=Mathf.Max(0,Remaining[i]-dt);
        HammerRemaining=Mathf.Max(0,HammerRemaining-dt);
        if(Busy) TickAction(dt);
        if(triggers.Count>0) FindExecution(true,out _);
        if(ScriptedInput) return;
        var move=Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical")),1);
        if (arena.Orbit)
        {
            if (!arena.Orbit.CombatInputReady) return;
            move=arena.Orbit.Movement(move);
        }
        Steer(move,move);
        if(Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            TryDash(move.sqrMagnitude>.1f ? move : actorFacing);
        else if(arena.Run)
        {
            int skill=arena.Run.Pressed();
            if(skill>=0) TrySkill(skill);
            else if(Input.GetMouseButton(0) && arena.Orbit.CanSwing) TryBasic();
        }
        else if(Input.GetKeyDown(KeyCode.Alpha1)) TrySkill(0);
        else if(Input.GetKeyDown(KeyCode.Alpha2)) TrySkill(1);
        else if(Input.GetKeyDown(KeyCode.Alpha3)) TrySkill(2);
        else if(Input.GetKeyDown(KeyCode.Alpha4)) TrySkill(3);
        else if(Input.GetKeyDown(KeyCode.Alpha5)) TryHammer();
        else if(Input.GetMouseButton(0) && (!arena.Orbit || arena.Orbit.CanSwing)) TryBasic();
    }

    bool ValidTrigger(SkillTrigger<Enemy> r)
    {
        if (!arena.Playing || Health<=0 || !r.Target || !r.Target.Alive || r.Target.HammerDownLocked || !r.Target.gameObject.activeInHierarchy ||
            Remaining[0]>0 || Build.GetForm(0)!=Form.Execute || !arena.Enemies.Contains(r.Target)) return false;
        if (!r.Free && (r.Target.CurrentControl!=Enemy.Control.Airborne || r.Target.LaunchVersion!=r.TargetVersion)) return false;
        Vector3 pos=r.Target.transform.position;
        Vector3 near=NearSide(transform.position,pos);
        return Vector3.Distance(transform.position,pos)<=7.8f && (near-Confine(near)).sqrMagnitude<.0001f;
    }
    bool CanDispatch(SkillTrigger<Enemy> request) =>
        (!Busy || InBasicCancelWindow || CanCancelRecovery) &&
        (request.Free || arena.CanSee(request.Target));

    int CompareExecutionTargets(SkillTrigger<Enemy> a,SkillTrigger<Enemy> b)
    {
        if(!a.Free && !b.Free)
        {
            int health=b.Target.BaseMaxHealth.CompareTo(a.Target.BaseMaxHealth);
            if(health!=0) return health;
            int center=arena.CenterOffset(a.Target).CompareTo(arena.CenterOffset(b.Target));
            if(center!=0) return center;
        }
        Vector3 first=a.Target.transform.position-transform.position, second=b.Target.transform.position-transform.position;
        return first.sqrMagnitude.CompareTo(second.sqrMagnitude);
    }
    bool FindExecution(bool ready,out SkillTrigger<Enemy> request) =>
        triggers.Find(Time.time,ValidTrigger,ready ? CanDispatch : (System.Predicate<SkillTrigger<Enemy>>)null,CompareExecutionTargets,out request)>=0;
    public bool ExecutionReady => triggers.Count>0 && FindExecution(true,out _);
    public bool ExecutionPending => triggers.Count>0 && FindExecution(false,out _);
    bool InBasicCancelWindow => current==Basic && elapsed<duration*.25f;
    bool CanCancelRecovery => current>=Basic && !IsGuard &&
        (current==3 && form!=Form.Pommel ? Time.time>=parryUntil : struck);
    bool InLateRecovery => !IsChannel && CanCancelRecovery && elapsed>=duration*.82f;

    public void Steer(Vector3 move,Vector3 facing)
    {
        if(Health<=0 || !arena.Playing || arena.InputPaused || (Busy && !IsChannel && !IsGuard)) return;
        float factor=IsChannel ? (Build.Has(Mod.Swift)? .92f:.58f) : IsGuard?.36f:1;
        transform.position=Confine(transform.position+Vector3.ClampMagnitude(move,1)*(factor*speed*Time.deltaTime));
        if(!IsChannel && facing.sqrMagnitude>.001f)
        {
            actorFacing=facing.normalized;
            rig.rotation=Quaternion.LookRotation(actorFacing);
        }
    }

    public bool TryDash(Vector3 heading)
    {
        if((Busy && !CanCancelRecovery) || !arena.Playing || arena.InputPaused || Health<=0 || Time.time<nextDash) return false;
        if(Busy) EndAction();
        if(heading.sqrMagnitude>.001f) actorFacing=heading.normalized;
        nextDash=Time.time+(arena.Run && arena.Run.Holds(0)?.8f:1.15f);
        invulnerableUntil=Mathf.Max(invulnerableUntil,Time.time+.14f);
        Begin(Dodge,null,triggers.Begin(-1));
        landing=Confine(start+direction*2.45f);
        return true;
    }

    internal void EnterRoom(float hp)
    {
        ResetForSkillLab();
        Health=Mathf.Clamp(hp,1,MaxHealth);
        transform.position=artPosition=new Vector3(0,0,-5);
    }

    public void ResetEncounter()
    {
        StopAllCoroutines();
        triggers.Clear();
        if(Busy) EndAction();
        actorFacing=Vector3.forward;
        rig.localPosition=Vector3.zero;
        rig.rotation=Quaternion.identity;
        combo=0;
        lastSwing=float.NegativeInfinity;
    }

    internal void ResetForSkillLab()
    {
        ResetEncounter();
        Health=MaxHealth;
        System.Array.Clear(Remaining,0,Remaining.Length);
        HammerRemaining=0;
        nextDash=invulnerableUntil=parryUntil=0;
        transform.position=Vector3.zero;
        artPosition=transform.position;
    }

    public bool TrySkill(int slot)
    {
        if(Health<=0 || !arena.Playing || arena.InputPaused || slot<0 || slot>7) return false;
        if(arena.Run && !arena.Run.Equipped(slot)) return false;
        if(slot>=4) return CastSpell(slot);
        if(arena.Slice && slot!=1) return false;
        if(slot==0 && Build.GetForm(0)==Form.Execute)
        {
            if(!FindExecution(true,out var request)) return false;
            if(Busy) EndAction();
            triggers.DiscardPending();
            Begin(0,request.Target,request.Chain);
            return true;
        }
        if(slot==2 && IsChannel) {finishing=true; return true;}
        if(slot==3 && IsGuard) {EndAction(); return true;}
        if(Remaining[slot]>0 || (Busy && !InLateRecovery && !(slot==3 && InBasicCancelWindow))) return false;
        Enemy target=null;
        if(slot==0)
        {
            var chosen=Build.GetForm(0);

            if(chosen==Form.Base)
            {
                target=arena.SelectTarget(transform.position,actorFacing,7);
                if (!target) return false;
                if (arena.Orbit)
                {
                    Vector3 near=NearSide(transform.position,target.transform.position);
                    if ((near-Confine(near)).sqrMagnitude>.0001f) return false;
                }
            }
        }
        if(Busy) EndAction();
        Begin(slot,target,triggers.Begin(slot));
        return true;
    }

    public bool TryBasic()
    {
        if(Health<=0 || Busy || !arena.Playing || arena.InputPaused) return false;
        combo=Time.time-lastSwing<.85f?(combo+1)%3:0;
        lastSwing=Time.time;
        Begin(Basic,null,triggers.Begin(-1));
        return true;
    }

    static Vector3 NearSide(Vector3 from,Vector3 target) =>
        Vector3.MoveTowards(target,from,.82f);

    void Begin(int slot,Enemy target,SkillChain source)
    {
        current=slot;
        chain=source;
        locked=target;
        start=transform.position;
        form=slot>=0 && slot!=Hammer?Build.GetForm(slot):Form.Base;
        direction=target?(target.transform.position-start).normalized:actorFacing;
        if(direction.sqrMagnitude<.001f) direction=Vector3.forward;
        rig.rotation=Quaternion.LookRotation(direction);
        elapsed=0;
        struck=finishing=false;
        circles=0;
        fused=null;
        duration=slot==Dodge?.17f:slot==Basic?.36f:slot==0?.52f:slot==1?.30f:slot==2?.55f:.38f;
        if(IsChannel) duration=2.4f;
        if(slot==3 && R(27)) duration=.5f;
        if(IsGuard) duration=2f;
        if(slot>=0 && slot!=Hammer && !IsChannel && !IsGuard)
            Remaining[slot]=cooldown[slot]*(arena.Run?arena.Run.Recovery(slot):1)+(form==Form.Pommel && Build.Has(Mod.LongStun)?1.5f:0);
        if(slot>=0 && slot<4) CastBonus(slot);
        if(slot==0)
        {
            landing=Confine(target ? (arena.Orbit ? NearSide(start,target.transform.position) : target.transform.position-direction*.82f) : start+direction*.95f);
            if(form==Form.Execute) {Executions++; LastExecutionChain=chain.Id; BeginPress();}
        }
        if(IsChannel && Build.Has(Mod.Fusion) && Remaining[1]<=0)
        {
            Remaining[1]=cooldown[1];
            fused=new WaveBudget();
        }
        if(slot==3 && (form==Form.Echo || form==Form.Base)) parryUntil=Time.time+(R(27)?.4f:ParryWindow);
        if(slot>=Basic && slot!=3 && slot!=Hammer && !(slot==0 && form==Form.Execute))
            arena.Sound(slot==Basic?"slash":slot==0?"leap":slot==1?"wave":"spin");
    }

    void EndAction()
    {
        if (current==0 && form==Form.Execute) ReleasePress();
        if (current==Hammer) ReleaseHammer();
        if(IsChannel || IsGuard) Remaining[current]=cooldown[current]*(arena.Run?arena.Run.Recovery(current):1);
        current=Idle;
        parryUntil=0;
        parryContact=-1f;
        fused=null;
        rig.localPosition=Vector3.zero;
        rig.rotation=Quaternion.LookRotation(actorFacing);
        weapon.localRotation=Quaternion.identity;
    }
}
