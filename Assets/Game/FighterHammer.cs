using UnityEngine;

public sealed partial class Fighter
{
    const float HammerRange=2.35f, HammerStep=.82f;
    const float HammerStepTime=.19f, HammerCooldown=4f, HammerDamage=44f;
    internal const int SlamStrikeFrame = 26;
    internal const float SlamStrikePhase = (float)SlamStrikeFrame / PlayerHammerPoses.LastFrame;
    Transform slamHammer;
    Vector3 hammerContact;

    public float HammerRemaining { get; private set; }
    public bool HammerReady => CanStartHammer && FindHammerTarget();

    bool CanStartHammer => arena.SkillLabMode && arena.Playing && !arena.InputPaused && Health>0 &&
        HammerRemaining<=0 && (!Busy || CanCancelRecovery);

    Enemy FindHammerTarget()
    {
        Enemy best=null;
        float closest=HammerRange*HammerRange;
        foreach(var enemy in arena.Enemies)
        {
            if(!enemy || !enemy.HammerAvailable) continue;
            float distance=(enemy.transform.position-transform.position).sqrMagnitude;
            if(distance>closest || (best && distance==closest) || !arena.CanSee(enemy)) continue;
            closest=distance;
            best=enemy;
        }
        return best;
    }

    internal bool TryHammer()
    {
        if(!CanStartHammer) return false;
        Enemy target=FindHammerTarget();
        if (!target || !art) return false;
        if (!slamHammer)
        {
            slamHammer = art.MountSlamHammer();
            if (slamHammer) slamHammer.gameObject.SetActive(false);
        }
        if (!slamHammer || !target.TryHoldForHammer()) return false;
        if(Busy) EndAction();
        Begin(Hammer,target,triggers.Begin(Hammer));
        duration = art.GreatswordSlamDuration;
        HammerRemaining=HammerCooldown;

        Vector3 position=target.transform.position;
        landing=Confine(Vector3.MoveTowards(start,NearSide(start,position),HammerStep));
        hammerContact = position;
        weapon.gameObject.SetActive(false);
        art.ClearBladeTrail();
        art.SetSwordVisible(false);
        slamHammer.gameObject.SetActive(true);
        return true;
    }

    void TickHammer()
    {
        transform.position=Vector3.Lerp(start,landing,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,HammerStepTime,elapsed)));
        if(!struck && elapsed >= duration * SlamStrikePhase)
        {
            struck=true;
            if(locked && locked.Alive)
            {
                Vector3 groundContact=hammerContact;
                groundContact.y=0f;
                if(Vector3.Distance(groundContact,locked.transform.position)<=.85f)
                {
                    locked.Hit(HammerDamage);
                    arena.Sound("press-impact");
                    arena.Ripple(groundContact,.92f,new Color(1f,.64f,.23f));
                }
            }
        }
        if(elapsed>=duration) EndAction();
    }

    void PresentHammer()
    {
        art.PresentSlamHammer(elapsed / duration);
    }

    void ReleaseHammer()
    {
        if(locked) locked.ReleaseHammerHold();
        if(slamHammer) slamHammer.gameObject.SetActive(false);
        weapon.gameObject.SetActive(true);
        if(art) art.SetSwordVisible(true);
    }
}
