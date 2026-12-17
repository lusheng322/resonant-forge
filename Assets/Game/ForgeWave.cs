using System.Collections.Generic;
using UnityEngine;

// One instance per cast (or fused spin). Children share its explosion interval.
public sealed class WaveBudget
{
    float nextBlast = float.NegativeInfinity;
    public bool TryBlast(float now)
    {
        if (now < nextBlast) return false;
        nextBlast = now + .25f;
        return true;
    }
}

public sealed class ForgeWave : MonoBehaviour
{
    enum Flight { Bolt, OrbitBlade, Ring }

    struct Modules
    {
        public bool pierce, seek, relay, split, blast, orbit, recall, wide;
        public Modules(Fighter fighter)
        {
            var b = fighter.Build;
            pierce = b.Has(Mod.Pierce);
            seek = b.Has(Mod.Seek);
            relay = seek && pierce && b.Has(Mod.Relay);
            split = b.Has(Mod.Split);
            blast = b.Has(Mod.Blast);
            orbit = b.Has(Mod.Orbit);
            recall = b.Has(Mod.Return) && (!orbit || seek);
            wide = orbit && b.Has(Mod.WideOrbit);
        }
    }

    sealed class Emission { public bool split; }
    struct Contact
    {
        public Enemy enemy;
        public float at;
        public bool exit;
    }

    const float Speed = 13f;
    const float Range = 13f;
    const float Wall = 10.65f;
    const float Revolution = .85f;
    const float OrbitLifetime = 2.55f;
    const float BlastRadius = 2.45f;
    readonly HashSet<Enemy> entered = new();
    readonly HashSet<Enemy> exited = new();
    readonly HashSet<Enemy> crossedInterior = new();
    readonly List<Contact> contacts = new();
    readonly Dictionary<Enemy, Vector3> previousPositions = new();
    float frameStart, frameEnd;
    ForgeArena arena;
    Modules modules;
    WaveBudget budget;
    Emission emission;
    Flight flight;
    Enemy locked, excluded;
    Vector3 heading;
    float damage, life, distance, initialAngle;
    int turn, targetsLeft;
    bool returning, finished;
    float OrbitRadius => modules.wide ? 3.45f : 1.8f;

    public static void LaunchPair(ForgeArena room,Vector3 origin,Vector3 facing)
    {
        var budget=new WaveBudget();
        var emission=new Emission();
        for(int side=-1;side<=1;side+=2)
        {
            Vector3 direction=Quaternion.Euler(0,side*18f,0)*facing;
            var bolt=WavePresentation.Blade(origin);
            bolt.Configure(room,direction,budget,emission,default,Flight.Bolt,11.5f,null);
        }
    }

    public void Init(ForgeArena owner, Vector3 direction) => Init(owner, direction, new WaveBudget());

    public void Init(ForgeArena owner, Vector3 direction, WaveBudget sharedBudget)
    {
        Modules loadout = new Modules(owner.Player);
        Flight type = !loadout.orbit ? Flight.Bolt : loadout.seek ? Flight.Ring : Flight.OrbitBlade;
        Configure(owner, direction, sharedBudget ?? new WaveBudget(), new Emission(), loadout, type, 23f, null);
        if (flight == Flight.Ring)
        {
            GetComponent<Renderer>().enabled = false;
            transform.localScale = Vector3.one;
            GameObject rim = new GameObject("游刃环");
            rim.transform.SetParent(transform, false);
            WavePresentation.Ring(rim, OrbitRadius, .105f, new Color(.18f, .96f, 1));
        }
        if (flight != Flight.OrbitBlade) return;
        initialAngle = Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg;
        PlaceOrbiter();
        for (int i = 1; i < 3; i++)
        {
            ForgeWave sibling = WavePresentation.Blade(transform.position);
            sibling.Configure(owner, direction, budget, emission, loadout, type, damage, null);
            sibling.initialAngle = initialAngle + 120f * i;
            sibling.PlaceOrbiter();
        }
    }

    void Configure(ForgeArena owner, Vector3 direction, WaveBudget shared, Emission cast,
        Modules loadout, Flight type, float power, Enemy skip)
    {
        arena = owner;
        arena.TrackEffect(transform);
        heading = Flat(direction).normalized;
        if (heading.sqrMagnitude < .5f) heading = Vector3.forward;
        budget = shared;
        emission = cast;
        modules = loadout;
        flight = type;
        damage = power;
        excluded = skip;
        targetsLeft = loadout.seek ? (loadout.relay ? 3 : 1) : 0;
        transform.rotation = Quaternion.LookRotation(heading);
        RememberPositions();
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    void Update()
    {
        if (finished) return;
        if (arena == null || !arena.Playing) { Finish(); return; }
        // Bound curved-path chord error; each straight piece still uses continuous contacts.
        float remaining = Time.deltaTime;
        while (remaining > .00001f && !finished)
        {
            float dt = Mathf.Min(remaining, .025f);
            frameStart = 1f - remaining / Time.deltaTime;
            remaining -= dt;
            frameEnd = 1f - remaining / Time.deltaTime;
            if (flight == Flight.OrbitBlade) Orbit(dt);
            else Fly(dt);
        }
        if (!finished) RememberPositions();
    }

    void RememberPositions()
    {
        foreach (Enemy enemy in arena.Enemies)
            if (Eligible(enemy)) previousPositions[enemy] = Flat(enemy.transform.position);
    }

    Vector3 PlayerPosition => Flat(arena.Player.transform.position) + Vector3.up * .95f;
    Vector3 OrbitDirection(float age) => Quaternion.Euler(0, initialAngle + age * 360f / Revolution, 0) * Vector3.forward;

    void PlaceOrbiter()
    {
        Vector3 radial = OrbitDirection(life);
        transform.position = PlayerPosition + radial * OrbitRadius;
        heading = Vector3.Cross(Vector3.up, radial);
        transform.rotation = Quaternion.LookRotation(heading);
    }

    void Orbit(float dt)
    {
        // Split exactly at the revolution boundary so a new per-turn hit allowance
        // belongs to the next arc, independent of framerate.
        float end = Mathf.Min(life + dt, OrbitLifetime);
        float boundary = (turn + 1) * Revolution;
        float to = Mathf.Min(end, boundary);
        Vector3 start = transform.position;
        life = to;
        PlaceOrbiter();
        Resolve(start, transform.position);
        if (finished) return;
        if (life >= OrbitLifetime - .00001f) { Finish(); return; }
        if (to >= boundary - .00001f)
        {
            turn++;
            entered.Clear();
            if (end > to + .00001f) Orbit(end - to);
        }
    }

    void Aim(float dt)
    {
        if (!modules.seek || targetsLeft <= 0 || returning) return;
        if (!locked || !locked.Alive) locked = Nearest();
        if (!locked) return;
        Vector3 gap = Flat(locked.transform.position - transform.position);
        // A flying ring must continue across its target after leading-edge contact.
        if (flight == Flight.Ring)
        {
            float ahead = Vector3.Dot(gap, heading);
            float body = locked.Heavy ? .76f : .47f;
            float hole = OrbitRadius - body - .05f;
            bool linedUp = ahead >= 0 && gap.sqrMagnitude - ahead * ahead <= hole * hole;
            if (crossedInterior.Contains(locked) || (linedUp && gap.magnitude <= OrbitRadius + body + .3f)) return;
        }
        if (gap.sqrMagnitude > .0001f)
            heading = Vector3.RotateTowards(heading, gap.normalized, 10f * dt, 0);
    }

    Enemy Nearest()
    {
        Enemy best = null;
        float nearest = 14f * 14f;
        foreach (Enemy enemy in arena.Enemies)
        {
            if (!Eligible(enemy) || entered.Contains(enemy)) continue;
            float sq = Flat(enemy.transform.position - transform.position).sqrMagnitude;
            if (sq >= nearest) continue;
            nearest = sq;
            best = enemy;
        }
        return best;
    }

    bool Eligible(Enemy enemy) => enemy && enemy.Alive && enemy != excluded;

    void Fly(float dt)
    {
        life += dt;
        if (life >= 3.5f) { Finish(); return; }
        Vector3 start = transform.position;
        float travel = Mathf.Min(Speed * dt, Range - distance);
        bool reachesPlayer = false;
        if (returning)
        {
            Vector3 toPlayer = Flat(PlayerPosition - start);
            if (toPlayer.sqrMagnitude < .0025f) { Finish(); return; }
            heading = toPlayer.normalized;
            reachesPlayer = travel >= toPlayer.magnitude;
            travel = Mathf.Min(travel, toPlayer.magnitude);
        }
        else Aim(dt);

        // A flying ring turns at the wall when its outer rim touches the enclosure.
        float bound = Wall - (flight == Flight.Ring ? OrbitRadius : 0f);
        float untilWall = Mathf.Min(WallDistance(start.x, heading.x, bound),
                                    WallDistance(start.z, heading.z, bound));
        // At an edge a returning blade must be able to move back towards the player.
        bool wall = !returning && untilWall <= travel;
        if (wall) travel = Mathf.Max(0f, untilWall);
        Vector3 end = start + heading * travel;
        bool previousLeg = returning;
        transform.rotation = Quaternion.LookRotation(heading);
        transform.position = end;
        distance += travel;
        Resolve(start, end);
        if (finished || previousLeg != returning) return;
        if (wall || reachesPlayer || distance >= Range - .001f) EndLeg(end);
    }

    static float WallDistance(float p, float v, float bound)
    {
        if (Mathf.Abs(v) < .00001f) return float.PositiveInfinity;
        return ((v > 0 ? bound : -bound) - p) / v;
    }

    void EndLeg(Vector3 at)
    {
        if (!modules.recall || returning) { Finish(); return; }
        returning = true;
        distance = 0;
        transform.position = at;
        entered.Clear();
        exited.Clear();
        crossedInterior.Clear();
        locked = null;
    }

    void Finish()
    {
        finished = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    // Returns the unbounded line interval inside the circle. Clipping it to
    // [0,1] distinguishes spawning inside from actually leaving in this frame.
    static bool Interval(Vector3 offset, Vector3 step, float radius, out float a, out float b)
    {
        a = b = 0;
        float len = step.sqrMagnitude;
        if (len < .000000001f) return false;
        float dot = Vector3.Dot(offset, step);
        float det = dot * dot - len * (offset.sqrMagnitude - radius * radius);
        if (det < 0) return false;
        float half = Mathf.Sqrt(det);
        a = (-dot - half) / len;
        b = (-dot + half) / len;
        return b >= 0 && a <= 1;
    }

    void Collect(Enemy enemy, Vector3 start, Vector3 step)
    {
        float body = enemy.Heavy ? .76f : .47f;
        Vector3 current = Flat(enemy.transform.position);
        if (!previousPositions.TryGetValue(enemy, out Vector3 previous)) previous = current;
        Vector3 motion = current - previous;
        Vector3 offset = Flat(start) - (previous + motion * frameStart);
        step -= motion * (frameEnd - frameStart);
        bool ring = flight == Flight.Ring;
        float outer = ring ? OrbitRadius + body + .05f : body + .41f;
        bool inside = offset.sqrMagnitude <= outer * outer;
        bool intersect = Interval(offset, step, outer, out float a, out float b);
        if (!inside && !intersect) return;
        float inner = Mathf.Max(.02f, OrbitRadius - body - .05f);
        bool startInHole = ring && offset.sqrMagnitude <= inner * inner;
        if (!entered.Contains(enemy) && !startInHole)
            contacts.Add(new Contact { enemy = enemy, at = Mathf.Clamp01(a) });
        if (!ring || exited.Contains(enemy)) return;
        if (startInHole || Interval(offset, step, inner, out _, out _))
            crossedInterior.Add(enemy);
        if (intersect && b >= 0 && b <= 1 && crossedInterior.Contains(enemy))
            contacts.Add(new Contact { enemy = enemy, at = b, exit = true });
        // An initial target inside the hole should only be struck by the departing rim.
        if (startInHole) entered.Add(enemy);
    }

    static int Order(Contact x, Contact y)
    {
        int cmp = x.at.CompareTo(y.at);
        if (cmp != 0) return cmp;
        cmp = x.exit.CompareTo(y.exit);
        return cmp != 0 ? cmp : x.enemy.GetInstanceID().CompareTo(y.enemy.GetInstanceID());
    }

    void Resolve(Vector3 start, Vector3 end)
    {
        Vector3 step = Flat(end - start);
        contacts.Clear();
        foreach (Enemy enemy in arena.Enemies)
            if (Eligible(enemy)) Collect(enemy, start, step);

        contacts.Sort(Order);
        foreach (Contact contact in contacts)
        {
            Enemy enemy = contact.enemy;
            if (!Eligible(enemy)) continue;
            Vector3 center = Vector3.Lerp(start, end, contact.at);
            bool ring = flight == Flight.Ring;
            if (contact.exit) { if (!exited.Add(enemy)) continue; }
            else if (!entered.Add(enemy)) continue;
            Vector3 impact = center;
            if (ring)
            {
                Vector3 radial = Flat(enemy.transform.position - center).normalized;
                impact += radial * OrbitRadius;
            }
            enemy.WaveDamage(damage);
            arena.Player.WaveContact(enemy,impact);
            arena.Sound("hit");
            Blast(impact);
            if (ring && !contact.exit) continue;

            if (modules.seek && !returning)
            {
                targetsLeft--;
                locked = null;
            }
            Vector3 tangent = ring ? Vector3.Cross(Vector3.up, Flat(impact - center)).normalized : heading;
            Split(enemy, impact, ring, tangent);
            if (!modules.pierce) { EndLeg(center); return; }
        }
    }

    void Blast(Vector3 point)
    {
        if (!modules.blast || !budget.TryBlast(Time.time)) return;
        WavePresentation.Burst(arena, point, BlastRadius);
        foreach (Enemy other in arena.Enemies)
        {
            if (!other || !other.Alive) continue;
            float reach = BlastRadius + (other.Heavy ? .76f : .47f);
            if (Flat(other.transform.position - point).sqrMagnitude <= reach * reach)
                other.WaveDamage(damage * .6f);
        }
        if (modules.orbit && Flat(arena.Player.transform.position - point).sqrMagnitude <= BlastRadius * BlastRadius)
            arena.Player.SelfDamage(damage * .6f * .25f);
    }

    void Split(Enemy enemy, Vector3 point, bool ring, Vector3 tangent)
    {
        if (!modules.split || emission.split) return;
        emission.split = true;
        Modules child = modules;
        child.orbit = child.recall = child.split = child.wide = false;
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 direction = ring ? tangent * sign : Quaternion.Euler(0, sign * 32f, 0) * heading;
            ForgeWave piece = WavePresentation.Blade(point);
            piece.Configure(arena, direction, budget, emission, child, Flight.Bolt, damage * .5f, enemy);
        }
    }
}
