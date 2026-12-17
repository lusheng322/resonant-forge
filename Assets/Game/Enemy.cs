using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed partial class Enemy : MonoBehaviour
{


    private enum Action { Pursue, Windup, Recover }
    internal const float StrikeClipPhase = .62f;
    internal int LastStrikeFrame { get; private set; } = -1;

    [System.Serializable]
    private struct Profile
    {
        public float health, speed, reach, halfAngle, windup, recovery, damage, stunResistance;

        public Profile(float health, float speed, float reach, float halfAngle, float windup,
            float recovery, float damage, float stunResistance)
        {
            this.health = health;
            this.speed = speed;
            this.reach = reach;
            this.halfAngle = halfAngle;
            this.windup = windup;
            this.recovery = recovery;
            this.damage = damage;
            this.stunResistance = stunResistance;
        }
    }

    [SerializeField] private Profile scout = new Profile(46, 3.45f, 1.85f, 47f, .58f, .78f, 9, 0);
    [SerializeField] private Profile warden = new Profile(100, 2.1f, 3f, 65f, 1.14f, 1.25f, 18, .35f);
    [SerializeField] private float heavyStunThreshold = 1.2f;
    [SerializeField] private float stunSoftCap = 2f;
    [SerializeField] private float stunHardCap = 3f;

    public bool Alive => Health > 0;
    public bool Heavy { get; private set; }
    public float Health { get; private set; }
    public float BaseMaxHealth => stats.health;
    public float MaxHealth => trainingHighHealth ? 100000f : BaseMaxHealth;
    internal Vector3 ViewCenter => pose.position + hurtbox.center;
    internal Vector3 HealthBarAnchor
    {
        get
        {
            if(CurrentControl!=Control.Downed) return pose.position+Vector3.up*(hurtbox.height+.14f);
            if(art && art.Head) return art.Head.position+Vector3.up*.50f;
            return pose.TransformPoint(Vector3.up*hurtbox.height)+Vector3.up*.24f;
        }
    }
    internal float ViewHalfHeight => hurtbox.height*.5f;
    internal float ViewHalfWidth => hurtbox.radius;
    public Control CurrentControl => control.State;
    public bool Controlled => CurrentControl != Control.None;
    public int LaunchVersion {get; private set;}
    public int ControlEpisode => control.Episode;
    public bool Telegraphing => Alive && !Controlled && (action == Action.Windup || Casting);
    internal float TimeUntilStrike => Casting?remaining:Telegraphing ? actionTime : 0f;

    private static readonly List<Enemy> active = new List<Enemy>();
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly Color Brass = new Color(.65f, .37f, .14f);
    private static readonly Color Basalt = new Color(.18f, .21f, .24f);
    private static readonly Color Ember = new Color(1f, .36f, .07f);
    private MaterialPropertyBlock tint;

    private Fighter target;
    private Profile stats;
    private CapsuleCollider hurtbox;
    private Transform pose, weapon;
    private ForgeArtActor art;
    private Renderer eye;
    private LineRenderer warning;
    private Action action;
    private float actionTime, motionTime, flashTime, stride;
    private bool attackInProgress;
    private float attackDuration, attackElapsed;
    private float AttackWindup => attackDuration > 0f ? attackDuration * StrikeClipPhase : stats.windup;
    private float AttackRecovery => attackDuration > 0f ? attackDuration - AttackWindup : stats.recovery;
    private bool moving;
    private readonly EnemyControlState control = new EnemyControlState();
    private Vector3 attackDirection;
    private bool trainingMoves = true, trainingAttacks = true, trainingHighHealth;

    float incomingScale=1;
    internal void Tune(float vitality, float force, bool boss, float incoming)
    {
        incomingScale=incoming;
        stats.health *= vitality;
        Health=stats.health;
        stats.damage *= force;
        if(boss)
        {
            stats.speed=2.85f;
            stats.stunResistance=.58f;
            transform.localScale=Vector3.one*1.18f;
        }
    }

    internal void ConfigureTraining(bool moves, bool attacks, bool highHealth)
    {
        if(!Alive) return;
        trainingMoves = moves;
        trainingAttacks = attacks;
        if (!attacks && action == Action.Windup) Interrupt();
        if (highHealth == trainingHighHealth) return;
        trainingHighHealth = highHealth;
        Health = MaxHealth;
    }

    public void Init(Fighter player, bool heavy)
    {
        if (pose != null) throw new System.InvalidOperationException("Enemy already initialized");
        Heavy = heavy;
        target = player;
        stats = heavy ? warden : scout;
        Health = stats.health;
        tint = new MaterialPropertyBlock();
        hurtbox = gameObject.AddComponent<CapsuleCollider>();
        hurtbox.isTrigger = true;
        hurtbox.radius = Heavy ? .76f : .47f;
        hurtbox.height = Heavy ? 2.18f : 1.76f;
        hurtbox.center = Vector3.up * (hurtbox.height * .5f);
        MakeBody();
        if (isActiveAndEnabled) active.Add(this);
    }

    private void OnEnable()
    {
        if (pose == null || !Alive) return;
        if (!active.Contains(this)) active.Add(this);
        warning.enabled=Telegraphing && !ExecutionHeld;
    }

    private void OnDisable()
    {
        active.Remove(this);
        ResetMove();
        if(warning) warning.enabled=false;
        if (!gameObject.activeInHierarchy)
        {
            ReleasePress();
            control.ReleaseHammerHold();
        }
    }

    internal void UseCharacterArt()
    {
        art = ForgeArtActor.Create(pose, Heavy ? "Skeleton_Warrior" : "Skeleton_Minion", Heavy ? 1.9f : 1.62f);
        if (art) attackDuration = art.EnemyAttackDuration(Heavy);
    }

    public bool ExecutionHeld { get; private set; }
    public float HoldForPress()
    {
        ExecutionHeld=true;
        warning.enabled=false;
        return CurrentControl==Control.Airborne ? pose.localPosition.y : 0f;
    }

    public void PressPose(float height,float lean)
    {
        pose.localPosition=Vector3.up*height;
        pose.localRotation=Quaternion.Euler(art ? lean*.32f : lean,0,0);
        if (art) art.Pose(height > .01f ? "Jump_Idle" : "Hit_A", .38f);
    }

    public void ReleasePress()
    {
        if (!ExecutionHeld) return;
        ExecutionHeld=false;
        if (Alive) AnimateBody();
    }

    public void LandPress()
    {
        control.Slam(DownedDuration);
        Interrupt();
        ReleasePress();
    }

    internal bool TryHoldForHammer()
    {
        if (!Alive || !control.TryHoldForHammer()) return false;
        Interrupt();
        if (ExecutionHeld) ReleasePress();
        else AnimateBody();
        return true;
    }

    internal bool HammerDownLocked => control.HammerDownLocked;
    internal void ReleaseHammerHold() => control.ReleaseHammerHold();

    private void Update()
    {
        if (!Alive || target == null || ExecutionHeld) return;
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        motionTime += dt;
        flashTime = Mathf.Max(0, flashTime - dt);
        Vector3 previousPosition = transform.position;

        if (Controlled) control.Advance(dt, DownedDuration);
        else if(!TickRole(dt)) TickAction(dt);

        float distance = Vector3.Distance(previousPosition, transform.position);
        moving = distance > .0001f;
        stride += distance / (Heavy ? 1.45f : 2.1f);
        if (Alive) AnimateBody();
    }

    private void TickAction(float dt)
    {
        Vector3 toward = target.transform.position - transform.position;
        toward.y = 0;
        if (action == Action.Pursue)
        {
            Vector3 facing = toward.sqrMagnitude > .0001f ? toward.normalized : transform.forward;
            if (trainingMoves || trainingAttacks)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing), 520f * dt);
            if (trainingAttacks && toward.magnitude <= stats.reach - .18f && Vector3.Dot(transform.forward, facing) > .95f)
            {
                attackDirection = transform.forward;
                action = Action.Windup;
                attackInProgress = true;
                attackElapsed = 0f;
                actionTime = AttackWindup;
                warning.enabled = true;
                return;
            }

            if (!trainingMoves) return;
            Vector3 separation = Vector3.zero;
            foreach (Enemy neighbor in active)
            {
                if (neighbor == this || !neighbor.Alive) continue;
                Vector3 gap = transform.position - neighbor.transform.position;
                gap.y = 0;
                float distance = gap.magnitude;
                if (distance > .001f && distance < 1.3f)
                    separation += gap / distance * (1.3f - distance);
            }
            Vector3 step = Vector3.ClampMagnitude(facing + separation * 1.4f, 1f);
            transform.position += step * (stats.speed * dt);
            return;
        }

        if (attackInProgress) attackElapsed += dt;
        actionTime -= dt;
        if (actionTime > 0) return;
        if (action == Action.Recover)
        {
            attackInProgress = false;
            action = Action.Pursue;
            return;
        }

        // Enter recovery before resolving the strike. A parry callback can interrupt it.
        warning.enabled = false;
        action = Action.Recover;
        actionTime += AttackRecovery;
        LastStrikeFrame = Time.frameCount;
        if (EnemyStrike.InArc(toward.sqrMagnitude, Vector3.Dot(attackDirection, toward),
            stats.reach, Mathf.Cos(stats.halfAngle * Mathf.Deg2Rad)))
            target.Receive(this, stats.damage);
    }

    bool armored, leader;
    float resistUntil;
    internal void Armor(bool boss)
    {
        armored=true;
        leader=boss;
        stats.stunResistance=Mathf.Max(stats.stunResistance,boss?.58f:.38f);
    }

    internal void Displace(Vector3 destination)
    {
        if(armored && (Casting || action==Action.Windup || Time.time<resistUntil)) return;
        transform.position=Vector3.Lerp(transform.position,destination,armored?(leader?.12f:.3f):1f);
    }

    void ApplyControl()
    {
        if(!Controlled) return;
        if(armored) resistUntil=Time.time+(leader?4.5f:3f);
        Interrupt();
    }

    public void Hit(float damage, float stun = 0, bool launch = false)
    {
        if (!Alive) return;
        Health = Mathf.Max(0, Health - Mathf.Max(0, damage)*incomingScale);
        flashTime = .14f;
        if (!Alive)
        {
            BeginDeath();
            return;
        }
        // Damage always applies. Minor flinches cannot cancel a committed move.
        if(armored && (Time.time<resistUntil || (!launch && stun<.5f))) return;
        if (launch)
        {
            if (control.Launch(Heavy ? .59f : .78f)) LaunchVersion++;
        }
        else control.Stun(stun, stats.stunResistance, heavyStunThreshold, stunSoftCap, stunHardCap);
        ApplyControl();
    }

    private void BeginDeath()
    {
        ResetMove();
        warning.enabled=false;
        hurtbox.enabled=false;
        active.Remove(this);
        ReleasePress();
        StartCoroutine(PlayDeath(CurrentControl==Control.Downed));
    }

    private IEnumerator PlayDeath(bool alreadyDown)
    {
        if(customBody)
        {
            for(float t=0;t<.4f;t+=Time.unscaledDeltaTime)
            {
                mantle.localScale=Vector3.one*(1-t/.4f);
                mantle.Rotate(0,Time.unscaledDeltaTime*460,0);
                yield return null;
            }
            Destroy(gameObject);
            yield break;
        }
        if(!alreadyDown)
        {
            Vector3 initialPosition=pose.localPosition;
            Quaternion initialRotation=pose.localRotation;
            // The heavy target takes longer to give way after the impact.
            float duration=Heavy?.48f:.28f;
            for(float elapsed=0f;elapsed<duration;elapsed+=Time.unscaledDeltaTime)
            {
                float progress=elapsed/duration;
                float fall=Mathf.SmoothStep(0f,1f,progress);
                if (art)
                {
                    pose.localPosition = Vector3.Lerp(initialPosition, Vector3.zero, fall);
                    pose.localRotation = Quaternion.identity;
                    art.Pose(Heavy ? "Death_B" : "Death_A", progress);
                }
                else
                {
                    pose.localPosition=Vector3.Lerp(initialPosition,new Vector3(0f,Heavy?.28f:.22f,-.25f),fall);
                    pose.localRotation=Quaternion.Slerp(initialRotation,Quaternion.Euler(-87f,0f,Heavy?6f:14f),fall);
                }
                yield return null;
            }
            if (art)
            {
                pose.localPosition = Vector3.zero;
                art.Pose(Heavy ? "Death_B" : "Death_A", 1f);
            }
            else
            {
                pose.localPosition=new Vector3(0f,Heavy?.28f:.22f,-.25f);
                pose.localRotation=Quaternion.Euler(-87f,0f,Heavy?6f:14f);
            }
        }

        if(eye) Paint(eye,new Color(.14f,.15f,.16f));
        if (control.HammerDownLocked)
        {
            while (control.HeldForHammer) yield return null;
            yield return new WaitForSeconds(EnemyControlState.HammerAfterhold);
        }
        else yield return new WaitForSecondsRealtime(alreadyDown?.38f:.25f);
        Vector3 rest=pose.localPosition;
        const float sinkDuration=.22f;
        for(float elapsed=0f;elapsed<sinkDuration;elapsed+=Time.unscaledDeltaTime)
        {
            pose.localPosition=rest+Vector3.down*Mathf.SmoothStep(0f,.85f,elapsed/sinkDuration);
            yield return null;
        }
        Destroy(gameObject);
    }

    public void Stagger(float seconds,bool parry=false)
    {
        if (!Alive || (armored && !parry && Time.time<resistUntil)) return;
        control.Stagger(seconds * (Heavy ? .65f : 1f));
        ApplyControl();
    }

    private float DownedDuration => Heavy ? .44f : .66f;

    public bool PinToGround() => Alive && control.Pin(DownedDuration);
    internal bool HammerAvailable => Alive && control.HammerAvailable;
    public bool TryConsumeHammer() => Alive && control.TryConsumeHammer();

    private void Interrupt()
    {
        ResetMove();
        action = Action.Recover;
        attackInProgress = false;
        actionTime = .26f;
        warning.enabled = false;
    }

    private void AnimateBody()
    {
        float lift = 0, lean = 0;
        Color glow = Ember;
        if (Controlled)
        {
            glow = new Color(.3f, 1f, .88f);
            switch (CurrentControl)
            {
                case Control.Airborne:
                    lift = Mathf.Sin(Mathf.PI * Mathf.Clamp01(control.Remaining / control.Duration)) * (Heavy ? .85f : 1.7f);
                    lean = -26f;
                    break;
                case Control.Downed:
                    lean = -64f;
                    break;
                default:
                    lean = -12f;
                    break;
            }
        }
        else if (action == Action.Windup)
        {
            float progress = Mathf.Clamp01(1 - actionTime / AttackWindup);
            glow = Color.Lerp(Ember, Color.white, progress);
        }
        else if (action == Action.Pursue) lift = .055f * Mathf.Abs(Mathf.Sin(motionTime * (Heavy ? 5f : 9f)));

        if (art)
        {
            if(customBody) FloatBody(); else PresentSample();
            pose.localPosition = Vector3.up * (Controlled && CurrentControl == Control.Airborne ? lift : 0f);
            pose.localRotation = Quaternion.identity;
        }
        else
        {
            pose.localPosition = Vector3.up * lift;
            pose.localRotation = Quaternion.Euler(lean, 0, 0);
        }
        Paint(eye, flashTime > 0 ? Color.white : glow);
    }

    private void PresentSample()
    {
        if (CurrentControl == Control.Downed)
        {
            float progress = 1f - control.Remaining / control.Duration;
            if (progress < EnemyControlState.DownedPosePortion) art.Pose("Lie_Pose",0f);
            else art.Pose("Lie_StandUp",Mathf.InverseLerp(EnemyControlState.DownedPosePortion,1f,progress));
            return;
        }
        if (CurrentControl == Control.Airborne)
            art.Pose("Jump_Idle", .33f);
        else if (Controlled)
            art.Pose(CurrentControl == Control.HeavyStun ? "Hit_B" : "Hit_A", 1f - control.Remaining / control.Duration);
        else if (attackInProgress)
            art.EnemyAttack(Heavy, attackElapsed);
        else
            art.Locomotion(!moving ? ForgeArtActor.Gait.Idle : Heavy ? ForgeArtActor.Gait.Walk : ForgeArtActor.Gait.Run,
                moving ? stride : motionTime);
    }

    private void MakeBody()
    {
        pose = new GameObject("Stamped chassis").transform;
        pose.SetParent(transform, false);
        pose.localScale = Vector3.one * (Heavy ? 1.18f : .92f);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Part(pose, "Boot", PrimitiveType.Cube, new Vector3(sign * .29f, .19f, .04f),
                new Vector3(.42f, .37f, .67f), Basalt);
            Part(pose, "Piston", PrimitiveType.Cylinder, new Vector3(sign * .29f, .53f, 0),
                new Vector3(.24f, .22f, .24f), Brass);
        }
        Part(pose, "Breastplate", PrimitiveType.Cube, new Vector3(0, 1.07f, 0),
            new Vector3(Heavy ? 1.32f : .86f, .72f, .66f), Basalt);
        Part(pose, "Furnace grille", PrimitiveType.Cube, new Vector3(0, 1.07f, .34f),
            new Vector3(.58f, .22f, .05f), Brass);
        Part(pose, "Helm", PrimitiveType.Cylinder, new Vector3(0, 1.63f, 0),
            new Vector3(.64f, .24f, .6f), Brass);
        eye = Part(pose, "Slit", PrimitiveType.Cube, new Vector3(0, 1.66f, .28f),
            new Vector3(.48f, .095f, .075f), Ember);
        Part(pose, "Guard plate", PrimitiveType.Cube, new Vector3(-.63f, 1.02f, .1f),
            Heavy ? new Vector3(.43f, 1.05f, .68f) : new Vector3(.24f, .56f, .35f), Brass);
        weapon = new GameObject("Tool arm").transform;
        weapon.SetParent(pose, false);
        weapon.localPosition = new Vector3(.59f, 1.24f, .05f);
        Part(weapon, "Haft", PrimitiveType.Cylinder, new Vector3(0, .34f, .17f),
            new Vector3(.13f, .49f, .13f), Brass);
        Part(weapon, Heavy ? "Sledge" : "Chisel", PrimitiveType.Cube, new Vector3(0, .78f, .17f),
            Heavy ? new Vector3(.48f, .42f, .84f) : new Vector3(.22f, .74f, .25f), Basalt);

        warning = new GameObject("Strike boundary").AddComponent<LineRenderer>();
        warning.transform.SetParent(transform, false);
        warning.useWorldSpace = false;
        warning.loop = true;
        warning.generateLightingData = true;
        warning.widthMultiplier = Heavy ? .11f : .075f;
        warning.sharedMaterial = eye.sharedMaterial;
        Paint(warning, new Color(1f, .29f, .07f));
        warning.positionCount = 22;
        warning.SetPosition(0, Vector3.up * .07f);
        for (int i = 0; i < 21; i++)
        {
            float angle = Mathf.Lerp(-stats.halfAngle, stats.halfAngle, i / 20f) * Mathf.Deg2Rad;
            warning.SetPosition(i + 1, new Vector3(Mathf.Sin(angle) * stats.reach, .07f, Mathf.Cos(angle) * stats.reach));
        }
        warning.enabled = false;
    }

    private Renderer Part(Transform parent, string label, PrimitiveType type, Vector3 pos, Vector3 size, Color color)
    {
        GameObject piece = GameObject.CreatePrimitive(type);
        piece.name = label;
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = pos;
        piece.transform.localScale = size;
        Collider shape = piece.GetComponent<Collider>();
        shape.enabled = false;
        Destroy(shape);
        Renderer mesh = piece.GetComponent<Renderer>();
        mesh.sharedMaterial = Resources.Load<Material>("ForgeMetal");
        Paint(mesh, color);
        return mesh;
    }

    private void Paint(Renderer mesh, Color color)
    {
        tint.SetColor(ColorId, color);
        mesh.SetPropertyBlock(tint);
    }
}
