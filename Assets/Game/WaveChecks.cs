using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Explicitly invoked by the Player regression launcher. Each fixture uses real enemies,
// the arena's Fire entry point, real frame updates, and the ordinary damage path.
public static class WaveChecks
{
    sealed class Fixture
    {
        readonly ForgeArena arena;
        readonly List<Enemy> dummies = new();
        public Fixture(ForgeArena arena) { this.arena = arena; }

        public void Reset(params Mod[] mods)
        {
            foreach (var wave in UnityEngine.Object.FindObjectsByType<ForgeWave>(FindObjectsSortMode.None))
            {
                wave.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(wave.gameObject);
            }
            foreach (var dummy in dummies)
            {
                arena.Enemies.Remove(dummy);
                if (dummy) UnityEngine.Object.Destroy(dummy.gameObject);
            }
            dummies.Clear();
            arena.Player.Build.Clear();
            foreach (var mod in mods) arena.Player.Build.Add(mod);
        }

        public Enemy Target(float x, float z)
        {
            Enemy target = new GameObject("Wave regression target").AddComponent<Enemy>();
            target.transform.position = new Vector3(x, 0, z);
            target.Init(arena.Player, true);
            target.enabled = false;
            arena.Enemies.Add(target);
            dummies.Add(target);
            return target;
        }
    }

    static bool Lost(Enemy target, float damage) =>
        target && Mathf.Abs(target.MaxHealth - target.Health - damage) < .02f;

    public static IEnumerator Run(ForgeArena arena, Action<bool, string> check)
    {
        var originals = new List<Enemy>(arena.Enemies);
        var positions = new List<Vector3>();
        var enabledStates = new List<bool>();
        var build = new SkillBuild();
        build.CopyFrom(arena.Player.Build);
        Vector3 playerStart = arena.Player.transform.position;
        bool input = arena.Player.ScriptedInput;
        arena.Player.ScriptedInput = true;
        arena.Player.transform.position = Vector3.zero;
        foreach (Enemy enemy in originals)
        {
            positions.Add(enemy.transform.position);
            enabledStates.Add(enemy.enabled);
            enemy.enabled = false;
            enemy.transform.position = new Vector3(40,0,40);
        }
        var f = new Fixture(arena);
        try
        {
            f.Reset(Mod.Pierce);
            Enemy a = f.Target(0,3), b = f.Target(0,6);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(1f);
            check(Lost(a,23) && Lost(b,23), "wave pierce two targets once each");

            f.Reset(Mod.Seek, Mod.Pierce);
            a = f.Target(2,3); b = f.Target(-1.7f,5.6f);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(1.1f);
            check(Lost(a,23) && Lost(b,0), "seek stops steering after first penetration");

            f.Reset(Mod.Seek, Mod.Pierce, Mod.Relay);
            a = f.Target(2,3); b = f.Target(-1.7f,5.6f);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(1.1f);
            check(Lost(a,23) && Lost(b,23), "relay steers to second unvisited target");

            f.Reset(Mod.Split);
            a = f.Target(0,3); b = f.Target(-2.5f,6); Enemy c = f.Target(2.5f,6);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(1f);
            check(Lost(a,23) && Lost(b,11.5f) && Lost(c,11.5f), "split siblings halve damage and exclude their parent contact");

            f.Reset(Mod.Blast);
            a = f.Target(-3,3); b = f.Target(3,3);
            var shared = new WaveBudget();
            arena.Fire(Vector3.left*3, Vector3.forward, shared);
            arena.Fire(Vector3.right*3, Vector3.forward, shared);
            yield return new WaitForSeconds(.55f);
            check((Lost(a,36.8f) && Lost(b,23)) || (Lost(a,23) && Lost(b,36.8f)),
                "fusion pulses share exactly one explosion in interval");

            f.Reset(Mod.Orbit, Mod.Blast);
            a = f.Target(0,1.8f);
            float hp = arena.Player.Health;
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(.08f);
            check(Lost(a,36.8f) && Mathf.Abs(hp-arena.Player.Health-3.45f)<.02f, "close orbit explosion harms player and enemy");

            f.Reset(Mod.Orbit, Mod.Blast, Mod.WideOrbit);
            a = f.Target(0,3.45f); hp = arena.Player.Health;
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(.08f);
            check(Lost(a,36.8f) && Mathf.Approximately(hp,arena.Player.Health), "wide orbit moves player outside blast");

            f.Reset(Mod.Orbit, Mod.Pierce);
            a = f.Target(0,1.8f);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(.70f);
            check(Lost(a,69), "three piercing orbit blades hit once each during first turn");
            yield return new WaitForSeconds(.23f);
            check(Lost(a,92), "orbit renews per-blade ledger after full turn");

            f.Reset(Mod.Orbit, Mod.Seek);
            a = f.Target(0,4.3f);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(.38f);
            check(Lost(a,23), "flying ring enters and remains alive around target");
            yield return new WaitForSeconds(.38f);
            check(Lost(a,46) && UnityEngine.Object.FindObjectsByType<ForgeWave>(FindObjectsSortMode.None).Length==0,
                "flying ring exits then expires without pierce");

            f.Reset(Mod.Orbit, Mod.Seek, Mod.Pierce);
            a = f.Target(0,4.3f); b = f.Target(2.45f,4.3f);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(.8f);
            check(Lost(a,46) && Lost(b,23), "piercing ring graze cannot claim full passage");

            f.Reset(Mod.Orbit, Mod.Seek);
            a = f.Target(0,0);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(.5f);
            check(Lost(a,23), "target initially in ring hole takes only departing edge");

            f.Reset(Mod.Orbit, Mod.Seek, Mod.Return);
            a = f.Target(0,4.3f);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(1.5f);
            check(Lost(a,92), "returning ring crosses both edges on each leg");

            f.Reset(Mod.Pierce, Mod.Return);
            a = f.Target(0,4);
            arena.Fire(Vector3.zero, Vector3.forward);
            yield return new WaitForSeconds(1.9f);
            check(Lost(a,46), "returning blade resets direct hit ledger once");

            f.Reset();
            a = f.Target(-4,0);
            arena.Fire(Vector3.zero, Vector3.forward);
            a.transform.position = new Vector3(4,0,0);
            yield return new WaitForSeconds(.12f);
            check(Lost(a,23), "swept relative motion catches enemy crossing entire blade in one frame");

            var interval = new WaveBudget();
            check(interval.TryBlast(1f) && !interval.TryBlast(1.249f) && interval.TryBlast(1.25f),
                "blast interval opens exactly at quarter second");
        }
        finally
        {
            f.Reset();
            arena.Player.Build.CopyFrom(build);
            arena.Player.transform.position = playerStart;
            arena.Player.ScriptedInput = input;
            for (int i=0; i<originals.Count; i++)
            {
                originals[i].transform.position = positions[i];
                originals[i].enabled = enabledStates[i];
            }
        }
    }
}
