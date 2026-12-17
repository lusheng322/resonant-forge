using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Owns the visual arena, camera framing and combat presentation.</summary>
public sealed class ForgeView : MonoBehaviour
{
    private Fighter fighter;
    private Camera follow;
    private ForgeHud hud;
    private ForgeAudio sounds;
    private float zoom = 8.6f;
    private Vector3 focus;
    private ForgeDungeon dungeon;

    public void Init(Fighter p, bool assetSample, bool slice)
    {
        fighter = p;
        focus = p.transform.position;
        follow = Camera.main;
        if (!follow)
        {
            var cameraObject = new GameObject("Forge camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(transform, false);
            follow = cameraObject.GetComponent<Camera>();
        }
        if (!follow.GetComponent<AudioListener>()) follow.gameObject.AddComponent<AudioListener>();
        follow.clearFlags = CameraClearFlags.SolidColor;
        follow.backgroundColor = new Color32(27, 39, 48, 255);
        follow.orthographic = true;
        follow.orthographicSize = zoom;
        follow.farClipPlane = 90;
        Frame();
        SetFoundryLighting();
        dungeon = gameObject.AddComponent<ForgeDungeon>();
        dungeon.Build(slice);
        hud = gameObject.AddComponent<ForgeHud>();
        hud.Init(p);
        sounds = gameObject.AddComponent<ForgeAudio>();
        sounds.Init(assetSample);
        if (assetSample) ForgeArtAudioCapture.TryAttach(follow.gameObject);
    }

    public void Display(float health, float maxHealth, int alive, int total, string state, float[] cds)
    {
        if (hud) hud.Display(health, maxHealth, alive, total, state, cds);
    }

    public void Cue(string id)
    {
        if (sounds) sounds.Cue(id);
    }

    internal float CenterOffset(Enemy target) => Mathf.Abs(follow.WorldToViewportPoint(target.ViewCenter).x-.5f);

    internal bool CanSee(Enemy target)
    {
        Vector3 center=target.ViewCenter;
        Vector3 upright=Vector3.up*(target.ViewHalfHeight*.85f);
        Vector3 side=follow.transform.right*(target.ViewHalfWidth*.85f);
        return VisiblePoint(center) || VisiblePoint(center+upright) || VisiblePoint(center-upright) ||
            VisiblePoint(center+side) || VisiblePoint(center-side);
    }

    bool VisiblePoint(Vector3 position)
    {
        Vector3 p=follow.WorldToViewportPoint(position);
        if(p.z<follow.nearClipPlane || p.z>follow.farClipPlane || p.x<0 || p.x>1 || p.y<0 || p.y>1)
            return false;
        Vector3 start=follow.ViewportToWorldPoint(new Vector3(p.x,p.y,follow.nearClipPlane));
        return !Physics.Linecast(start,position,1 << ForgeOrbit.WallLayer,QueryTriggerInteraction.Ignore);
    }

    private void LateUpdate()
    {
        if (!fighter || !follow || !follow.orthographic || Time.timeScale==0) return;
        zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * .7f, 6f, 12.5f);
        follow.orthographicSize = Mathf.Lerp(follow.orthographicSize, zoom, 1f - Mathf.Exp(-9f * Time.unscaledDeltaTime));
        Vector3 target = fighter.transform.position;
        target.y = 0;
        focus = Vector3.Lerp(focus, target, 1f - Mathf.Exp(-8f * Time.deltaTime));
        Frame();
    }

    private void Frame()
    {
        Vector3 offset = new Vector3(0, 14, -10);
        follow.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset));
    }

    internal void ShowSecondHall() => dungeon.ShowSecondHall();

    private void SetFoundryLighting()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.54f,.65f,.75f);
        RenderSettings.ambientEquatorColor = new Color(.39f,.43f,.47f);
        RenderSettings.ambientGroundColor = new Color(.23f,.18f,.16f);
        Light key = null;
        foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (light.type == LightType.Directional) { key = light; break; }
        if (!key)
        {
            var sun = new GameObject("Skylight");
            sun.transform.SetParent(transform, false);
            key = sun.AddComponent<Light>();
            key.type = LightType.Directional;
        }
        key.color = new Color32(255, 223, 180, 255);
        key.intensity = 1.18f;
        key.shadows = LightShadows.Soft;
        key.transform.rotation = Quaternion.Euler(48, -36, 0);
    }
}
