using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-75)]
public sealed class SkillLab : MonoBehaviour
{
    static readonly Vector2 Center = new Vector2(.5f,.5f);
    static readonly Vector2 TopLeft = new Vector2(0,1);
    static readonly Color Ink = new Color32(20,31,35,248);
    static readonly Color Plate = new Color32(35,54,58,255);
    static readonly Color On = new Color32(41,87,77,255);
    static readonly Color Off = new Color32(53,61,63,255);
    static readonly Color Paper = new Color32(244,239,217,255);
    static readonly Color Brass = new Color32(238,183,111,255);
    static readonly Color Muted = new Color32(182,202,197,255);
    static readonly Color HealthFill = new Color32(218,91,76,255);
    static readonly Color HitFlash = new Color32(255,220,158,255);
    const float DamageFeedbackTime = .55f;
    static readonly Vector3[] Positions = {
        new Vector3(-1.35f,0,2.55f), new Vector3(1.65f,0,2.85f),
        new Vector3(-4.8f,0,4.45f), new Vector3(0,0,3.1f)
    };

    sealed class Slot
    {
        public readonly bool[] Enabled = { false, false, true };
        public Enemy Enemy;
        public Text Status;
        public RectTransform HealthBar;
        public UnityEngine.UI.Image Fill;
        public Text Damage;
        public float PreviousHealth, PreviousMaxHealth, HitAt;
        public readonly Button[] Controls = new Button[3];
    }

    readonly Slot[] slots = { new Slot(),new Slot(),new Slot(),new Slot() };
    readonly Button[] all = new Button[3];
    ForgeArena room;
    Camera lens;
    Font font;
    bool chinese;
    RectTransform screen, overlay;
    GameObject hint;
    int closedFrame = -1;
    float previousScale;

    public bool IsOpen { get; private set; }
    public bool BlocksInput => IsOpen || closedFrame==Time.frameCount;
    string L(string zh,string en) => chinese ? zh : en;

    internal void Init(ForgeArena owner)
    {
        room=owner;
        lens=Camera.main;
        font=owner.GetComponentInChildren<Text>(true).font;
        chinese=font.HasCharacter('训') && font.HasCharacter('练');
        var obj=new GameObject("Skill Lab UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        obj.transform.SetParent(transform,false);
        screen=(RectTransform)obj.transform;
        var canvas=obj.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=40;
        var scaler=obj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720);
        scaler.matchWidthOrHeight=.5f;

        var hintBox=Surface(screen,"Console hint",new Vector2(.5f,1),new Vector2(0,-76),new Vector2(190,30),Ink,false);
        Label(hintBox,"Open key",L("F2  训练控制台","F2  Training console"),Center,Vector2.zero,hintBox.sizeDelta,15,Paper);
        hint=hintBox.gameObject;
        for(int i=0;i<slots.Length;i++)
        {
            var slot=slots[i];
            slot.HealthBar=Surface(screen,"Enemy health "+(i+1),Center,Vector2.zero,
                new Vector2(i==3?92:72,9),Ink,false);
            var fill=Surface(slot.HealthBar,"Health fill",new Vector2(0,.5f),new Vector2(2,0),
                new Vector2(0,5),HealthFill,false);
            fill.pivot=new Vector2(0,.5f);
            slot.Fill=fill.GetComponent<UnityEngine.UI.Image>();
            slot.Damage=Label(slot.HealthBar,"Hit damage","",Center,new Vector2(0,19),new Vector2(84,22),17,HitFlash);
            var outline=slot.Damage.gameObject.AddComponent<UnityEngine.UI.Outline>();
            outline.effectColor=new Color32(13,19,22,225);
            slot.Damage.gameObject.SetActive(false);
            slot.HealthBar.gameObject.SetActive(false);
        }
        BuildConsole();
        overlay.gameObject.SetActive(false);
        Canvas.preWillRenderCanvases+=UpdateHealthBars;
    }

    void BuildConsole()
    {
        overlay=Surface(screen,"Training overlay",Center,Vector2.zero,Vector2.zero,new Color32(6,14,18,180),true);
        overlay.anchorMin=Vector2.zero;
        overlay.anchorMax=Vector2.one;
        var box=Surface(overlay,"Training console",Center,Vector2.zero,new Vector2(716,442),Ink,true);
        Surface(box,"Accent",TopLeft,new Vector2(358,-2),new Vector2(716,4),Brass,false);
        Label(box,"Title",L("技能训练场","Skill training"),TopLeft,new Vector2(160,-39),new Vector2(264,37),29,Paper,TextAnchor.MiddleLeft);
        Control(box,"Resume",L("继续训练  F2","Resume  F2"),new Vector2(616,-40),new Vector2(148,38),Close);

        string[] columns={L("主动移动","Move"),L("主动攻击","Attack"),L("高血量","High HP")};
        for(int i=0;i<columns.Length;i++)
            Label(box,columns[i],columns[i],TopLeft,new Vector2(321+139*i,-86),new Vector2(121,24),16,Muted);
        Label(box,"All enemies",L("全部敌人","All enemies"),TopLeft,new Vector2(136,-121),new Vector2(216,32),17,Brass,TextAnchor.MiddleLeft);
        for(int i=0;i<all.Length;i++)
        {
            int setting=i;
            all[i]=Control(box,"All "+columns[i],"",new Vector2(321+139*i,-121),new Vector2(121,34),()=>ToggleAll(setting));
        }

        for(int i=0;i<slots.Length;i++)
        {
            var slot=slots[i];
            float y=-172-i*49;
            Surface(box,"Enemy row "+(i+1),TopLeft,new Vector2(358,y),new Vector2(664,42),Plate,false);
            slot.Status=Label(box,"Enemy "+(i+1),"",TopLeft,new Vector2(149,y),new Vector2(223,40),16,Paper,TextAnchor.MiddleLeft);
            for(int j=0;j<slot.Controls.Length;j++)
            {
                int setting=j;
                slot.Controls[j]=Control(box,$"Enemy {i+1} {columns[j]}","",new Vector2(321+139*j,y),new Vector2(121,32),()=>
                {
                    slot.Enabled[setting]=!slot.Enabled[setting];
                    Apply(slot);
                    Refresh();
                });
            }
        }

        Label(box,"Reset behavior",L("复位恢复血量、冷却和站位，保留配方与开关。","Reset restores health, cooldowns and positions. Settings stay."),
            TopLeft,new Vector2(268,-389),new Vector2(480,42),15,Muted,TextAnchor.MiddleLeft);
        Control(box,"Reset",L("复位训练","Reset training"),new Vector2(616,-389),new Vector2(148,40),room.ResetSkillLab);
    }

    internal void Spawn()
    {
        for(int i=0;i<slots.Length;i++)
        {
            slots[i].Enemy=room.SpawnLabEnemy(Positions[i],i==3);
            Apply(slots[i]);
            ResetHealthDisplay(slots[i]);
        }
        Refresh();
    }

    static void Apply(Slot slot)
    {
        if(slot.Enemy && slot.Enemy.Alive)
            slot.Enemy.ConfigureTraining(slot.Enabled[0],slot.Enabled[1],slot.Enabled[2]);
    }

    void ToggleAll(int setting)
    {
        bool enable=!AllEnabled(setting);
        foreach(var slot in slots)
        {
            slot.Enabled[setting]=enable;
            Apply(slot);
        }
        Refresh();
    }

    bool AllEnabled(int setting)
    {
        foreach(var slot in slots) if(!slot.Enabled[setting]) return false;
        return true;
    }

    void Refresh()
    {
        for(int i=0;i<slots.Length;i++)
        {
            var slot=slots[i];
            string name=i==3?L("守炉卫","Warden"):L("巡炉偶","Scout");
            string hp=slot.Enemy && slot.Enemy.Alive ? $"{Mathf.CeilToInt(slot.Enemy.Health)}/{slot.Enemy.MaxHealth:0}" : L("已击败","Defeated");
            slot.Status.text=$"{name}   {hp}";
            for(int j=0;j<slot.Controls.Length;j++)
                SetControl(slot.Controls[j],slot.Enabled[j],slot.Enabled[j]?L("开","On"):L("关","Off"));
        }
        for(int i=0;i<all.Length;i++)
        {
            bool active=AllEnabled(i);
            SetControl(all[i],active,active?L("全部关闭","Turn all off"):L("全部开启","Turn all on"));
        }
    }

    internal void Open()
    {
        if(IsOpen || room.Workbench.IsOpen) return;
        previousScale=Time.timeScale;
        Time.timeScale=0;
        IsOpen=true;
        Refresh();
        overlay.gameObject.SetActive(true);
    }

    void Close()
    {
        if(!IsOpen) return;
        IsOpen=false;
        closedFrame=Time.frameCount;
        Time.timeScale=previousScale;
        overlay.gameObject.SetActive(false);
    }

    void Update()
    {
        if(IsOpen && (Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.Escape))) Close();
        else if(Input.GetKeyDown(KeyCode.F2)) Open();
    }

    static void ResetHealthDisplay(Slot slot)
    {
        slot.PreviousHealth=slot.Enemy.Health;
        slot.PreviousMaxHealth=slot.Enemy.MaxHealth;
        slot.HitAt=float.NegativeInfinity;
        slot.Damage.gameObject.SetActive(false);
    }

    void UpdateHealthBars()
    {
        bool visible=!IsOpen && !room.Workbench.IsOpen;
        hint.SetActive(visible);
        foreach(var slot in slots)
        {
            var enemy=slot.Enemy;
            bool alive=enemy && enemy.Alive;
            if(alive)
            {
                if(slot.PreviousMaxHealth!=enemy.MaxHealth) ResetHealthDisplay(slot);
                else if(enemy.Health<slot.PreviousHealth)
                {
                    slot.HitAt=Time.time;
                    if(enemy.MaxHealth>enemy.BaseMaxHealth)
                        slot.Damage.text="-"+(slot.PreviousHealth-enemy.Health).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
                }
                slot.PreviousHealth=enemy.Health;
            }
            bool show=visible && room.Playing && alive && room.CanSee(enemy);
            slot.HealthBar.gameObject.SetActive(show);
            if(!show) continue;
            Vector3 point=lens.WorldToViewportPoint(enemy.HealthBarAnchor);
            float margin=(slot.HealthBar.sizeDelta.x*.5f+4f)/Mathf.Max(1f,screen.rect.width);
            slot.HealthBar.anchorMin=slot.HealthBar.anchorMax=new Vector2(
                Mathf.Clamp(point.x,margin,1f-margin),Mathf.Clamp(point.y,.08f,.94f));
            float ratio=Mathf.Clamp01(enemy.Health/enemy.MaxHealth);
            slot.Fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,(slot.HealthBar.sizeDelta.x-4f)*ratio);
            float age=Time.time-slot.HitAt;
            slot.Fill.color=Color.Lerp(HitFlash,HealthFill,Mathf.Clamp01(age/.16f));
            bool showDamage=enemy.MaxHealth>enemy.BaseMaxHealth && age<DamageFeedbackTime;
            slot.Damage.gameObject.SetActive(showDamage);
            if(!showDamage) continue;
            float progress=age/DamageFeedbackTime;
            slot.Damage.rectTransform.anchoredPosition=new Vector2(0,19f+7f*progress);
            var tint=HitFlash;
            tint.a=1f-Mathf.InverseLerp(.45f,1f,progress);
            slot.Damage.color=tint;
        }
    }

    void OnDestroy()
    {
        Canvas.preWillRenderCanvases-=UpdateHealthBars;
        if(IsOpen) Time.timeScale=previousScale;
    }

    Button Control(RectTransform parent,string name,string caption,Vector2 position,Vector2 size,UnityEngine.Events.UnityAction click)
    {
        var r=Surface(parent,name,TopLeft,position,size,Plate,true);
        var button=r.gameObject.AddComponent<Button>();
        button.targetGraphic=r.GetComponent<Image>();
        button.onClick.AddListener(click);
        Label(r,"Label",caption,Center,Vector2.zero,size,16,Paper);
        return button;
    }

    static void SetControl(Button button,bool on,string caption)
    {
        button.image.color=on?On:Off;
        button.GetComponentInChildren<Text>().text=caption;
    }

    static RectTransform Rect(RectTransform parent,string name,Vector2 anchor,Vector2 position,Vector2 size)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=anchor;
        r.anchoredPosition=position;
        r.sizeDelta=size;
        return r;
    }

    static RectTransform Surface(RectTransform parent,string name,Vector2 anchor,Vector2 position,Vector2 size,Color color,bool raycast)
    {
        var r=Rect(parent,name,anchor,position,size);
        var image=r.gameObject.AddComponent<Image>();
        image.color=color;
        image.raycastTarget=raycast;
        return r;
    }

    Text Label(RectTransform parent,string name,string value,Vector2 anchor,Vector2 position,Vector2 size,
        int fontSize,Color color,TextAnchor align=TextAnchor.MiddleCenter)
    {
        var label=Rect(parent,name,anchor,position,size).gameObject.AddComponent<Text>();
        label.font=font;
        label.fontSize=fontSize;
        label.color=color;
        label.alignment=align;
        label.text=value;
        label.raycastTarget=false;
        return label;
    }
}
