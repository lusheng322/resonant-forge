using UnityEngine;

// Observing the player never rotates the actor. Camera yaw only maps movement input.
[DefaultExecutionOrder(-50)]
public sealed class ForgeOrbit : MonoBehaviour
{
    public const int WallLayer = 8;
    ForgeArena room;
    Camera lens;
    float yaw, pitch = 17f, distance = 5.4f;
    bool captured, suppressHeldClick;
    public bool CombatInputReady => captured;
    public bool CanSwing => captured && !suppressHeldClick;
    public Vector3 Heading => Quaternion.Euler(0,yaw,0) * Vector3.forward;
    public Vector3 Movement(Vector3 local) => Quaternion.Euler(0,yaw,0) * Vector3.ClampMagnitude(local,1);

    public void Init(ForgeArena arena, Camera camera)
    {
        room = arena;
        lens = camera;
        lens.orthographic = false;
        lens.fieldOfView = 64;
        lens.nearClipPlane = .06f;
        Frame();
    }

    void Update()
    {
        if (!Input.GetMouseButton(0)) suppressHeldClick=false;
        bool active = Application.isFocused && room.Playing && !room.InputPaused;
        if (active != captured)
        {
            SetCapture(active);
            return;
        }
        if (active && !room.Player.ScriptedInput)
            Orbit(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
    }

    public void ResetView()
    {
        yaw=0;
        pitch=17;
        distance=5.4f;
        Frame();
    }

    public void Orbit(float horizontal,float vertical)
    {
        if(room.Run) { horizontal*=room.Run.Sensitivity; vertical*=room.Run.Sensitivity; }
        yaw = Mathf.Repeat(yaw + horizontal * 2.8f,360f);
        pitch = Mathf.Clamp(pitch - vertical * 2.2f,5f,53f);
    }

    void SetCapture(bool active)
    {
        captured = active;
        if (active) suppressHeldClick=Input.GetMouseButton(0);
        Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !active;
    }

    void OnApplicationFocus(bool focused) { if (!focused) SetCapture(false); }
    void OnDisable() => SetCapture(false);
    void LateUpdate() => Frame();

    void Frame()
    {
        if (!room || !lens) return;
        var player = room.Player;
        if(room.Run && room.Run.AtTitle)
        {
            var focus=player.transform.position+Vector3.up*1.02f;
            var eye=focus+new Vector3(1.54f,.28f,1.87f);
            lens.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye)*Quaternion.Euler(0,16,0));
            return;
        }
        // Frame both the grounded victim and the airborne actor during the press.
        float framingLift = Mathf.Clamp(player.PressVisualHeight * .43f, 0, 1.35f);
        Vector3 pivot = player.transform.position + Vector3.up * (1.65f + framingLift);
        var rotation = Quaternion.Euler(pitch,yaw,0);
        var back = rotation * Vector3.back;
        if (room.AssetSample)
        {
            // Open the right-side silhouette of the hand and the target in close combat.
            Vector3 shoulder = Quaternion.Euler(0,yaw,0) * Vector3.right;
            back = (back*5.4f + shoulder*1.15f).normalized;
        }
        float limit = Physics.SphereCast(pivot,.18f,back,out var hit,5.4f,1 << WallLayer,
            QueryTriggerInteraction.Ignore) ? Mathf.Max(.1f,hit.distance-.04f) : 5.4f;
        distance = Mathf.Min(limit,Mathf.MoveTowards(distance,limit,Time.unscaledDeltaTime*7));
        // At arm's length the helmet would fill the entire viewport. Look over it,
        // lifting vertically within the already swept horizontal footprint.
        float lift=2.25f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.2f,.65f,distance));
        Vector3 offset=back*distance+Vector3.up*lift;
        lens.transform.SetPositionAndRotation(pivot+offset,Quaternion.LookRotation(-offset));
    }
}
