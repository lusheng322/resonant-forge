using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Edits an isolated copy of the loadout while the training room is paused.</summary>
[DefaultExecutionOrder(-100)]
public sealed class ForgeWorkbench : MonoBehaviour
{
    public bool IsOpen { get; private set; }
    public int ClosedFrame { get; private set; } = -1;

    readonly SkillBuild draft = new SkillBuild();
    readonly List<Row> rows = new List<Row>();
    static readonly Color Ink = new Color32(19,32,37,255);
    static readonly Color Plate = new Color32(36,53,57,255);
    static readonly Color Focus = new Color32(49,78,79,255);
    static readonly Color Pale = new Color32(241,238,216,255);
    static readonly Color Brass = new Color32(238,183,111,255);
    static readonly Color Mint = new Color32(126,226,199,255);
    static readonly Color Secondary = new Color32(183,201,196,255);
    ForgeArena arena;
    Font font;
    bool ownsFont, zh;
    RectTransform overlay, content;
    GameObject tabHint;
    Text message, pageTitle;
    ScrollRect scroll;
    RectTransform viewport;
    readonly Image[] tabs = new Image[5];
    int page, cursor;
    float oldScale;

    sealed class Row
    {
        public Image surface;
        public Text badge;
        public Action change;
        public Func<string> status;
    }

    string L(string chinese, string english) => zh ? chinese : english;

    public void Init(ForgeArena owner)
    {
        arena = owner;
        var source = owner.GetComponentInChildren<Text>(true);
        font = source ? source.font : null;
        if (!font)
        {
            font = Font.CreateDynamicFontFromOSFont(new[] {"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},32);
            ownsFont = font;
        }
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        zh = font && font.HasCharacter('炉') && font.HasCharacter('剑');
        EnsureInput();
        CreateCanvas();
        Open();
    }

    void EnsureInput()
    {
        if (EventSystem.current) return;
        var events = new GameObject("Workbench pointer",typeof(EventSystem),typeof(StandaloneInputModule));
        events.transform.SetParent(transform,false);
        // The workbench handles direction, selection and confirmation separately.
        events.GetComponent<EventSystem>().sendNavigationEvents = false;
    }

    public void Open()
    {
        if (IsOpen || !arena || !arena.Playing || arena.Player.Busy || (arena.Lab && arena.Lab.BlocksInput)) return;
        draft.CopyFrom(arena.Player.Build);
        oldScale = Time.timeScale;
        Time.timeScale = 0f;
        IsOpen = true;
        tabHint.SetActive(false);
        overlay.gameObject.SetActive(true);
        SwitchPage(0);
        message.text = L("选择一份配方，或打开技能页逐项调校。","Choose a recipe or tune individual skills.");
    }

    public void Confirm()
    {
        if (!IsOpen) return;
        arena.Player.Build.CopyFrom(draft);
        Close();
    }

    public void Cancel()
    {
        if (IsOpen) Close();
    }

    void Close()
    {
        IsOpen = false;
        ClosedFrame = Time.frameCount;
        Time.timeScale = oldScale;
        overlay.gameObject.SetActive(false);
        tabHint.SetActive(true);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    void Update()
    {
        if (!arena) return;
        if (!IsOpen)
        {
            tabHint.SetActive(arena.Playing);
            if (Input.GetKeyDown(KeyCode.Tab)) Open();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab)) { Cancel(); return; }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { Confirm(); return; }
        if (Input.GetKeyDown(KeyCode.LeftArrow)) SwitchPage((page+4)%5);
        if (Input.GetKeyDown(KeyCode.RightArrow)) SwitchPage((page+1)%5);
        if (Input.GetKeyDown(KeyCode.UpArrow)) SelectRow(Mathf.Max(0,cursor-1));
        if (Input.GetKeyDown(KeyCode.DownArrow)) SelectRow(Mathf.Min(rows.Count-1,cursor+1));
        if (Input.GetKeyDown(KeyCode.Space) && rows.Count>0) Activate(cursor);
    }

    void OnDestroy()
    {
        if (IsOpen) Time.timeScale = oldScale;
        if (ownsFont && font) Destroy(font);
    }

    void CreateCanvas()
    {
        var obj = new GameObject("Construct workbench",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        obj.transform.SetParent(transform,false);
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;
        var scaler = obj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280,720);
        scaler.matchWidthOrHeight = .5f;
        var root = (RectTransform)obj.transform;
        // Even the idle hint ignores the mouse: aiming above the character still works.
        var hint = Box(root,"Workbench hint",new Color32(19,32,37,219));
        hint.anchorMin=hint.anchorMax=hint.pivot=new Vector2(.5f,1f);
        hint.sizeDelta=new Vector2(134,28); hint.anchoredPosition=new Vector2(0,-22);
        var hintText=Label(hint,"Hint",L("Tab   构筑台","Tab   Workbench"),15,Brass);
        hintText.alignment=TextAnchor.MiddleCenter;
        hint.GetComponent<Image>().raycastTarget=false;
        tabHint=hint.gameObject;
        overlay = Box(root,"Backdrop",new Color32(8,15,18,206));
        var panel = Box(overlay,"Bench",Ink);
        Bounds(panel,new Vector2(.09f,.065f),new Vector2(.91f,.935f));
        var rail = Box(panel,"Bronze rail",Brass);
        Band(rail,0,3);
        var title = Label(panel,"Title",L("铸造台","Forge workbench"),32,Pale);
        PlaceTop(title.rectTransform,22,10,270,48);
        var close = Button(panel,L("取消   Esc","Cancel   Esc"),Plate,Cancel);
        PlaceRight(close,20,18,125,36);
        var tabsArea = Rect(panel,"Tabs");
        Band(tabsArea,66,41,20);
        string[] captions = { L("配方","Recipes"),L("跳劈","Leap"),L("剑气","Wave"),L("旋风斩","Spin"),L("弹反","Parry") };
        for (int i=0;i<captions.Length;i++)
        {
            int index=i;
            var tab = Button(tabsArea,captions[i],Plate,()=>SwitchPage(index));
            Bounds(tab,new Vector2(i/5f,0),new Vector2((i+1)/5f,1));
            tab.offsetMin=new Vector2(1.5f,0); tab.offsetMax=new Vector2(-1.5f,0);
            tabs[i]=tab.GetComponent<Image>();
        }
        pageTitle=Label(panel,"Page heading","",17,Brass);
        Band(pageTitle.rectTransform,115,32,24);
        var list=Box(panel,"Options",Plate);
        Stretch(list,20,151,20,99);
        scroll=list.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal=false;
        scroll.movementType=ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity=32;
        viewport=Box(list,"Viewport",Ink);
        viewport.gameObject.AddComponent<RectMask2D>();
        content=Rect(viewport,"Rows");
        content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);
        content.sizeDelta=Vector2.zero;
        scroll.viewport=viewport;scroll.content=content;
        message=Label(panel,"Draft status","",16,Mint);
        var messageRect=message.rectTransform;
        messageRect.anchorMin=Vector2.zero;messageRect.anchorMax=Vector2.right;
        messageRect.pivot=Vector2.zero;messageRect.offsetMin=new Vector2(24,52);messageRect.offsetMax=new Vector2(-209,91);
        var keys=Label(panel,"Keyboard",L("← → 换页    ↑ ↓ 选择    空格 切换    滚轮 浏览","← → Pages    ↑ ↓ Select    Space Change    Wheel Scroll"),14,Secondary);
        keys.rectTransform.anchorMin=Vector2.zero;keys.rectTransform.anchorMax=Vector2.right;keys.rectTransform.pivot=Vector2.zero;
        keys.rectTransform.offsetMin=new Vector2(24,14);keys.rectTransform.offsetMax=new Vector2(-194,53);
        var apply=Button(panel,L("应用并开战   ↵","Apply & fight   ↵"),new Color32(55,106,98,255),Confirm);
        apply.anchorMin=apply.anchorMax=apply.pivot=Vector2.right;apply.sizeDelta=new Vector2(170,51);apply.anchoredPosition=new Vector2(-20,22);
        overlay.gameObject.SetActive(false);
    }

    void SwitchPage(int next)
    {
        page=next;cursor=0;scroll.StopMovement();
        foreach (Row row in rows)
        {
            row.surface.gameObject.SetActive(false);
            Destroy(row.surface.gameObject);
        }
        rows.Clear();
        for(int i=0;i<tabs.Length;i++) tabs[i].color=i==page ? Focus : Plate;
        pageTitle.text=page==0 ? L("试炼配方 · 载入后仍可逐项修改","Training recipes · customize after loading") :
            L("技能调校 · 同一技能可装一种高级形态，多种普通强化","One advanced form per skill · normal modules combine");
        Populate();
        content.sizeDelta=new Vector2(0,rows.Count*61f);
        content.anchoredPosition=Vector2.zero;
        Refresh();
    }

    void Activate(int index)
    {
        cursor=index;rows[index].change();
        message.text=L("草案已更新。应用后生效，取消可保留原构筑。","Draft updated. Apply to equip, or cancel to keep your loadout.");
        Refresh();
    }

    void SelectRow(int index)
    {
        if (rows.Count==0) return;
        cursor=index;Refresh();
        Canvas.ForceUpdateCanvases();
        float y=content.anchoredPosition.y;
        float top=index*61f, bottom=top+60f;
        if (top<y) y=top;
        if (bottom>y+viewport.rect.height) y=bottom-viewport.rect.height;
        scroll.StopMovement();
        content.anchoredPosition=new Vector2(0,Mathf.Clamp(y,0,Mathf.Max(0,content.rect.height-viewport.rect.height)));
    }

    void Refresh()
    {
        for(int i=0;i<rows.Count;i++)
        {
            Row row=rows[i];row.surface.color=i==cursor ? Focus : Plate;
            row.badge.text=row.status();
            row.badge.color=row.badge.text==L("休眠","Dormant") ? Brass : Mint;
        }
    }

    void Entry(string title,string description,Action change,Func<string> status)
    {
        int index=rows.Count;
        var strip=Box(content,"Option "+index,Plate);
        Band(strip,index*61,58,1);
        var btn=strip.gameObject.AddComponent<Button>();
        btn.targetGraphic=strip.GetComponent<Image>();
        btn.navigation=new Navigation{mode=Navigation.Mode.None};
        btn.onClick.AddListener(()=>Activate(index));
        var name=Label(strip,"Name",title,19,Pale);
        Band(name.rectTransform,2,28,12);
        var details=Label(strip,"Mechanic",description,15,Secondary);
        Band(details.rectTransform,28,28,12);
        details.resizeTextForBestFit=true;details.resizeTextMinSize=11;details.resizeTextMaxSize=15;
        var badge=Label(strip,"State","",15,Mint);
        badge.alignment=TextAnchor.MiddleRight;
        PlaceRight(badge.rectTransform,12,2,100,27);
        rows.Add(new Row{surface=strip.GetComponent<Image>(),badge=badge,change=change,status=status});
    }

    void Module(Mod module,string title,string desc)
    {
        Entry(title,desc,()=>{if(draft.Owns(module)) draft.Remove(module); else draft.Add(module);},
            ()=>!draft.Owns(module)? L("未装","Off") : draft.Has(module)? L("已装","On") : L("休眠","Dormant"));
    }

    void Shape(int slot,Form form,string title,string desc)
    {
        Entry(title,desc,()=>draft.SetForm(slot,form),()=>draft.GetForm(slot)==form ? L("当前形态","Equipped") : L("换形","Form"));
    }

    void Recipe(string title,string desc,Form leap,Form spin,Form parry,params Mod[] modules)
    {
        var recipe=new SkillBuild();
        recipe.SetForm(0,leap);recipe.SetForm(2,spin);recipe.SetForm(3,parry);
        foreach(Mod mod in modules) recipe.Add(mod);
        Entry(title,desc,()=>draft.CopyFrom(recipe),()=>Matches(recipe)?L("已载入","Loaded"):L("载入","Load"));
    }

    bool Matches(SkillBuild recipe)
    {
        for(int i=0;i<4;i++) if(draft.GetForm(i)!=recipe.GetForm(i)) return false;
        foreach(Mod mod in Enum.GetValues(typeof(Mod))) if(draft.Owns(mod)!=recipe.Owns(mod)) return false;
        return true;
    }

    void Populate()
    {
        if(page==0)
        {
            Recipe(L("基础试炼","Base training"),L("四项基础技能，从空白构筑开始。","Start with four basic sword skills."),Form.Base,Form.Base,Form.Base);
            Recipe(L("凌空处决","Air execution"),L("旋风击飞后，对画面内目标按 1 反握贯地。","Launch with Spin, then press 1 to execute a visible target."),Form.Execute,Form.Base,Form.Base,Mod.SpinLaunch);
            Recipe(L("穿阵回刃","Relaying blades"),L("剑气贯穿目标后重新寻敌，并从第一次命中处分裂。","Wave pierces, seeks a new target, and splits on first contact."),Form.Base,Form.Base,Form.Base,Mod.Pierce,Mod.Seek,Mod.Relay,Mod.Split);
            Recipe(L("近身风暴","Close storm"),L("持续旋风与剑气融合；再次按 3 收招。","Channel Spin with fused Wave. Press 3 again to finish."),Form.Base,Form.Channel,Form.Base,Mod.Fusion,Mod.Orbit,Mod.Swift,Mod.Pierce);
            Recipe(L("守势反伤","Thorns guard"),L("按 4 进入防御架势，减伤并向攻击者反伤。","Press 4 to guard, soften incoming hits and reflect damage."),Form.Base,Form.Base,Form.Guard,Mod.Counter);
            Recipe(L("弹反处决","Parry execution"),L("迎击成功后追加反击，提示后按 1 可追击地面攻击者。","A successful parry counters and enables execution with 1."),Form.Execute,Form.Base,Form.Echo,Mod.Counter);
            Recipe(L("聚集爆发","Furnace vortex"),L("开旋风牵引目标，集中释放爆炸剑气。","Pull with Spin and burst clustered enemies using explosive Wave."),Form.Base,Form.Channel,Form.Base,Mod.Pull,Mod.Blast,Mod.Fusion);
        }
        else if(page==1)
        {
            Shape(0,Form.Base,L("基础 · 跳劈","Base · Leap"),L("按 1 锁定前方目标，跃向近侧斩击。","Press 1 to leap to a target in front of you."));
            Shape(0,Form.Spike,L("特殊 · 钉地","Special · Ground spike"),L("按 1 向瞄准方向短跳插地，随后产生冲击波。","Press 1 for a short directional leap and delayed shockwave."));
            Shape(0,Form.Execute,L("究极 · 凌空处决","Ultimate · Air execution"),L("击飞后按 1，优先处决画面内最大生命值最高的目标。","Press 1 to execute the visible airborne target with the most max HP."));
            Module(Mod.LeapArea,L("扩震","Wide impact"),L("跳劈、钉地初段和凌空处决落地时，额外伤害附近敌人。","Adds nearby damage to Leap, Spike landing and Execution."));
            Module(Mod.LeapStun,L("震晕","Concussion"),L("跳劈命中附加眩晕。","Leap hits stun targets."));
            Module(Mod.ShockLaunch,L("上涌冲击","Upheaval"),L("赋予冲击波击飞；基础跳劈时休眠。","Adds launch to shockwaves. Dormant with base Leap."));

        }
        else if(page==2)
        {
            Module(Mod.Pierce,L("贯穿","Pierce"),L("穿过目标继续飞行，延长环绕的存在。","Passes through targets. Orbiting blades can persist."));
            Module(Mod.Seek,L("追踪","Seek"),L("转向敌人。与环绕组合时形成飞出的追踪圆环。","Seeks enemies. With Orbit, launches a moving ring."));
            Module(Mod.Relay,L("接力追踪","Relay"),L("命中后搜索下一目标；需要同时拥有贯穿和追踪。","Seeks another target after impact. Requires Pierce and Seek."));
            Module(Mod.Split,L("分裂","Split"),L("首次有效命中时产生两枚子剑气。","The first valid hit sends out two child blades."));
            Module(Mod.Blast,L("爆炸","Blast"),L("命中后爆炸，受内部冷却限制。环绕爆炸可能伤及自己。","Hits cause blasts with a shared interval. Orbit blasts can hurt you."));
            Module(Mod.Orbit,L("环绕","Orbit"),L("剑气环绕角色，追踪可使圆环飞出。","Blades orbit you. Seek launches the ring forward."));
            Module(Mod.Return,L("回旋","Return"),L("出程后回旋，贴身环绕时休眠；搭配追踪后恢复。","Blades return. Dormant in a stationary Orbit until Seek is added."));
            Module(Mod.WideOrbit,L("外环","Wide orbit"),L("扩大轨道半径，减少贴身爆炸风险；需要环绕。","Increases orbit radius and reduces self-blast risk. Requires Orbit."));
        }
        else if(page==3)
        {
            Shape(2,Form.Base,L("基础 · 一周斩","Base · Spin"),L("按 3 旋转一周，攻击周身一次。","Press 3 for one sweep around you."));
            Shape(2,Form.Channel,L("特殊 · 持续旋风","Special · Channel"),L("按 3 持续旋转，可走位；再次按 3 完成最后一圈后收招。","Press 3 to spin while moving. Press 3 again to finish on a full turn."));
            Module(Mod.SpinLaunch,L("扬尘","Launch"),L("旋风终结时击飞周围敌人，可衔接凌空处决。","Launches nearby foes at the finish, enabling execution."));
            Module(Mod.Pull,L("牵引","Pull"),L("旋转时将敌人拉向角色。","Draws enemies toward the rotating fighter."));
            Module(Mod.Swift,L("游刃","Mobility"),L("提高旋转时的机动性。","Improves movement while spinning."));
            Module(Mod.Armor,L("霸体","Armor"),L("旋转期间抵抗重击打断，仍可能受到伤害。","Resists heavy-hit interruption during Spin."));
            Module(Mod.Invincible,L("无敌","Invincibility"),L("旋转期间防止受到伤害，可与霸体共存。","Prevents damage while spinning. Combines with Armor."));
            Module(Mod.Fusion,L("极稀有 · 同频销","Rare · Coupling pin"),L("持续旋风联动剑气，同时占两项技能；基础旋风时休眠。","Channel emits Waves using both skills. Dormant with base Spin."));
        }
        else
        {
            Shape(3,Form.Base,L("基础 · 弹反","Base · Parry"),L("按 4 迎击，及时接招可打断敌人。","Press 4 just before impact to interrupt the attacker."));
            Shape(3,Form.Pommel,L("特殊 · 剑柄打击","Special · Pommel"),L("按 4 主动打断并短晕，不产生成功弹反。","Press 4 to interrupt and briefly stun with the hilt."));
            Shape(3,Form.Guard,L("特殊 · 防御架势","Special · Guard"),L("按 4 持续减伤；装配反击后可反伤。","Press 4 to reduce incoming damage; Counter adds reflection."));
            Shape(3,Form.Echo,L("究极 · 回响","Ultimate · Echo"),L("成功弹反后可按 1 处决攻击者，无需击飞，仍需冷却就绪。","On parry, press 1 to execute the grounded attacker if ready."));
            Module(Mod.Counter,L("反击","Counter"),L("成功弹反后追加攻击，防御架势中改为反伤。","Adds a riposte after parrying or damage reflection in Guard."));
            Module(Mod.WideCounter,L("范围反击","Wide counter"),L("反击同时打击附近敌人；需要反击。","Counter strikes nearby foes. Requires Counter."));
            Module(Mod.LongStun,L("蓄力剑柄","Weighted pommel"),L("延长剑柄打击的冷却，换取更长的眩晕；其他弹反形态下休眠。","Pommel stuns longer at the cost of a longer cooldown. Dormant in other forms."));
        }
    }

    static RectTransform Rect(RectTransform parent,string name)
    {
        var rect=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        rect.SetParent(parent,false);Bounds(rect,Vector2.zero,Vector2.one);
        return rect;
    }
    static void Bounds(RectTransform rect,Vector2 min,Vector2 max)
    {
        rect.anchorMin=min;rect.anchorMax=max;rect.offsetMin=Vector2.zero;rect.offsetMax=Vector2.zero;
    }
    static void Stretch(RectTransform rect,float left,float top,float right,float bottom)
    {
        Bounds(rect,Vector2.zero,Vector2.one);rect.offsetMin=new Vector2(left,bottom);rect.offsetMax=new Vector2(-right,-top);
    }
    static void Band(RectTransform rect,float top,float height,float inset=0)
    {
        Bounds(rect,Vector2.up,Vector2.one);
        rect.offsetMin=new Vector2(inset,-top-height);rect.offsetMax=new Vector2(-inset,-top);
    }
    static void PlaceTop(RectTransform rect,float x,float y,float w,float h)
    {
        rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.up;
        rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);
    }
    static void PlaceRight(RectTransform rect,float x,float y,float w,float h)
    {
        rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one;
        rect.anchoredPosition=new Vector2(-x,-y);rect.sizeDelta=new Vector2(w,h);
    }
    static RectTransform Box(RectTransform parent,string name,Color color)
    {
        var r=Rect(parent,name);
        r.gameObject.AddComponent<Image>().color=color;
        return r;
    }
    Text Label(RectTransform parent,string name,string value,int size,Color color)
    {
        var t=Rect(parent,name).gameObject.AddComponent<Text>();
        t.font=font;t.text=value;t.fontSize=size;t.color=color;
        t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;
        return t;
    }
    RectTransform Button(RectTransform parent,string caption,Color color,Action action)
    {
        var r=Box(parent,caption,color);
        var btn=r.gameObject.AddComponent<Button>();
        btn.targetGraphic=r.GetComponent<Image>();
        btn.navigation=new Navigation{mode=Navigation.Mode.None};
        btn.onClick.AddListener(()=>action());
        Label(r,"Caption",caption,17,Pale).alignment=TextAnchor.MiddleCenter;
        return r;
    }
}

