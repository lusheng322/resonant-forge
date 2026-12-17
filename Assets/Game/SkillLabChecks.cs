using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SkillLabChecks : MonoBehaviour
{
    bool failed;

    public void Run(ForgeArena room) => StartCoroutine(Exercise(room));

    void Check(bool ok,string name)
    {
        if(ok) Debug.Log("SKILL LAB PASS "+name);
        else
        {
            failed=true;
            Debug.LogError("SKILL LAB FAIL "+name);
        }
    }

    IEnumerator Exercise(ForgeArena room)
    {
        Fighter p=room.Player;
        p.ScriptedInput=true;
        Time.captureFramerate=60;
        yield return null;
        var recipe=Array.Find(room.Workbench.GetComponentsInChildren<Button>(),b=>b.name=="Option 1");
        recipe.onClick.Invoke();
        room.Workbench.Confirm();
        yield return null;
        Check(p.Build.GetForm(0)==Form.Execute && p.Build.Has(Mod.SpinLaunch) && !p.Build.Has(Mod.LeapArea),
            "default execution recipe is single target");
        yield return CheckActorClips(room);
        yield return CheckEnemySockets(room);

        room.Lab.Open();
        Check(room.Lab.IsOpen && room.InputPaused && Time.timeScale==0 && !p.TrySkill(2),"console pauses combat");
        room.Workbench.Open();
        Check(!room.Workbench.IsOpen,"console and workbench are mutually exclusive");
        var controls=room.Lab.GetComponentsInChildren<Button>();
        Button Button(string zh,string en) => Array.Find(controls,b=>b.name==zh || b.name==en);
        var highHeavy=Button("Enemy 4 高血量","Enemy 4 High HP");
        var allMove=Button("All 主动移动","All Move");
        var heavyAttack=Button("Enemy 4 主动攻击","Enemy 4 Attack");
        var reset=Button("Reset","Reset");
        var resume=Button("Resume","Resume");

        var scout=room.Enemies[0];
        var heavy=room.Enemies[3];
        Check(scout.MaxHealth==100000 && heavy.MaxHealth==100000,"high health enabled by default");
        highHeavy.onClick.Invoke();
        heavy.Hit(62);
        Check(heavy.Health==38 && heavy.BaseMaxHealth>scout.BaseMaxHealth && scout.Health>heavy.Health,
            "wounded warden keeps higher base max even with scout training HP");
        resume.onClick.Invoke();
        yield return null;

        p.Steer(Vector3.zero,Vector3.forward);
        Check(p.TrySkill(2),"spin starts with multiple nearby enemies");
        yield return ExecutionChecks.WaitReady(p);
        float scoutHp=scout.Health;
        var lens=Camera.main;
        Quaternion oldRotation=lens.transform.rotation;
        lens.transform.rotation=oldRotation*Quaternion.Euler(0,180,0);
        Check(p.ExecutionPending && !p.ExecutionReady && !p.TrySkill(0),"off-screen targets reject the cast without discarding launch");
        lens.transform.rotation=oldRotation;
        Check(p.ExecutionReady && p.TrySkill(0),"returning to the viewport allows a fresh press");
        yield return new WaitForSeconds(.58f);
        Check(heavy && !heavy.Alive && !heavy.GetComponent<CapsuleCollider>().enabled &&
            heavy.CurrentControl==Enemy.Control.Downed && scout.Health==scoutHp,
            "lethal execution leaves the downed model and deals zero splash by default");

        p.SelfDamage(25);
        room.Lab.Open();
        int scene=SceneManager.GetActiveScene().handle;
        reset.onClick.Invoke();
        heavy=room.Enemies[3];
        scout=room.Enemies[0];
        Check(room.Lab.IsOpen && SceneManager.GetActiveScene().handle==scene && p.Health==Fighter.MaxHealth &&
            p.Remaining[0]==0 && p.Build.GetForm(0)==Form.Execute && heavy.Health==100 && scout.Health==100000,
            "reset keeps console, scene, build and per-enemy settings");
        highHeavy.onClick.Invoke();
        resume.onClick.Invoke();
        yield return null;

        p.Build.Add(Mod.LeapArea);
        var outside=room.Enemies[2];
        float outsideHp=outside.Health;
        p.TrySkill(2);
        yield return ExecutionChecks.WaitReady(p);
        float wardenHp=heavy.Health;
        scoutHp=scout.Health;
        Check(p.TrySkill(0),"wide execution starts");
        yield return new WaitForSeconds(.58f);
        Check(heavy.Health==wardenHp-57 && scout.Health==scoutHp-19 && outside.Health==outsideHp,
            "wide impact deals 57 direct, 19 nearby, zero outside");

        room.ResetSkillLab();
        scout=room.Enemies[0];
        var nearerScout=room.Enemies[1];
        heavy=room.Enemies[3];
        scout.transform.position=Vector3.forward*3f;
        nearerScout.transform.position=new Vector3(.8f,0,1.8f);
        heavy.transform.position=new Vector3(3f,0,1.4f);
        p.TrySkill(2);
        yield return ExecutionChecks.WaitReady(p);
        Vector3 oldCamera=lens.transform.position;
        Vector3 edge=lens.WorldToViewportPoint(heavy.ViewCenter);
        lens.transform.position-=lens.ViewportToWorldPoint(new Vector3(.94f,edge.y,edge.z))-heavy.ViewCenter;
        Check(room.CanSee(scout) && room.CanSee(heavy) && p.TrySkill(0) && heavy.ExecutionHeld && !scout.ExecutionHeld,
            "viewport edge qualifies and higher max beats a more central scout");
        lens.transform.position=oldCamera;

        room.ResetSkillLab();
        scout=room.Enemies[0];
        nearerScout=room.Enemies[1];
        heavy=room.Enemies[3];
        scout.transform.position=Vector3.forward*1.35f;
        nearerScout.transform.position=new Vector3(-1.8f,0,.65f);
        heavy.transform.position=Vector3.forward*2.2f;
        p.TrySkill(2);
        yield return ExecutionChecks.WaitReady(p);
        heavy.transform.position=Vector3.right*7.6f;
        float oldSize=lens.orthographicSize;
        if(!room.ThirdPerson) lens.orthographicSize=2.5f;
        Check(!room.CanSee(heavy) && room.CanSee(scout) && room.CanSee(nearerScout) &&
            p.TrySkill(0) && scout.ExecutionHeld && !nearerScout.ExecutionHeld,
            "off-screen warden is excluded and center breaks a visible same-max tie");
        lens.orthographicSize=oldSize;

        room.ResetSkillLab();
        heavy=room.Enemies[3];
        heavy.transform.position=Vector3.forward*3f;
        foreach(var enemy in room.Enemies)
            if(enemy!=heavy) enemy.transform.position=Vector3.back*6f;
        p.TrySkill(2);
        yield return ExecutionChecks.WaitReady(p);
        var cover=new GameObject("Test cover");
        cover.layer=ForgeOrbit.WallLayer;
        cover.transform.position=heavy.ViewCenter-lens.transform.forward*1.4f;
        cover.transform.rotation=lens.transform.rotation;
        cover.AddComponent<BoxCollider>().size=new Vector3(3.5f,3.5f,.2f);
        Physics.SyncTransforms();
        Check(p.ExecutionPending && !p.ExecutionReady && !p.TrySkill(0),"solid cover blocks every visible target sample");
        cover.SetActive(false);
        Destroy(cover);
        Check(p.ExecutionReady,"removing cover restores the same launch opportunity");

        room.ResetSkillLab();
        heavy=room.Enemies[3];
        p.TrySkill(1);
        yield return new WaitForSeconds(.18f);
        var wave=FindFirstObjectByType<ForgeWave>();
        Check(wave,"projectile exists before reset");
        room.ResetSkillLab();
        Check(!heavy.gameObject.activeSelf && (!wave || !wave.gameObject.activeInHierarchy) && !p.Busy && p.Remaining[1]==0 &&
            !p.ExecutionPending && p.Build.Has(Mod.LeapArea),"reset removes active effects and restores controls without losing build");

        room.Lab.Open();
        allMove.onClick.Invoke();
        resume.onClick.Invoke();
        yield return null;
        heavy=room.Enemies[3];
        Vector3 before=heavy.transform.position;
        yield return new WaitForSeconds(1.5f);
        Check(heavy.transform.position!=before && !heavy.Telegraphing && p.Health==Fighter.MaxHealth,
            "moving enemies can keep attacks disabled");

        room.Lab.Open();
        allMove.onClick.Invoke();
        heavyAttack.onClick.Invoke();
        resume.onClick.Invoke();
        yield return null;
        heavy.transform.position=Vector3.forward*2f;
        before=heavy.transform.position;
        yield return new WaitForSeconds(1.7f);
        Check(heavy.transform.position==before && p.Health<Fighter.MaxHealth,"one enemy can attack without moving");

        heavy.Hit(99999);
        bool survived=heavy.Alive && heavy.Health==1;
        heavy.Hit(1);
        Check(survived && !heavy.Alive,"high-health enemy takes damage and can still be defeated");
        room.ResetSkillLab();
        Check(room.Playing && room.Enemies[3].Health==100000 && p.Health==Fighter.MaxHealth,
            "reset restores defeated enemies and player health");
        yield return CheckRecoveryAndFacing(room);
        yield return CheckParryPresentation(room);
        yield return CheckHealthBars(room);
        yield return CheckDeathPresentation(room);
        yield return CheckHammer(room);
        Debug.Log("SKILL LAB FINISH success="+!failed);
        Application.Quit(failed?1:0);
    }

    IEnumerator CheckParryPresentation(ForgeArena room)
    {
        var player = room.Player;
        var art = player.GetComponentInChildren<ForgeArtActor>();
        string[] args = Environment.GetCommandLineArgs();
        int preview = Array.IndexOf(args, "-parry-preview");
        string path = preview >= 0 && preview + 1 < args.Length ? args[preview + 1] : null;
        void Capture(string label)
        {
            if (path != null) CaptureActors(label, path: path);
        }

        room.ResetSkillLab();
        foreach (var enemy in room.Enemies) enemy.ConfigureTraining(false, false, true);
        player.Build.SetForm(3, Form.Base);
        Check(player.TrySkill(3), "empty parry can raise its guard");
        yield return new WaitForSeconds(.095f);
        Vector3 raised = art.ParryBladeCenter;
        Capture("empty");
        if (path != null) CaptureActors("empty-side", art.transform.parent, path);
        yield return new WaitForSeconds(.08f);
        Check(room.Parries == 0 && art.ActiveClip == "Block" &&
            Vector3.Distance(raised, art.ParryBladeCenter) < .015f && !GameObject.Find("弹反火星"),
            "empty parry holds its raised pose without deflection or sparks");

        foreach (bool heavy in new[] { false, true })
        {
            room.ResetSkillLab();
            foreach (var enemy in room.Enemies)
            {
                enemy.ConfigureTraining(false, false, true);
                enemy.transform.position = new Vector3(8f, 0f, 8f);
            }
            var attacker = room.Enemies[heavy ? 3 : 0];
            attacker.transform.position = Vector3.forward * (heavy ? 1.95f : 1.55f);
            attacker.ConfigureTraining(false, true, true);
            player.Build.SetForm(3, heavy ? Form.Echo : Form.Base);
            if (heavy) player.Build.SetForm(0, Form.Execute);
            player.Steer(Vector3.zero, Vector3.forward);
            float deadline = Time.time + 3f;
            while ((!attacker.Telegraphing || attacker.TimeUntilStrike > .13f) && Time.time < deadline) yield return null;
            if (!attacker.Telegraphing || !player.TrySkill(3))
            {
                Check(false, "parry preview reaches the enemy strike window");
                continue;
            }
            while (room.Parries == 0 && Time.time < deadline) yield return null;
            Check(room.Parries == 1 && player.Health == Fighter.MaxHealth && GameObject.Find("弹反火星"),
                heavy ? "real heavy strike triggers successful parry sparks" : "real scout strike triggers successful parry sparks");
            Capture(heavy ? "heavy-contact" : "light-contact");
            if (heavy)
            {
                Check(player.ExecutionReady && player.TrySkill(0),
                    "successful heavy parry still allows immediate execution cancel");
            }
            else
            {
                yield return new WaitForSeconds(.065f);
                Check(art.ActiveClip == "Block" && Vector3.Distance(raised, art.ParryBladeCenter) > .14f,
                    "successful scout parry moves the blade out of the empty-parry pose");
                Capture("light-deflect");
                if (path != null) CaptureActors("light-deflect-side", art.transform.parent, path);
            }
        }
        room.ResetSkillLab();
    }

    IEnumerator CheckRecoveryAndFacing(ForgeArena room)
    {
        var p=room.Player;
        var front=room.Enemies[0];
        var side=room.Enemies[1];
        foreach(var enemy in room.Enemies)
        {
            enemy.ConfigureTraining(false,false,true);
            enemy.transform.position=Vector3.back*6f;
        }
        front.transform.position=Vector3.forward*1.9f;
        side.transform.position=Vector3.right*1.9f;
        p.Steer(Vector3.zero,Vector3.forward);
        if(room.Orbit) room.Orbit.Orbit(90f/2.8f,0);
        yield return null;
        Check(GameObject.Find("水平出招方向")==null,"floor heading guide is absent");
        Check(p.TryBasic() && !p.TryDash(Vector3.forward),"dash cannot cut basic windup");
        yield return new WaitForSeconds(.14f);
        Check(front.Health==front.MaxHealth-16 && side.Health==side.MaxHealth,
            "basic hits character-facing target while the camera looks aside");
        Check(p.Busy && !p.TrySkill(1) && p.TryDash(Vector3.back),
            "dash can cut basic recovery before ordinary skill cancels open");
        yield return new WaitForSeconds(.2f);
        Check(Vector3.Distance(p.transform.position,Vector3.back*2.45f)<.01f &&
            Vector3.Dot(p.transform.Find("剑士").forward,Vector3.back)>.99f && !p.TryDash(Vector3.forward),
            "dash completes in the chosen direction and respects its cooldown");

        p.transform.position=Vector3.zero;
        p.Steer(Vector3.zero,Vector3.forward);
        float frontHp=front.Health;
        Check(p.TrySkill(1),"wave starts while camera looks aside");
        yield return new WaitForSeconds(.44f);
        Check(front.Health==frontHp-23 && side.Health==side.MaxHealth,"wave travels along character facing");

        room.ResetSkillLab();
        room.Enemies[3].ConfigureTraining(false,false,true);
        p.Build.SetForm(2,Form.Channel);
        Check(p.TrySkill(2) && p.TrySkill(2),"channel begins and requests a final rotation");
        yield return new WaitForSeconds(.20f);
        Check(!p.TryDash(Vector3.forward) && !p.TrySkill(0),"active channel rejects both recovery cancels");
        yield return ExecutionChecks.WaitReady(p);
        Check(p.Busy && p.Sustaining(2) && p.TrySkill(0) && p.Remaining[2]>0,
            "execution cuts final channel recovery and pays the channel cooldown");

        room.ResetSkillLab();
        room.Enemies[3].ConfigureTraining(false,false,true);
        p.Build.SetForm(3,Form.Base);
        Check(p.TrySkill(3),"parry starts");
        yield return new WaitForSeconds(.16f);
        Check(!p.TryDash(Vector3.forward),"dash protects the active parry window");
        yield return new WaitForSeconds(.12f);
        Check(p.Busy && p.TryDash(Vector3.forward) && p.Remaining[3]>0,"dash cuts post-parry recovery and preserves cooldown");
    }

    IEnumerator CheckHealthBars(ForgeArena room)
    {
        room.ResetSkillLab();
        var enemy=room.Enemies[3];
        enemy.ConfigureTraining(false,false,true);
        yield return null;
        var lab=room.Lab;
        var bar=Array.Find(lab.GetComponentsInChildren<RectTransform>(true),rect=>rect.name=="Enemy health 4");
        var fill=bar.Find("Health fill").GetComponent<UnityEngine.UI.Image>();
        var number=bar.Find("Hit damage").GetComponent<UnityEngine.UI.Text>();
        float full=bar.sizeDelta.x-4f;
        Canvas.ForceUpdateCanvases();
        Check(bar.gameObject.activeInHierarchy && !number.gameObject.activeSelf &&
            Mathf.Approximately(fill.rectTransform.rect.width,full),"health bar starts full without an idle number");
        float groundY=bar.anchorMin.y;

        enemy.Hit(57,0,true);
        yield return new WaitForSeconds(.14f);
        Canvas.ForceUpdateCanvases();
        Check(bar.anchorMin.y>groundY && number.gameObject.activeInHierarchy && number.text=="-57" &&
            Mathf.Abs(fill.rectTransform.rect.width/full-enemy.Health/enemy.MaxHealth)<.0001f,
            "airborne health bar follows pose and high-health hit displays real damage");
        yield return new WaitForSeconds(.5f);
        Canvas.ForceUpdateCanvases();
        Check(!number.gameObject.activeSelf,"damage number expires");
        yield return new WaitForSeconds(.5f);

        enemy.ConfigureTraining(false,false,false);
        Canvas.ForceUpdateCanvases();
        Color normalColor=fill.color;
        enemy.Hit(25);
        Canvas.ForceUpdateCanvases();
        Check(Mathf.Abs(fill.rectTransform.rect.width/full-.75f)<.001f &&
            fill.color!=normalColor && !number.gameObject.activeSelf,"normal health takes proportional loss with a hit flash");

        float standingY=bar.anchorMin.y;
        enemy.LandPress();
        yield return null;
        Canvas.ForceUpdateCanvases();
        Check(bar.anchorMin.y<standingY,"bar lowers with a downed target");

        var lens=Camera.main;
        var cover=new GameObject("Health bar cover");
        cover.layer=ForgeOrbit.WallLayer;
        cover.transform.position=enemy.ViewCenter-lens.transform.forward*1.4f;
        cover.transform.rotation=lens.transform.rotation;
        cover.AddComponent<BoxCollider>().size=new Vector3(3.5f,3.5f,.2f);
        Physics.SyncTransforms();
        Canvas.ForceUpdateCanvases();
        Check(!bar.gameObject.activeInHierarchy,"wall occlusion hides the bar");
        cover.SetActive(false);
        Destroy(cover);
        Quaternion old=lens.transform.rotation;
        lens.transform.rotation=old*Quaternion.Euler(0,180,0);
        Canvas.ForceUpdateCanvases();
        Check(!bar.gameObject.activeInHierarchy,"off-screen target hides the bar");
        lens.transform.rotation=old;

        enemy.Hit(100);
        Canvas.ForceUpdateCanvases();
        Check(!bar.gameObject.activeInHierarchy,"death hides the bar");
        room.ResetSkillLab();
        Canvas.ForceUpdateCanvases();
        Check(bar.gameObject.activeInHierarchy && !number.gameObject.activeSelf &&
            Mathf.Approximately(fill.rectTransform.rect.width,full),"reset restores full bar and clears hit feedback");
    }

    IEnumerator CheckActorClips(ForgeArena room)
    {
        var player = room.Player;
        var scout = room.Enemies[0];
        var heavy = room.Enemies[3];
        var playerArt = player.GetComponentInChildren<ForgeArtActor>();
        var scoutArt = scout.GetComponentInChildren<ForgeArtActor>();
        var heavyArt = heavy.GetComponentInChildren<ForgeArtActor>();
        Check(playerArt && scoutArt && heavyArt, "all three character roles have skeleton animation");
        if (!playerArt || !scoutArt || !heavyArt) yield break;
        yield return null;
        Check(playerArt.ActiveClip == "Idle" && scoutArt.ActiveClip == "Idle" && heavyArt.ActiveClip == "Idle",
            "stationary player and enemies use idle animations");
        CaptureActors();

        player.Steer(Vector3.back * .35f, Vector3.back);
        scout.ConfigureTraining(true, false, true);
        heavy.ConfigureTraining(true, false, true);
        yield return new WaitForEndOfFrame();
        Check(playerArt.ActiveClip == "Walking_A", "slow player movement selects walk");
        yield return null;
        player.Steer(Vector3.back, Vector3.back);
        yield return new WaitForEndOfFrame();
        Check(playerArt.ActiveClip == "Running_A" && scoutArt.ActiveClip == "Running_A" && heavyArt.ActiveClip == "Walking_A",
            "player and light enemy run while the heavy enemy walks");

        yield return null;
        string[] attacks = { "1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Slice_Horizontal", "1H_Melee_Attack_Chop" };
        foreach (string attack in attacks)
        {
            bool accepted = player.TryBasic();
            yield return new WaitForEndOfFrame();
            Check(accepted && playerArt.ActiveClip == attack, "basic attack selects " + attack);
            yield return new WaitUntil(() => !player.Busy);
        }
        room.ResetSkillLab();
        yield return null;
    }

    IEnumerator CheckEnemySockets(ForgeArena room)
    {
        Enemy[] enemies = { room.Enemies[0], room.Enemies[3] };
        var actors = new ForgeArtActor[enemies.Length];
        var localPositions = new Vector3[enemies.Length];
        var localRotations = new Quaternion[enemies.Length];
        var socketStable = new[] { true, true };
        var clipSeen = new bool[enemies.Length];
        var strikeSeen = new bool[enemies.Length];
        var sourceTiming = new[] { true, true };
        var lastTime = new[] { -1f, -1f };
        for (int i = 0; i < enemies.Length; i++)
        {
            var enemy = enemies[i];
            actors[i] = enemy.GetComponentInChildren<ForgeArtActor>();
            var socket = actors[i] ? actors[i].WeaponSocket : null;
            Check(socket && socket.parent.name == "handslot.r" && actors[i].EnemyWeapon && actors[i].EnemyWeapon.IsChildOf(socket),
                $"enemy {i} uses a socket attached to the right-hand bone");
            if (!socket) yield break;
            localPositions[i] = socket.localPosition;
            localRotations[i] = socket.localRotation;
            enemy.transform.position = i == 0 ? new Vector3(-.65f, 0f, 1.15f) : new Vector3(1.35f, 0f, 1.65f);
            enemy.transform.rotation = Quaternion.LookRotation(-enemy.transform.position);
            enemy.ConfigureTraining(false, true, true);
        }

        for (int frame = 0; frame < 150; frame++)
        {
            yield return new WaitForEndOfFrame();
            for (int i = 0; i < enemies.Length; i++)
            {
                var enemy = enemies[i];
                var actor = actors[i];
                var socket = actor.WeaponSocket;
                socketStable[i] &= Vector3.Distance(localPositions[i], socket.localPosition) < .0001f &&
                    Quaternion.Angle(localRotations[i], socket.localRotation) < .1f;
                if (actor.ActiveClip != ForgeArtActor.EnemyAttackClip(enemy.Heavy)) { lastTime[i] = -1f; continue; }
                clipSeen[i] = true;
                if (lastTime[i] >= 0f)
                    sourceTiming[i] &= Mathf.Abs(actor.ActiveClipTime - lastTime[i] - Time.deltaTime) < .002f;
                lastTime[i] = actor.ActiveClipTime;
                if (enemy.LastStrikeFrame == Time.frameCount)
                {
                    float impactTime = actor.EnemyAttackDuration(enemy.Heavy) * Enemy.StrikeClipPhase;
                    strikeSeen[i] |= actor.ActiveClipTime >= impactTime - .001f &&
                        actor.ActiveClipTime <= impactTime + Time.deltaTime + .001f;
                }
            }
            if (strikeSeen[0] && strikeSeen[1] && lastTime[0] < 0f && lastTime[1] < 0f) break;
            yield return null;
        }

        for (int i = 0; i < enemies.Length; i++)
        {
            Check(socketStable[i], $"enemy {i} keeps one local socket position and rotation across poses");
            Check(clipSeen[i] && sourceTiming[i] && strikeSeen[i], $"enemy {i} uses source clip time through the strike");
        }
        room.ResetSkillLab();
        yield return null;
    }

    internal static void CaptureActors(string label = null, Transform subject = null, string path = null)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-actor-preview");
        if (path == null)
        {
            if (index < 0 || index + 1 >= args.Length) return;
            path = args[index + 1];
        }
        var camera = Camera.main;
        Vector3 previousPosition = camera.transform.position;
        Quaternion previousRotation = camera.transform.rotation;
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            if (subject)
            {
                Vector3 focus = subject.position + Vector3.up * 1.05f;
                Vector3 offset = subject.forward * .85f + subject.right * 3.1f + Vector3.up * .65f;
                if (camera.orthographic) offset *= 2f;
                camera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
            }
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            if (label != null) path = System.IO.Path.ChangeExtension(path, null) + "-" + label + ".png";
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            Destroy(image);
        }
    }

    IEnumerator CaptureSlamFrame(string label, Transform rig)
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-actor-preview");
        if (index < 0 || index + 1 >= args.Length) yield break;
        var preview = new GameObject("Hammer preview camera").AddComponent<Camera>();
        preview.CopyFrom(Camera.main);
        preview.enabled = false;
        preview.orthographic = false;
        preview.fieldOfView = 42f;
        Vector3 focus = rig.position + rig.forward * .55f + Vector3.up * .95f;
        Vector3 offset = -rig.right * 4.7f - rig.forward * .65f + Vector3.up * 1.05f;
        preview.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
        yield return new WaitForEndOfFrame();
        string path = System.IO.Path.ChangeExtension(args[index + 1], null) + "-" + label + ".png";
        var target = RenderTexture.GetTemporary(960, 640, 24, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var screenshot = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            preview.targetTexture = target;
            preview.Render();
            RenderTexture.active = target;
            screenshot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            screenshot.Apply();
            System.IO.File.WriteAllBytes(path, screenshot.EncodeToPNG());
        }
        finally
        {
            preview.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(screenshot);
            Destroy(preview.gameObject);
        }
    }

    IEnumerator CheckDeathPresentation(ForgeArena room)
    {
        room.ResetSkillLab();
        var scout=room.Enemies[0];
        var heavy=room.Enemies[3];
        scout.ConfigureTraining(false,false,true);
        heavy.ConfigureTraining(false,false,true);
        var scoutArt=scout.GetComponentInChildren<ForgeArtActor>();
        float scoutHead=scoutArt.Head.position.y;
        scout.Hit(scout.Health);
        Check(scout.gameObject.activeInHierarchy && !scout.Alive && !scout.GetComponent<CapsuleCollider>().enabled &&
            room.SelectTarget(scout.transform.position,Vector3.back,.5f)==null,"lethal hit keeps the model but removes combat participation");
        yield return new WaitForSecondsRealtime(.18f);
        Check(scout && scoutArt.ActiveClip=="Death_A" && scoutArt.Head.position.y<scoutHead-.15f,
            "grounded light target falls with its death clip");

        heavy.Hit(1f,0,true);
        yield return new WaitForSeconds(.2f);
        var heavyPose=heavy.transform.Find("Stamped chassis");
        float height=heavyPose.localPosition.y;
        heavy.Hit(heavy.Health);
        yield return new WaitForSecondsRealtime(.34f);
        var heavyArt=heavy.GetComponentInChildren<ForgeArtActor>();
        Check(heavy && !heavy.Alive && height>.5f && heavyPose.localPosition.y<height &&
            heavyArt.ActiveClip=="Death_B","airborne heavy target drops with its death clip");
        yield return new WaitForSecondsRealtime(.75f);
        Check(!scout && !heavy && room.Playing,"enemy death visuals clean up without changing lab completion");

        var p=room.Player;
        var rig=p.transform.Find("剑士");
        var playerArt=p.GetComponentInChildren<ForgeArtActor>();
        float playerHead=playerArt.Head.position.y;
        var outcome=Array.Find(room.GetComponentsInChildren<RectTransform>(true),rect=>rect.name=="Outcome");
        var striker=room.Enemies[1];
        striker.transform.position=Vector3.forward;
        striker.transform.rotation=Quaternion.LookRotation(Vector3.back);
        striker.ConfigureTraining(false,true,true);
        yield return new WaitForSeconds(.22f);
        var warning=striker.transform.Find("Strike boundary").GetComponent<LineRenderer>();
        Check(warning.enabled,"enemy telegraph is visible before player defeat");
        Check(p.TryBasic(),"player death fixture starts an attack");
        p.SelfDamage(Fighter.MaxHealth);
        Check(!p.Busy && !p.TryBasic() && !p.TryDash(Vector3.forward) && !p.TrySkill(1) &&
            !outcome.gameObject.activeSelf,"lethal hit locks actions before showing the failure panel");
        yield return new WaitForSeconds(.42f);
        Check(playerArt.ActiveClip=="Death_A" && playerArt.Head.position.y<playerHead-.15f &&
            !outcome.gameObject.activeSelf && !warning.enabled,"player falls with the death clip before the failure panel");
        yield return new WaitForSeconds(.34f);
        Check(p.DeathPresentationComplete && outcome.gameObject.activeSelf && !room.Playing,"failure panel appears after the death pose");
        room.ResetSkillLab();
        yield return null;
        Check(room.Playing && p.Health==Fighter.MaxHealth && rig.localPosition==Vector3.zero &&
            rig.rotation==Quaternion.identity && !outcome.gameObject.activeSelf,"reset restores player pose and clears death presentation");
    }

    IEnumerator CheckHammer(ForgeArena room)
    {
        room.ResetSkillLab();
        var p=room.Player;
        p.Build.SetForm(0,Form.Execute);
        p.Build.SetForm(2,Form.Base);
        p.Build.Add(Mod.SpinLaunch);
        p.Build.Remove(Mod.LeapArea);
        foreach(var enemy in room.Enemies) enemy.ConfigureTraining(false,false,true);
        var heavy=room.Enemies[3];
        var scout=room.Enemies[0];
        Check(!p.HammerReady && !p.TryHammer() && p.HammerRemaining==0,"hammer needs a qualifying control state");
        p.TrySkill(2);
        yield return ExecutionChecks.WaitReady(p);
        Check(heavy.CurrentControl==Enemy.Control.Airborne && !p.HammerReady && !p.TryHammer(),
            "airborne only grants execution, not hammer");
        Check(p.TrySkill(0),"spin chains into execution");
        float deadline=Time.time+1f;
        while(heavy.CurrentControl!=Enemy.Control.Downed && Time.time<deadline) yield return null;
        float mainHp=heavy.Health;
        float scoutHp=scout.Health;
        float slamStarted = Time.time;
        Check(p.Busy && p.HammerReady && p.TryHammer() && !heavy.HammerAvailable && p.HammerRemaining>3.9f,
            "manual hammer cancels execution recovery and consumes one control episode");
        yield return new WaitForSeconds(.19f);
        Check(heavy.Health==mainHp,"hammer windup does not deal damage");
        var art = p.GetComponentInChildren<ForgeArtActor>();
        var hammer = art.MountSlamHammer();
        Check(art.ActiveClip == ForgeArtActor.GreatswordSlam && hammer && hammer.gameObject.activeInHierarchy &&
            hammer.parent == art.RightGrip && Mathf.Abs(art.ActiveClipTime - (Time.time - slamStarted)) < .05f,
            "long hammer plays the baked slam at source speed on the editable right-hand mount");
        yield return new WaitForSeconds(.45f);
        Check(heavy.Health == mainHp, "hammer damage waits for the original-speed overhead hold");
        yield return CaptureSlamFrame("hammer-windup", art.transform.parent);
        deadline = slamStarted + art.GreatswordSlamDuration * Fighter.SlamStrikePhase + .1f;
        while (heavy.Health == mainHp && Time.time < deadline) yield return null;
        Check(heavy.Health==mainHp-44 && scout.Health==scoutHp && !p.TryHammer() &&
            heavy.CurrentControl==Enemy.Control.Downed,
            "hammer contacts once, hurts only its target and keeps a separate cooldown");
        yield return CaptureSlamFrame("hammer-impact", art.transform.parent);
        var targetArt = heavy.GetComponentInChildren<ForgeArtActor>();
        int launchVersion = heavy.LaunchVersion;
        heavy.Hit(0, launch: true);
        heavy.Hit(0, stun: 3f);
        bool stayedDown = heavy.LaunchVersion == launchVersion;
        deadline = slamStarted + art.GreatswordSlamDuration + .15f;
        while (p.Busy && Time.time < deadline)
        {
            stayedDown &= heavy.CurrentControl == Enemy.Control.Downed && targetArt.ActiveClip == "Lie_Pose";
            yield return null;
        }
        Check(!p.Busy && stayedDown && heavy.Health == mainHp - 44,
            "the target stays flat through the full slam even when another hit attempts to launch or stun it");
        yield return new WaitForSeconds(.26f);
        Check(heavy.CurrentControl == Enemy.Control.Downed && targetArt.ActiveClip == "Lie_Pose",
            "the target remains flat briefly after the slam finishes");
        deadline = Time.time + .22f;
        while (targetArt.ActiveClip == "Lie_Pose" && Time.time < deadline) yield return null;
        Check(targetArt.ActiveClip == "Lie_StandUp", "the target plays the stand-up animation after the extra hold");
        deadline = Time.time + .45f;
        while (heavy.Controlled && Time.time < deadline) yield return null;
        Check(heavy.CurrentControl == Enemy.Control.None && !heavy.HammerDownLocked,
            "the target returns to normal standing behavior");

        room.ResetSkillLab();
        Check(!hammer || !hammer.gameObject.activeInHierarchy, "reset stows the long hammer");
        foreach(var enemy in room.Enemies) enemy.ConfigureTraining(false,false,true);
        heavy=room.Enemies[3];
        scout=room.Enemies[0];
        heavy.transform.position=Vector3.forward*3f;
        heavy.Hit(0f,2f);
        Check(heavy.CurrentControl==Enemy.Control.HeavyStun && !p.TryHammer(),"heavy stun outside close range does not start hammer");
        heavy.transform.position=Vector3.forward*2.25f;
        scout.transform.position=new Vector3(1.45f,0f,1.80f);
        scout.LandPress();
        float before=scout.Health;
        Check(p.HammerReady && p.TryHammer() && heavy.CurrentControl == Enemy.Control.Downed,
            "a nearby heavily stunned target immediately lies down when the slam starts");
        heavy.Hit(heavy.Health);
        yield return new WaitForSeconds(1f);
        Check(p.transform.position.z>.72f && p.transform.position.z<.85f &&
            scout.Health==before && p.HammerRemaining>0 && heavy && !heavy.Alive && heavy.CurrentControl == Enemy.Control.Downed,
            "short step, no retarget, and the defeated target stays down during the skill");
        room.ResetSkillLab();
        Check(p.HammerRemaining==0 && !p.HammerReady,"lab reset clears hammer cooldown and opportunity");
    }
}
