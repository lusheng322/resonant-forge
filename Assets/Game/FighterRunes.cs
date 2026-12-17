using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class Fighter
{
    public float Shield {get; private set;}
    int lightningCasts,previousSkill;
    bool savedOnce;
    float nextSpell, nextArc, nextBurn;
    Transform effectsRoot;
    static readonly Color Ice=new Color(.25f,.85f,1), Fire=new Color(1,.38f,.08f),
        Volt=new Color(1,.85f,.23f), VoidTint=new Color(.82f,.41f,1);
    bool R(int id) => arena.Run && arena.Run.Rune(id);
    void ShieldUp(float amount) => Shield=Mathf.Min(60,Shield+amount);
    void Heal(float amount) { if(Health>0) Health=Mathf.Min(MaxHealth,Health+amount); }

    internal void InitRunes(int ward)
    {
        if(effectsRoot) Destroy(effectsRoot.gameObject);
        effectsRoot=new GameObject("战场术式").transform;
        effectsRoot.SetParent(arena.transform,false);
        Shield=Mathf.Min(60,ward);
        lightningCasts=0;
        previousSkill=-1;
        savedOnce=false;
        nextSpell=nextArc=nextBurn=0;
    }
    void CastBonus(int skill)
    {
        if(!arena.Run) return;
        if(previousSkill<0 && arena.Run.Holds(5)) ShieldUp(20);
        if(previousSkill>=0 && previousSkill!=skill && arena.Run.Holds(1))
            Remaining[previousSkill]=Mathf.Max(0,Remaining[previousSkill]-1);
        previousSkill=skill;
        ShieldUp(4*arena.Run.Level(8+skill));
        int rank=arena.Run.Level(16+skill);
        if(rank>0) Burst(transform.position,3.6f,rank*6,Volt);
        if(skill==0 && R(15)) invulnerableUntil=Time.time+.55f;
    }
    bool CastSpell(int id)
    {
        if(!arena.Run || (Busy && !InLateRecovery) || Time.time<nextSpell || Remaining[id]>0) return false;
        Vector3 p=transform.position;
        var target=Nearest(p,13);
        if(id==4 && !target) return false;
        if(Busy) EndAction();
        nextSpell=Time.time+.25f;
        Remaining[id]=(id==4?3.1f:id==5?6.5f:id==6?3.4f:7f)*arena.Run.Recovery(id);
        CastBonus(id);
        switch(id)
        {
            case 4: Chain(p); break;
            case 5: StartCoroutine(Frost(p)); break;
            case 6: ShiftStrike(p); break;
            case 7:
                var side=Vector3.Cross(Vector3.up,actorFacing)*1.55f;
                var anchor=Confine(p+actorFacing*.65f+side);
                var second=Confine(p+actorFacing*.65f-side);
                if(Vector3.Distance(p,anchor)<1) anchor=Confine(p-side);
                if(Vector3.Distance(p,second)<1 || Vector3.Distance(anchor,second)<1)
                    second=Confine(p-actorFacing*1.7f);
                if(Vector3.Distance(p,second)<1) second=Confine(p+actorFacing*1.7f);
                StartCoroutine(Tower(anchor));
                if(R(56)) StartCoroutine(Tower(second));
                break;
        }
        arena.Sound(id==6?"shadow-shift":id==4?"parry":"wave");
        return true;
    }
    Enemy Nearest(Vector3 p,float radius,HashSet<Enemy> exclude=null,Enemy skip=null)
    {
        Enemy best=null;
        foreach(var e in arena.Enemies)
        {
            if(!e || !e.Alive || e==skip || (exclude!=null && exclude.Contains(e))) continue;
            float distance=Vector3.Distance(p,e.transform.position);
            if(distance<=radius) { best=e; radius=distance; }
        }
        return best;
    }
    LineRenderer Stroke(Color c,float width)
    {
        var line=new GameObject("术式轨迹").AddComponent<LineRenderer>();
        line.transform.SetParent(effectsRoot,false);
        line.sharedMaterial=Resources.Load<Material>("ForgeMetal");
        var block=new MaterialPropertyBlock();
        block.SetColor("_Color",c);
        block.SetColor("_EmissionColor",c*.62f);
        line.SetPropertyBlock(block);
        line.widthMultiplier=width;
        return line;
    }
    void Ray(Vector3 a,Vector3 b,Color c)
    {
        var line=Stroke(c,.052f);
        line.positionCount=7;
        for(int i=0;i<=6;i++)
        {
            var point=Vector3.Lerp(a,b,i/6f);
            if(i>0 && i<6) point+=new Vector3(.08f,.14f,.09f)*(i%2==0?1:-1);
            line.SetPosition(i,point);
        }
        Destroy(line.gameObject,.19f);
    }
    void Ring(Vector3 center,float radius,Color tint,float duration)
    {
        var line=Stroke(tint,.075f);
        line.loop=true;
        line.positionCount=48;
        for(int i=0;i<48;i++)
        {
            float a=i*Mathf.PI/24;
            line.SetPosition(i,center+new Vector3(radius*Mathf.Cos(a),.075f,radius*Mathf.Sin(a)));
        }
        Destroy(line.gameObject,duration);
    }
    void Burst(Vector3 p,float radius,float damage,Color tint,float stun=0,bool lift=false)
    {
        arena.Ripple(p,radius,tint);
        foreach(var e in arena.Enemies)
            if(e && e.Alive && InRange(e,p,radius)) e.Hit(damage,stun,lift);
    }
    void Push(Vector3 p)
    {
        foreach(var e in arena.Enemies)
            if(e && e.Alive && InRange(e,p,4))
                e.Displace(Confine(e.transform.position+(e.transform.position-p).normalized*2));
    }
    void Bolts(Vector3 p,int count,float step,Vector3 heading)
    {
        var budget=new WaveBudget();
        for(int i=0;i<count;i++)
            arena.Fire(p,Quaternion.Euler(0,(i-(count-1)*.5f)*step,0)*heading,budget);
    }
    IEnumerator EchoBurst(Vector3 p,float radius)
    {
        yield return new WaitForSeconds(.45f);
        if(Health>0) Burst(p,radius,17,VoidTint,.22f);
    }
    IEnumerator Burn(Vector3 p)
    {
        Ring(p,2.4f,Fire,2.4f);
        for(int i=0;i<5 && Health>0;i++)
        {
            Burst(p,2.4f,5,Fire);
            yield return new WaitForSeconds(.46f);
        }
    }
    void Thunder(Vector3 p)
    {
        var hit=new HashSet<Enemy>();
        for(int i=0;i<3;i++)
        {
            var enemy=Nearest(p,8,hit);
            if(!enemy) break;
            hit.Add(enemy);
            var q=enemy.transform.position;
            Ray(q+Vector3.up*6,q,Volt);
            enemy.Hit(14);
        }
    }
    void OnLanding()
    {
        var p=transform.position;
        if(R(12)) StartCoroutine(EchoBurst(p,3));
        if(R(13)) Push(p);
        if(R(14)) StartCoroutine(Burn(p));
        if(R(16)) Thunder(p);
        if(R(17)) ShieldUp(12);
    }
    void OnSpin(bool final,bool hit)
    {
        if(hit && R(26)) Heal(2);
        if(!final) return;
        var p=transform.position;
        if(R(23)) Bolts(p,4,90,actorFacing);
        if(R(24)) StartCoroutine(EchoBurst(p,4));
        if(R(25)) StartCoroutine(Burn(p));
    }
    void OnRiposte()
    {
        if(R(28)) Push(transform.position);
        if(R(29)) Bolts(transform.position,3,23,actorFacing);
        if(R(30)) invulnerableUntil=Time.time+1.2f;
        if(R(31)) Thunder(transform.position);
    }
    internal void WaveContact(Enemy enemy,Vector3 p)
    {
        if(!arena.Run || !arena.Run.Equipped(1)) return;
        p.y=0;
        if(R(19) && enemy.Alive) enemy.WaveStagger();
        if(R(20) && Time.time>=nextArc)
        {
            var other=Nearest(p,5,null,enemy);
            if(other)
            {
                nextArc=Time.time+.18f;
                Ray(p+Vector3.up,other.transform.position+Vector3.up,Volt);
                other.Hit(13);
            }
        }
        if(R(21) && Time.time>=nextBurn)
        {
            nextBurn=Time.time+.6f;
            StartCoroutine(Burn(p));
        }
    }
    void Chain(Vector3 p)
    {
        bool storm=++lightningCasts%3==0 && R(39);
        var hit=new HashSet<Enemy>();
        Enemy first=null;
        for(int i=0;i<(storm?6:R(32)?5:3);i++)
        {
            var e=Nearest(p,storm?35:i==0?13:6,hit);
            if(!e) break;
            hit.Add(e);
            var q=e.transform.position;
            Ray(p+Vector3.up,q+Vector3.up,Volt);
            if(i==0)
            {
                first=e;
                if(R(35)) StartCoroutine(RepeatBolt(e));
                if(R(36)) StartCoroutine(Burn(q));
            }
            e.Hit(32,R(34)?.85f:0);
            if(R(33)) Burst(q,1.9f,10,Volt);
            if(R(38)) ShieldUp(4);
            p=q;
        }
        if(hit.Count==1 && first && first.Alive && R(37)) first.Hit(34);
    }
    IEnumerator RepeatBolt(Enemy e)
    {
        yield return new WaitForSeconds(.48f);
        if(!e || !e.Alive || Health<=0) yield break;
        Ray(e.transform.position+Vector3.up*6,e.transform.position,Volt);
        e.Hit(27);
    }
    IEnumerator Frost(Vector3 p)
    {
        float radius=R(40)?5.4f:3.8f;
        int ticks=R(42)?8:6;
        Ring(p,radius,Ice,.6f*ticks);
        for(int i=0;i<ticks && Health>0;i++)
        {
            bool last=i==ticks-1;
            if(R(47))
                foreach(var e in arena.Enemies)
                    if(e && e.Alive && InRange(e,p,radius+1)) e.Displace(Vector3.MoveTowards(e.transform.position,p,.7f));
            Burst(p,radius,12,i==0?Color.white:Ice,i==0 && R(41)?1.55f:.32f,last && R(44));
            if(R(43) && (i==0 || last)) Bolts(p,4,90,actorFacing);
            if(Vector3.Distance(transform.position,p)<=radius)
            {
                if(R(45)) ShieldUp(4);
                if(R(46)) Heal(2);
            }
            yield return new WaitForSeconds(.6f);
        }
    }
    void ShiftStrike(Vector3 p)
    {
        Vector3 q=Confine(p+actorFacing*(R(48)?7:5));
        transform.position=artPosition=q;
        invulnerableUntil=Time.time+.25f;
        int hits=Cut(p,q,45);
        if(R(49)) StartCoroutine(EchoCut(p,q));
        if(R(50)) StartCoroutine(Burn((p+q)*.5f));
        if(R(51)) arena.Fire(q,-actorFacing);
        if(R(54)) Thunder(q);
        if(R(55) && hits>=2) Remaining[6]*=.5f;
    }
    int Cut(Vector3 a,Vector3 b,float damage)
    {
        Ray(a+Vector3.up,b+Vector3.up,VoidTint);
        arena.Ripple(b,1.3f,VoidTint);
        int hits=0;
        foreach(var enemy in arena.Enemies)
        {
            if(!enemy || !enemy.Alive) continue;
            var p=enemy.transform.position;
            float t=Mathf.Clamp01(Vector3.Dot(p-a,b-a)/Mathf.Max(.001f,(b-a).sqrMagnitude));
            if(Vector3.Distance(p,Vector3.Lerp(a,b,t))>(R(52)?2.6f:1.3f)) continue;
            enemy.Hit(damage,0,R(53));
            hits++;
        }
        return hits;
    }
    IEnumerator EchoCut(Vector3 p,Vector3 q)
    {
        yield return new WaitForSeconds(.4f);
        if(Health>0) Cut(p,q,28);
    }
    Transform Beacon(Vector3 origin)
    {
        var root=new GameObject("鸣炉哨塔").transform;
        root.SetParent(effectsRoot,false);
        root.position=origin;
        var metal=Resources.Load<Material>("ForgeMetal");
        var bronze=new Color(.67f,.38f,.13f);
        var iron=new Color(.14f,.21f,.26f);
        void Part(PrimitiveType type,Vector3 center,Vector3 scale,Color color,Quaternion rotation,bool lit=false)
        {
            var obj=GameObject.CreatePrimitive(type);
            var collider=obj.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            obj.transform.SetParent(root,false);
            obj.transform.localPosition=center;
            obj.transform.localRotation=rotation;
            obj.transform.localScale=scale;
            var mesh=obj.GetComponent<Renderer>();
            mesh.sharedMaterial=metal;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_Color",color);
            if(lit) tint.SetColor("_EmissionColor",color*.8f);
            mesh.SetPropertyBlock(tint);
        }
        void Tier(float y,float width,float height,Color c)
        {
            Part(PrimitiveType.Cylinder,Vector3.up*y,new Vector3(width,height/2,width),c,Quaternion.identity);
        }
        Tier(.12f,.84f,.22f,iron);
        Tier(.27f,.74f,.1f,bronze);
        Tier(.66f,.41f,.75f,iron);
        Tier(1.03f,.64f,.12f,bronze);
        for(int i=0;i<4;i++)
        {
            var rot=Quaternion.Euler(0,45+i*90,0);
            Part(PrimitiveType.Cube,rot*new Vector3(0,1.21f,.28f),new Vector3(.09f,.55f,.10f),bronze,rot*Quaternion.Euler(16,0,0));
        }
        Part(PrimitiveType.Cube,Vector3.up*1.45f,Vector3.one*.35f,Volt,Quaternion.Euler(45,0,45),true);
        return root;
    }

    IEnumerator Tower(Vector3 p)
    {
        int count=R(58)?10:7;
        float delay=R(57)?.45f:.7f;
        Ring(p,.56f,Fire,count*delay);
        var beacon=Beacon(p);
        for(int i=0;i<count && Health>0;i++)
        {
            var e=Nearest(p,12);
            if(e)
            {
                var q=e.transform.position;
                Ray(p+Vector3.up*1.45f,q+Vector3.up,Fire);
                e.Hit(11);
                if(R(59)) Burst(q,1.8f,6,Fire);
                if(R(60) && e.Alive) e.Displace(Vector3.MoveTowards(q,p,.8f));
                if(R(62)) ShieldUp(2);
                if(i==0 && R(63)) StartCoroutine(Burn(q));
            }
            yield return new WaitForSeconds(delay);
        }
        Destroy(beacon.gameObject);
        if(R(61) && Health>0) Burst(p,4,35,Fire,0,true);
    }
}
