using System.Collections;
using UnityEngine;

public sealed partial class Fighter
{
    const float DriveStart=.085f, RevealTime=.12f, GroundContact=.36f, PressEnd=.46f;
    Vector3 pressAnchor, bladeRest;
    float initialLift;
    float PressDrive => Mathf.InverseLerp(DriveStart,GroundContact,elapsed);
    bool revealed, wasAirborne, holding, aborting;
    float abortLift;
    string pressTarget;
    public int ExecutionContacts {get; private set;}
    public float PressVisualHeight => current==0 && form==Form.Execute ? rig.localPosition.y : 0f;
    internal bool ReverseGripReady => art && art.ReverseGripReady;
    Vector3 PressFacing => (direction*.38f+Vector3.Cross(Vector3.up,direction)*.92f).normalized;

    void BeginPress()
    {
        duration=PressEnd;
        pressTarget=locked.name;
        pressAnchor=locked.transform.position;
        bladeRest=weapon.localPosition;
        wasAirborne=locked.CurrentControl==Enemy.Control.Airborne;
        initialLift=locked.HoldForPress();
        holding=true;
        revealed=aborting=false;
        if (art) art.ClearBladeTrail();
        rig.gameObject.SetActive(false);
        StartCoroutine(ShadowBurst(start+Vector3.up*.95f,false));
        arena.Sound("shadow-shift");
        TracePress("begin");
        TracePress("vanish");
    }

    void TracePress(string phase,string detail="")
    {
        Debug.Log($"ANVIL {phase} frame={Time.frameCount} time={Time.time:F3} target={pressTarget} heavy={(locked && locked.Heavy)} air={wasAirborne} chain={chain.Id} {detail}");
    }

    void TickPress()
    {
        if(aborting)
        {
            float t=Mathf.Clamp01(elapsed/duration);
            rig.localPosition=Vector3.up*Mathf.Lerp(abortLift,0,Mathf.SmoothStep(0,1,t));
            if(t>=1) EndAction();
            return;
        }
        if (!struck)
        {
            if (!locked || !locked.Alive || !locked.gameObject.activeInHierarchy ||
                !arena.Enemies.Contains(locked) || !locked.ExecutionHeld)
            { AbortPress(); return; }
            Vector3 target=locked.transform.position;
            Vector3 near=NearSide(start,target);
            if ((target-pressAnchor).sqrMagnitude>1.8f*1.8f || (target-start).sqrMagnitude>7.8f*7.8f ||
                (Confine(near)-near).sqrMagnitude>.0001f)
            { AbortPress(); return; }

            if (elapsed < DriveStart) return;
            landing=near;
            float drive=PressDrive;
            float fall=drive*(.6f+.4f*drive);
            Vector3 side=Vector3.Cross(Vector3.up,direction);
            Vector3 overhead=Confine(target-direction*.29f-side*.76f);
            transform.position=Vector3.Lerp(overhead,landing,fall);
            rig.localPosition=Vector3.up*((wasAirborne?2.06f+initialLift:2.28f)*(1-fall))+direction*(.17f*fall);
            rig.rotation=Quaternion.LookRotation(PressFacing)*Quaternion.Euler(8+22*fall,0,-8);
            weapon.localPosition=bladeRest+new Vector3(-.36f,.22f,.27f);
            weapon.rotation=Quaternion.LookRotation(Vector3.down,direction);
            float enemyLift=initialLift*(1-fall);
            locked.PressPose(enemyLift,Mathf.Lerp(wasAirborne?-24f:-8f,-48f,fall));
            if (!revealed && elapsed>=RevealTime)
            {
                revealed=true;
                rig.gameObject.SetActive(true);
                StartCoroutine(ShadowBurst(rig.position+Vector3.up*.95f,true));
                TracePress("reveal",$"height={rig.localPosition.y:F2} offset={(transform.position-target).magnitude:F2} drive={drive:F3}");
            }
            if(elapsed>=GroundContact) ContactPress();
        }
        else
        {
            float recovery=Mathf.InverseLerp(GroundContact,PressEnd,elapsed);
            rig.localPosition=direction*(.17f*(1f-recovery));
            weapon.localRotation=Quaternion.Euler(Mathf.Lerp(77,0,recovery),0,0);
            rig.rotation=Quaternion.Slerp(Quaternion.LookRotation(PressFacing)*Quaternion.Euler(30,0,-8),
                Quaternion.LookRotation(direction),recovery);
        }
        if(elapsed>=duration) EndAction();
    }

    IEnumerator ShadowBurst(Vector3 origin,bool arrival)
    {
        var material=Resources.Load<Material>("ForgeMetal");
        var container=new GameObject(arrival ? "凌空处决 · 现身" : "凌空处决 · 消失");
        container.transform.SetParent(arena.transform,false);
        container.transform.position=origin;
        arena.TrackEffect(container.transform);
        var tint=new MaterialPropertyBlock();
        tint.SetColor("_Color",arrival ? new Color(.46f,1f,1f) : new Color(.31f,.75f,1f));
        var strokes=new LineRenderer[5];
        for (int i=0;i<strokes.Length;i++)
        {
            var line=new GameObject("闪痕").AddComponent<LineRenderer>();
            line.transform.SetParent(container.transform,false);
            line.useWorldSpace=false;
            line.positionCount=2;
            line.sharedMaterial=material;
            line.SetPropertyBlock(tint);
            Vector3 radial=Quaternion.Euler(0,i*72f,0)*Vector3.forward;
            line.SetPosition(0,radial*.13f+Vector3.up*(arrival?.44f:-.23f));
            line.SetPosition(1,radial*(arrival?.56f:.92f)+Vector3.up*(arrival?-.54f:.24f));
            strokes[i]=line;
        }
        for(float time=0;time<.135f;time+=Time.deltaTime)
        {
            float t=time/.135f;
            container.transform.localScale=Vector3.one*Mathf.Lerp(.5f,1.32f,t);
            foreach (var line in strokes) line.widthMultiplier=.10f*(1f-t);
            yield return null;
        }
        Destroy(container);
    }

    void ContactPress()
    {
        struck=true;
        ExecutionContacts++;
        var victim=locked;
        Vector3 impact=victim.transform.position;
        float before=victim.Health;
        victim.LandPress();
        holding=false;
        victim.Hit(57);
        arena.Sound("press-impact");
        bool wide=Build.Has(Mod.LeapArea), launch=Build.Has(Mod.ShockLaunch);
        if(wide || launch)
            LeapSplash(impact,wide,launch,Build.Has(Mod.LeapStun)?.74f:0);
        else arena.Ripple(impact,1.2f,new Color(1,.67f,.2f));
        TracePress("contact",$"hpBefore={before} hpAfter={victim.Health} episode={victim.ControlEpisode} grounded={rig.localPosition.y:F2} cue=press-impact");
    }

    void AbortPress()
    {
        TracePress("abort");
        transform.position=revealed?Confine(transform.position):start;
        if(!revealed) rig.localPosition=Vector3.zero;
        if(holding && locked) locked.ReleasePress();
        holding=false;
        rig.gameObject.SetActive(true);
        if(Health<=0) { EndAction(); return; }
        aborting=true;
        abortLift=rig.localPosition.y;
        duration=.10f;
        elapsed=0;
    }

    void ReleasePress()
    {
        if (holding && locked) locked.ReleasePress();
        holding=false;
        rig.gameObject.SetActive(true);
        if(art)
        {
            art.RestoreGrip();
            art.ClearBladeTrail();
            if (art.isActiveAndEnabled) art.Pose("Idle",0);
        }
        weapon.localPosition=bladeRest;
        TracePress("release");
    }

    void OnDisable()
    {
        if(current==0 && form==Form.Execute) EndAction();
    }
}
