using UnityEngine;
using System.Collections.Generic;

internal enum Foe { Scout, Heavy, Lantern, Seer, Runner, Weaver, King, Oracle }

public sealed partial class Enemy
{
    enum Move { None, Volley, Hex, Charge, Dash, Lattice, Link }
    internal Foe Role {get; private set;}
    internal static readonly string[] Titles={"巡炉偶","守炉卫","焰眼","咒印师","裂阵者","结界师","守炉之王","霜镜女皇"};
    internal string RoleName => Titles[(int)Role];
    internal Color Accent => Role switch {
        Foe.Lantern=>new Color(1,.52f,.08f), Foe.Seer=>new Color(1,.24f,.92f),
        Foe.Runner=>new Color(1,.18f,.09f), Foe.Weaver=>new Color(.3f,1,.53f),
        Foe.Oracle=>new Color(.23f,.71f,1), _=>new Color(1,.44f,.08f)
    };
    ForgeArena field;
    Move move;
    float readyAt,remaining,windup,dashElapsed;
    int pattern;
    bool struck,customBody;
    Vector3 aim,origin,destination;
    const int MaxVolley=7;
    readonly Vector3[] zones=new Vector3[MaxVolley];
    int zoneCount;
    readonly List<LineRenderer> tell=new();
    int shown;
    Transform mantle;
    Enemy linked;
    LineRenderer tether;
    internal int SpecialCount {get;private set;}
    internal bool Casting => move!=Move.None;
    internal string Alert => move switch {
        Move.Charge=>"突进  ·  横移避开红线", Move.Hex=>"咒印  ·  改变跑动方向",
        Move.Volley=>Role==Foe.Lantern && remaining>AimLock?"瞄准  ·  橙线加粗后变向":"齐射  ·  侧闪或弹反", Move.Lattice=>"冰棱  ·  离开蓝色带",
        Move.Link=>"结界  ·  近身或打断", _=>""
    };
    bool Furious => Health<=MaxHealth*.5f;
    bool Wide => Role==Foe.King;
    float LaneRadius => Wide?1.25f:.86f;
    internal void Specialize(ForgeArena arena,Foe role,float delay)
    {
        field=arena;
        Role=role;
        name=RoleName;
        readyAt=Time.time+delay;
        if(role==Foe.Heavy || role==Foe.Scout) return;
        if(role==Foe.Runner) stats.speed=4.2f;
        if(role==Foe.Weaver) stats.speed=2.6f;
        if(role==Foe.Oracle) stats.speed=3.1f;
        CreateRegalia();
    }

    void ResetMove()
    {
        if(move!=Move.None) readyAt=Time.time+.95f;
        move=Move.None;
        HideMarks();
        linked=null;
        if(tether) tether.enabled=false;
    }

    float nextFrost;
    internal void WaveStagger()
    {
        if(Time.time<nextFrost) return;
        if(Wide || Role==Foe.Oracle) nextFrost=Time.time+4;
        Stagger(.42f);
    }

    internal void WaveDamage(float power)
    {
        if(field && Vector3.Distance(target.transform.position,transform.position)>4)
            foreach(var ally in field.Enemies)
                if(ally && ally.Alive && ally.linked==this && ally.move==Move.Link)
                { power*=.32f; break; }
        Hit(power);
    }

    internal static float SegmentDistance(Vector3 p,Vector3 a,Vector3 b)
    {
        Vector3 span=b-a;
        float t=Mathf.Clamp01(Vector3.Dot(p-a,span)/Mathf.Max(.00001f,span.sqrMagnitude));
        return Vector3.Distance(p,a+span*t);
    }
    static Vector3 Clip(Vector3 p) => Fighter.Confine(p);
    static float Wall(float x,float v) => Mathf.Abs(v)<.0001f?100:(Mathf.Sign(v)*10.9f-x)/v;
    Vector3 Forecast(float seconds) => field.Run.Forecast(seconds);
    void Face(Vector3 p)
    {
        Vector3 delta=p-transform.position;
        if(delta.sqrMagnitude>.001f) transform.rotation=Quaternion.LookRotation(delta);
    }
    bool TickRole(float dt)
    {
        if(!field || Role==Foe.Heavy || Role==Foe.Scout) return false;
        if(move!=Move.None) { Progress(dt); return true; }
        if(action!=Action.Pursue) return false;
        Vector3 gap=target.transform.position-transform.position;
        float d=gap.magnitude;
        bool melee=Role==Foe.Runner || Wide;
        if(Time.time>=readyAt && d<=(melee?15:18))
        {
            if(melee)
            {
                if(d<3.2f) return false;
                StartMove(Move.Charge,Wide?.96f:.82f);
            }
            else if(Role==Foe.Seer) StartMove(Move.Hex,1.22f);
            else if(Role==Foe.Oracle && pattern%2==1) StartMove(Move.Lattice,Furious?1.06f:1.34f);
            else if(Role==Foe.Weaver && pattern%2==0 && FindAlly()) StartMove(Move.Link,3.4f);
            else StartMove(Move.Volley,Role==Foe.Oracle?.92f:.86f);
            return true;
        }
        if(melee) return false;
        Face(target.transform.position);
        float range=Role==Foe.Oracle?6.6f:7.6f;
        var step=d>range+1?gap.normalized:d<range-1?-gap.normalized*.66f:
            Vector3.Cross(Vector3.up,gap.normalized)*.55f;
        foreach(var other in field.Enemies)
        {
            if(!other || other==this || !other.Alive) continue;
            var away=transform.position-other.transform.position;
            if(away.sqrMagnitude<2.25f) step+=away.normalized*.8f;
        }
        transform.position=Clip(transform.position+Vector3.ClampMagnitude(step,1)*stats.speed*dt);
        return true;
    }

    bool FindAlly()
    {
        linked=null;
        foreach(var e in field.Enemies)
            if(e && e!=this && e.Alive && (!linked || e.Health>linked.Health)) linked=e;
        return linked;
    }

    const float AimLock=.43f;
    float BoltSpeed => Role==Foe.Lantern?15f:12f;
    void AimVolley(float lead)
    {
        float distance=Vector3.Distance(origin,target.transform.position);
        aim=Forecast(lead+Mathf.Min(1.1f,distance/BoltSpeed));
        if(Role==Foe.Lantern)
        {
            // Refine travel time using the predicted intercept, including lateral travel.
            for(int i=0;i<2;i++)
                aim=Forecast(lead+Vector3.Distance(origin,aim)/BoltSpeed);
        }
        Face(aim);
        zoneCount=Role==Foe.Oracle?(Furious?MaxVolley:5):Role==Foe.Weaver?1:3;
        float spread=Role==Foe.Oracle?16:Mathf.Clamp(Mathf.Atan2(1.48f,Vector3.Distance(origin,aim))*Mathf.Rad2Deg,5,22);
        for(int i=0;i<zoneCount;i++)
        {
            var ray=zones[i]=Quaternion.Euler(0,(i-(zoneCount-1)*.5f)*spread,0)*transform.forward;
            Path(origin,origin+ray*Mathf.Min(Wall(origin.x,ray.x),Wall(origin.z,ray.z)),Accent,
                Role==Foe.Lantern?(lead<=AimLock?.095f:.035f):.055f);
        }
    }

    void StartMove(Move kind,float duration)
    {
        move=kind;
        windup=remaining=duration;
        origin=transform.position;
        pattern++;
        struck=false;
        field.Sound(kind==Move.Charge?"leap":"wave");
        var p=target.transform.position;
        float dist=Vector3.Distance(origin,p);
        aim=Forecast(duration);
        Face(kind==Move.Link?linked.transform.position:aim);
        switch(kind)
        {
            case Move.Volley:
                AimVolley(duration);
                break;
            case Move.Hex:
                zoneCount=3;
                for(int i=0;i<3;i++)
                {
                    zones[i]=Forecast(.27f+i*.53f);
                    if(i>0 && Vector3.Distance(zones[i],zones[0])<1)
                        zones[i]=Clip(zones[0]+transform.right*(i==1?3:-3));
                    Circle(zones[i],1.78f,Accent);
                }
                break;
            case Move.Charge:
                Face(Forecast(duration+.29f));
                destination=Clip(origin+transform.forward*Mathf.Min(16,dist+4));
                Band(origin,destination,LaneRadius,Wide?new Color(1,.15f,.04f):Accent);
                if(Wide) Circle(destination,2.7f,new Color(1,.15f,.04f));
                break;
            case Move.Lattice:
                bool across=pattern%4==0;
                zoneCount=Furious?6:3;
                for(int i=0;i<zoneCount;i++)
                {
                    var axis=(i<3)==across?Vector3.right:Vector3.forward;
                    float place=Mathf.Clamp(Vector3.Dot(axis,aim),-5.5f,5.5f)+(i%3-1)*4.6f;
                    zones[i]=axis*place;
                    // Store the lane normal independently of a possible zero coordinate.
                    var along=Vector3.Cross(Vector3.up,axis)*10.6f;
                    Band(zones[i]-along,zones[i]+along,.92f,Accent);
                }
                break;
            case Move.Link:
                if(!tether) tether=Trace(Accent,.12f);
                tether.enabled=true;
                tether.positionCount=2;
                FollowLink();
                break;
        }
    }
    void FollowLink()
    {
        tether.SetPosition(0,transform.position+Vector3.up);
        tether.SetPosition(1,linked.transform.position+Vector3.up*1.25f);
    }
    void Progress(float dt)
    {
        if(move==Move.Volley && Role==Foe.Lantern && remaining>AimLock)
        {
            HideMarks();
            AimVolley(Mathf.Max(AimLock,remaining-dt));
        }
        remaining-=dt;
        if(move==Move.Link)
        {
            if(!linked || !linked.Alive || remaining<=0) { Complete(1.15f); return; }
            FollowLink();
            return;
        }
        if(move==Move.Dash)
        {
            var prev=transform.position;
            dashElapsed+=dt;
            float u=dashElapsed/(Wide?.49f:.37f);
            transform.position=Vector3.Lerp(origin,destination,u);
            if(!struck && SegmentDistance(target.transform.position,prev,transform.position)<=LaneRadius)
            {
                struck=true;
                target.Receive(this,stats.damage*(Wide?1.15f:1.42f));
                if(move!=Move.Dash) return;
            }
            if(u>=1)
            {
                field.Ripple(destination,Wide?2.7f:1.1f,Accent);
                if(Wide && !struck && Vector3.Distance(destination,target.transform.position)<2.7f)
                    target.Receive(this,stats.damage);
                if(move==Move.Dash) Complete(Wide?4.6f:3.2f);
            }
            return;
        }
        if(remaining>0) return;
        SpecialCount++;
        HideMarks();
        LastStrikeFrame=Time.frameCount;
        switch(move)
        {
            case Move.Charge:
                move=Move.Dash;
                if(Wide) Circle(destination,2.7f,new Color(1,.15f,.04f));
                dashElapsed=0;
                field.Sound("shadow-shift");
                return;
            case Move.Volley:
                field.Sound("wave");
                for(int i=0;i<zoneCount;i++)
                    StartCoroutine(Bolt(zones[i],pattern,stats.damage*(Role==Foe.Oracle?.57f:.92f)));
                Complete(Role==Foe.Oracle?1.65f:2.3f);
                return;
            case Move.Hex:
                bool overlap=false;
                for(int i=0;i<zoneCount;i++)
                {
                    var center=zones[i];
                    field.Ripple(center,1.78f,Accent);
                    if(Vector3.Distance(center,target.transform.position)<=1.78f) overlap=true;
                }
                if(overlap) target.Hazard(stats.damage*1.46f);
                field.Sound("press-impact");
                Complete(2.75f);
                return;
            case Move.Lattice:
                bool hit=false;
                for(int i=0;i<zoneCount;i++)
                {
                    var axis=(i<3)==(pattern%4==0)?Vector3.right:Vector3.forward;
                    var along=Vector3.Cross(Vector3.up,axis)*10.6f;
                    Flash(zones[i]-along,zones[i]+along,Accent);
                    if(Mathf.Abs(Vector3.Dot(target.transform.position-zones[i],axis))<=.92f) hit=true;
                }
                if(hit) target.Hazard(stats.damage*.93f);
                field.Sound("press-impact");
                var old=transform.position;
                transform.position=new Vector3(old.x>=0?-6:6,0,old.z>0?-5:5);
                field.Ripple(old,2,Accent);
                field.Ripple(transform.position,2,Accent);
                Complete(1.65f);
                return;
        }
    }

    void Complete(float wait)
    {
        ResetMove();
        readyAt=Time.time+wait;
        action=Action.Recover;
        actionTime=.58f;
        attackInProgress=false;
    }

    int lastVolleyHit=-1;
    System.Collections.IEnumerator Bolt(Vector3 dir,int cast,float power)
    {
        var bolt=Part(transform,"星火",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.38f,Accent);
        Glow(bolt,Accent);
        var tail=Trace(Accent,.095f);
        tail.positionCount=2;
        var p=transform.position;
        var from=target.transform.position;
        for(float t=0;t<2.35f && Alive && target.Health>0 && lastVolleyHit!=cast;)
        {
            var start=p;
            float dt=Time.deltaTime;
            t+=dt;
            p+=dir*(dt*BoltSpeed);
            bolt.transform.position=p+Vector3.up;
            tail.SetPosition(0,p+Vector3.up);
            tail.SetPosition(1,p+Vector3.up-dir*.85f);
            var to=target.transform.position;
            if(dt>0 && SegmentDistance(Vector3.zero,start-from,p-to)<=.62f)
            {
                lastVolleyHit=cast;
                target.Receive(this,power);
                break;
            }
            if(Mathf.Abs(p.x)>10.9f || Mathf.Abs(p.z)>10.9f) break;
            from=to;
            yield return null;
        }
        if(bolt) Destroy(bolt.gameObject);
        if(tail) Destroy(tail.gameObject);
    }
}
