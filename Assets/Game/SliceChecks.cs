using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Opt-in deterministic Player checks. All shots enter through the same skill action as key 2.
// Stable fixtures pause enemy AI; ordinary desktop input recordings are separate evidence.
public sealed class SliceChecks : MonoBehaviour
{
    static int run, passed;
    static Vector3[] initialFormation;
    ForgeArena room;
    SliceRun slice;
    Fighter player;
    string capturePath;
    string scenePreviewPath;
    int captureFrame;
    bool capture;
    SliceRun.Upgrade Choice => run == 0 ? SliceRun.Upgrade.LaunchSplit : SliceRun.Upgrade.HitSplit;

    public void Run(ForgeArena arena)
    {
        room = arena;
        slice = room.GetComponent<SliceRun>();
        player = room.Player;
        player.ScriptedInput = true;
        Time.captureFramerate = 30;
        Application.logMessageReceived += HandleLog;
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-slice-frames");
        int scenePreview = Array.IndexOf(args, "-scene-preview");
        if (run == 0 && scenePreview >= 0 && scenePreview + 1 < args.Length)
            scenePreviewPath = args[scenePreview + 1];
        if (index >= 0 && index + 1 < args.Length && run < 2)
        {
            capturePath = Path.Combine(Path.GetFullPath(args[index + 1]), Choice.ToString());
            Directory.CreateDirectory(capturePath);
            StartCoroutine(Capture());
        }
        StartCoroutine(Exercise());
    }

    void OnDestroy() => Application.logMessageReceived -= HandleLog;
    void HandleLog(string message, string stack, LogType type)
    {
        if (type == LogType.Exception) Application.Quit(2);
    }

    IEnumerator Capture()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            if (!capture) continue;
            Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(capturePath, (captureFrame++).ToString("D4") + ".jpg"), image.EncodeToJPG(82));
            Destroy(image);
        }
    }

    void Check(bool ok, string label)
    {
        if (!ok)
        {
            Debug.LogError($"SLICE FAIL run={run} phase={slice.Current} {label}");
            Application.Quit(1);
            throw new InvalidOperationException(label);
        }
        passed++;
        Debug.Log($"SLICE PASS run={run} {label}");
    }

    static IEnumerator Frames(int count)
    {
        for (int i = 0; i < count; i++) yield return null;
    }

    void Face(Vector3 direction)
    {
        if (room.Orbit) room.Orbit.Orbit(Vector3.SignedAngle(room.Orbit.Heading, direction, Vector3.up) / 2.8f, 0);
        player.Steer(Vector3.zero, direction);
    }

    void HoldActors()
    {
        foreach (Enemy enemy in room.Enemies)
            if (enemy) enemy.enabled = false;
    }

    IEnumerator Exercise()
    {
        Check(slice && slice.Current == SliceRun.Phase.FirstFight && !room.Workbench &&
            room.ThirdPerson && room.Enemies.Count == 2, "B1 standalone third person first fight");
        Check(player.Health == Fighter.MaxHealth && slice.Chosen == SliceRun.Upgrade.None &&
            !player.Build.Has(Mod.Split) && player.Remaining[1] == 0 && Waves().Length == 0,
            "B4 fresh health base wave cooldown and empty projectile set");
        if (run == 2)
        {
            Debug.Log($"SLICE DONE {passed} assertions; both rewards, exit, defeat and scene restarts");
            Application.Quit(0);
            yield break;
        }

        HoldActors();
        yield return null;
        if (scenePreviewPath != null) SkillLabChecks.CaptureActors("first", path: scenePreviewPath);
        Vector3 firstSpawn = player.transform.position;
        player.transform.position = SliceRun.ExitPoint;
        Check(!slice.TryExit(), "B4 exit position before first clear rejects exit");
        player.transform.position = firstSpawn;
        Check(!slice.TryExit() && !slice.TryChoose(Choice), "B1 early exit and reward rejected");
        Check(!player.TrySkill(0) && !player.TrySkill(2) && !player.TrySkill(3), "B1 only starting active skill is wave");
        player.SelfDamage(9);
        float carryHp = player.Health;
        // Use real base-wave damage to earn the reward. No force-clear transition.
        for (int tick = 0; tick < 600 && slice.Current == SliceRun.Phase.FirstFight; tick++)
        {
            Enemy target = room.Enemies.Find(enemy => enemy && enemy.Alive);
            if (target && !player.Busy && player.Remaining[1] <= 0)
            {
                Face(target.transform.position - player.transform.position);
                player.TrySkill(1);
            }
            yield return null;
        }
        Check(slice.Current == SliceRun.Phase.Reward && Time.timeScale == 0, "B1 final first-fight kill opens paused reward");
        float carryCooldown = player.Remaining[1];
        Check(carryCooldown > 0, "B3 final shot has cooldown left at room clear");
        capture = true;
        yield return Frames(18);
        Check(Mathf.Approximately(player.Remaining[1], carryCooldown) && player.Health == carryHp &&
            !player.TryBasic() && !player.TrySkill(1) && !slice.TryExit(), "B1 reward pause freezes cooldown and combat");
        Check(slice.TryChoose(Choice), "B1 selected reward accepted");
        SliceRun.Upgrade other = run == 0 ? SliceRun.Upgrade.HitSplit : SliceRun.Upgrade.LaunchSplit;
        Check(!slice.TryChoose(other) && !slice.TryChoose(Choice) && slice.Chosen == Choice &&
            room.Player == player && player.Health == carryHp && Mathf.Approximately(player.Remaining[1], carryCooldown),
            "B1 single commit and B3 same fighter HP and cooldown carried");
        Check(!player.TryBasic() && !slice.TryExit(), "B1 confirmation frame cannot slash or exit");
        Check(slice.Current == SliceRun.Phase.SecondFight && room.Enemies.Count == 3 &&
            room.Enemies[0].Heavy && !room.Enemies[1].Heavy && !room.Enemies[2].Heavy, "B3 three second-fight enemies with matching roles");
        Check(room.GetComponent<ForgeDungeon>().SecondHallVisible, "B3 second hall scenery replaces the entry hall");
        Vector3[] positions = room.Enemies.ConvertAll(e => e.transform.position).ToArray();
        if (run == 0) initialFormation = positions;
        for (int i = 0; i < positions.Length; i++)
            Check((positions[i] - initialFormation[i]).sqrMagnitude < .00001f,
                $"B3 same spawn [{i}] {positions[i]}");
        Check((player.transform.position-new Vector3(0,0,-5)).sqrMagnitude < .001f, "B3 same second-fight attack origin");
        HoldActors();
        yield return UntilReady();
        // Real shared second-room layout. Fire down the central axis for both cards.
        var before = Health();
        Face(Vector3.forward);
        if (scenePreviewPath != null)
        {
            yield return null;
            SkillLabChecks.CaptureActors("second", path: scenePreviewPath);
        }
        yield return Probe(false, false);
        var damage = Damage(before);
        bool launch = Choice == SliceRun.Upgrade.LaunchSplit;
        Check(Close(damage[0],launch ? 0 : 23) && Close(damage[1],11.5f) && Close(damage[2],11.5f),
            $"B3 shared formation heavy/left/right lost {damage[0]}/{damage[1]}/{damage[2]}");
        yield return Frames(8);
        capture = false;

        // Hold the same actors still throughout the isolated-lane probes, including
        // after the encounter's ordinary opening hold has ended.
        before = Health();
        yield return UntilReady();
        Face(Vector3.back);
        yield return Probe(true, false);
        damage = Damage(before);
        Check(Close(damage[0] + damage[1] + damage[2], 0), "B2 empty-lane projectile shape without hits");

        // Leave only the heavy in an effective lane; place the two flankers outside projectile range.
        room.Enemies[1].transform.position = new Vector3(-9,0,-9);
        room.Enemies[2].transform.position = new Vector3(9,0,-9);
        Vector3 direction = launch ? Quaternion.Euler(0,18,0) * Vector3.forward : Vector3.forward;
        before = Health();
        yield return UntilReady();
        Face(direction);
        yield return Probe(false, true);
        damage = Damage(before);
        Check(Close(damage[0],launch ? 11.5f : 23) && Close(damage[1]+damage[2],0),
            $"B2 isolated heavy lost {damage[0]} without recursive or repeat contacts");
        for (int i=0;i<positions.Length;i++) room.Enemies[i].transform.position=positions[i];

        if (run == 0)
        {
            // Clear the remaining encounter through production melee actions.
            for (int tick=0; tick<720 && slice.Current==SliceRun.Phase.SecondFight; tick++)
            {
                Enemy target=room.Enemies.Find(enemy => enemy && enemy.Alive);
                if (target)
                {
                    Vector3 gap=target.transform.position-player.transform.position;
                    if (gap.magnitude>1.8f) player.Steer(gap.normalized,gap);
                    else { player.Steer(Vector3.zero,gap); player.TryBasic(); }
                }
                HoldActors();
                yield return null;
            }
            Check(slice.Current==SliceRun.Phase.ExitOpen && !slice.TryChoose(other), "B4 second-fight kill opens exit only");
            // Approach via ordinary movement so trigger/proximity and explicit use share the same exit.
            for (int i=0;i<240 && slice.Current==SliceRun.Phase.ExitOpen;i++)
            {
                Vector3 gap=SliceRun.ExitPoint-player.transform.position;
                player.Steer(gap.normalized,gap);
                if (gap.magnitude<1.2f) slice.TryExit();
                yield return null;
            }
            Check(slice.Current==SliceRun.Phase.Completed && !slice.TryExit() && !slice.TryChoose(other), "B4 reached exit and completed once");
        }
        else
        {
            // Deterministic death in the upgraded second room, followed by the same scene reload as R.
            player.SelfDamage(Fighter.MaxHealth*2);
            yield return Frames(3);
            Check(slice.Current==SliceRun.Phase.Defeated && !slice.TryChoose(other) && !slice.TryExit() &&
                !player.TrySkill(1), "B4 upgraded fighter death locks rewards exit and attacks");
        }

        run++;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    static ForgeWave[] Waves() => FindObjectsByType<ForgeWave>(FindObjectsSortMode.None);
    static bool Close(float value,float expected) => Mathf.Abs(value-expected)<.03f;
    float[] Health() => room.Enemies.ConvertAll(e=>e.Health).ToArray();
    float[] Damage(float[] before)
    {
        var changes=new float[before.Length];
        for (int i=0;i<changes.Length;i++) changes[i]=before[i]-room.Enemies[i].Health;
        return changes;
    }

    IEnumerator UntilReady()
    {
        for (int i=0; i<120 && (room.InputPaused || player.Busy || player.Remaining[1]>0); i++)
        {
            HoldActors();
            yield return null;
        }
        Check(!room.InputPaused && !player.Busy && player.Remaining[1]<=0, "B2 natural wave cooldown expires");
    }

    IEnumerator Probe(bool empty,bool single)
    {
        var seen=new HashSet<int>();
        int firstCount=0;
        float maxBirthDistance=0;
        Vector3 origin=player.transform.position;
        bool launch=Choice==SliceRun.Upgrade.LaunchSplit;
        Check(player.TrySkill(1), "B2 wave skill action accepted");
        float charged=player.Remaining[1];
        Check(charged>0 && !player.TrySkill(1), "B2 one charge and duplicate action rejected");
        for (int i=0;i<47;i++)
        {
            HoldActors();
            yield return null;
            ForgeWave[] live=Waves();
            if (firstCount==0 && live.Length>0) firstCount=live.Length;
            foreach (ForgeWave wave in live)
            {
                if (!seen.Add(wave.GetInstanceID())) continue;
                Vector3 birth=wave.transform.position;
                birth.y=origin.y;
                maxBirthDistance=Mathf.Max(maxBirthDistance,Vector3.Distance(origin,birth));
            }
            CheckCooldown(charged);
            charged=player.Remaining[1];
        }
        int expected=launch?2:empty?1:3;
        Check(firstCount==(launch?2:1) && seen.Count==expected && Waves().Length==0,
            $"B2 {(empty?"empty":single?"single":"formation")} emitted first={firstCount}, total={seen.Count}, expired");
        Check((launch || empty) ? maxBirthDistance<1.7f : maxBirthDistance>2.5f, $"B2 furthest projectile birth {maxBirthDistance:F2}m from caster");
    }

    void CheckCooldown(float prior)
    {
        // Compare each successive update; a spawn or child hit must never re-charge the parent.
        if (player.Remaining[1]>prior+.001f) Check(false, "B2 wave cooldown recharged by emitted blade");
    }
}
