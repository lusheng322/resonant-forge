using System;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GreatswordSlamCheck
{
    public static void RunHammerWindow() => EnemyWeaponWindow.CheckHammerWindow(capture: false);

    public static void CaptureHammerWindow() => EnemyWeaponWindow.CheckHammerWindow(capture: true);

    public static void Run()
    {
        ForgeArtImport.PrepareGreatsword();
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Slam preview");
        SceneManager.MoveGameObjectToScene(root, scene);
        var actor = ForgeArtActor.Create(root.transform, "KnightSample", 1.78f, player: true, preview: true);
        try
        {
            var hammer = actor.MountSlamHammer();
            if (!hammer || !actor.LeftGrip) throw new InvalidOperationException("Hammer grips or animation are missing.");
            actor.Pose(ForgeArtActor.GreatswordSlam, 9f / 68f);
            float raised = actor.RightGrip.position.y;
            actor.PresentSlamHammer(Fighter.SlamStrikePhase);
            var contact = actor.RightGrip.position;
            Vector3 offhand = hammer.GetChild(0).InverseTransformPoint(actor.LeftGrip.position);
            if (raised < contact.y + .4f || contact.z < .45f || offhand.y >= 0f ||
                new Vector2(offhand.x, offhand.z).magnitude > .16f)
                throw new InvalidOperationException($"Slam pose or offhand grip out of range: {raised}, {contact}, {offhand}.");
            actor.Pose(ForgeArtActor.GreatswordSlam, 1f);
            if (actor.ActiveClip != ForgeArtActor.GreatswordSlam || Mathf.Abs(actor.GreatswordSlamDuration - 68f / 24f) > .01f ||
                actor.ActiveClipTime < 2.8f ||
                Vector3.Distance(contact, actor.RightGrip.position) < .25f)
                throw new InvalidOperationException($"The full slam failed to animate the recovery: {actor.ActiveClipTime:F3}s, {actor.RightGrip.position}.");
            Debug.Log($"LONG HAMMER PASS original raise, offhand grip and full {actor.ActiveClipTime:F3}s recovery.");
        }
        finally
        {
            if (actor) actor.ReleaseAnimation();
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
