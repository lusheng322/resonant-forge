using UnityEngine;
using UnityEngine.UI;

public sealed class ForgeHud : MonoBehaviour
{
    private static readonly Color Ink = new Color32(20,31,35,236);
    private static readonly Color Paper = new Color32(244,239,217,255);
    private static readonly Color Bronze = new Color32(235,176,103,255);
    private static readonly Color Muted = new Color32(174,191,188,255);
    private static readonly Color Aqua = new Color32(108,210,185,255);
    private static readonly Vector2 TopLeft = new Vector2(0,1);
    private static readonly Vector2 TopRight = Vector2.one;
    private static readonly Vector2 Bottom = new Vector2(.5f,0);
    private Font font;
    private bool chinese;
    private RectTransform root;
    private Text vitality, objective, result;
    private Text hammerTimer;
    private UnityEngine.UI.Image hammerAccent;
    private int shownHammer=-2;
    private RectTransform hpFill, endPanel;
    private Fighter player;
    private Expedition run;
    private Text location;
    readonly Text[] bindings=new Text[2];
    private SliceRun slice;
    private bool training;
    private readonly Text[] skillNames = new Text[4];
    private readonly Text[] timers = new Text[4];
    private readonly Image[] skillAccents = new Image[4];
    private readonly int[] shownTimes = { -1,-1,-1,-1 };
    private bool lastSeal;
    private int lastHealth = -1, lastMax = -1, lastAlive = -1, lastTotal = -1;
    private string previousState;

    public void Init(Fighter fighter)
    {
        player=fighter;
        var arena=GetComponent<ForgeArena>();
        run=arena.Run;
        slice=arena.Slice;
        training=arena.SkillLabMode;
        font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 32);
        chinese = font && font.HasCharacter('炉') && font.HasCharacter('剑');
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var canvasObject = new GameObject("Forge HUD",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform,false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280,720);
        scaler.matchWidthOrHeight = .5f;
        root = (RectTransform)canvasObject.transform;

        var hp = Panel(root, "Vitality", TopLeft, new Vector2(24,-22), new Vector2(247,70), Ink);
        Panel(hp, "Trim", TopLeft, Vector2.zero, new Vector2(3,70), Bronze);
        Label(hp, "Name", L("巡铸者","FORGE WARDEN"), TopLeft, new Vector2(14,-5),new Vector2(145,33),22,Paper);
        vitality = Label(hp,"Health", "",TopRight,new Vector2(-13,-7),new Vector2(85,30),16,Muted,TextAnchor.MiddleRight);
        var track = Panel(hp,"Vitality track",TopLeft,new Vector2(15,-44),new Vector2(217,9),new Color32(75,85,84,255));
        hpFill = Panel(track,"Vitality fill",TopLeft,Vector2.zero,track.sizeDelta,Aqua);

        var task = Panel(root,"Objective",TopRight,new Vector2(-24,-22),new Vector2(236,70),Ink);
        location=Label(task,"Location",arena.Run ? "鸣炉   /   炉心远征" : slice ? L("鸣炉  /  筛渣台","SIFTING FLOOR") :
            training ? L("鸣炉  /  技能训练场","SKILL LAB") : L("鸣炉  /  铸造场","RESONANT FORGE"),
            TopLeft,new Vector2(14,-4),new Vector2(206,27),15,Bronze);
        objective = Label(task,"Enemies","",TopLeft,new Vector2(14,-29),new Vector2(212,31),20,Paper);
        string[] skills = chinese ? new[]{"跳劈","剑气","旋风斩","弹反"} : new[]{"Leap","Wave","Spin","Parry"};
        for (int i=0;i<(run?2:skills.Length);i++)
        {
            if(run)
            {
                var slot=Panel(root,"Slot "+i,Bottom,new Vector2(i*174-87,46),new Vector2(164,61),Ink);
                skillAccents[i]=Panel(slot,"Ready",TopLeft,Vector2.zero,new Vector2(164,3),Aqua).GetComponent<Image>();
                bindings[i]=Label(slot,"Key","",TopLeft,new Vector2(7,-9),new Vector2(65,23),16,Bronze);
                skillNames[i]=Label(slot,"Skill","",TopLeft,new Vector2(73,-6),new Vector2(90,29),19,Paper);
                timers[i]=Label(slot,"Cooldown","",TopLeft,new Vector2(9,-34),new Vector2(145,20),14,Muted);
                continue;
            }
            var card = Panel(root,"Skill "+(i+1),Bottom,new Vector2(slice ? 0 : (training?-228:-171)+i*114,46),new Vector2(106,61),Ink);
            if(slice && i!=1) card.gameObject.SetActive(false);
            skillAccents[i] = Panel(card,"Ready line", TopLeft,Vector2.zero,new Vector2(106,3),Aqua).GetComponent<Image>();
            Label(card,"Key",(i+1).ToString(), TopLeft,new Vector2(8,-8),new Vector2(22,25),16,Bronze);
            skillNames[i]=Label(card,"Skill name",skills[i], TopLeft,new Vector2(30,-6),new Vector2(75,29),18,Paper);
            timers[i] = Label(card,"Cooldown","", TopLeft,new Vector2(8,-34),new Vector2(96,19),13,Muted);
        }
        if(training)
        {
            var card=Panel(root,"Skill 5",Bottom,new Vector2(228,46),new Vector2(106,61),Ink);
            hammerAccent=Panel(card,"Ready line",TopLeft,Vector2.zero,new Vector2(106,3),Muted).GetComponent<UnityEngine.UI.Image>();
            Label(card,"Key","5",TopLeft,new Vector2(8,-8),new Vector2(22,25),16,Bronze);
            Label(card,"Skill name",L("落砧锤","Hammer Slam"),TopLeft,new Vector2(30,-6),new Vector2(104,29),18,Paper);
            hammerTimer=Label(card,"Cooldown","",TopLeft,new Vector2(8,-34),new Vector2(96,19),13,Muted);
        }
        var guide=Panel(root,"Controls",Bottom,new Vector2(0,10),new Vector2(805,27),Ink);
        Label(guide,"Guide",arena.Run ? "WASD  移动转向     鼠标  转镜     按住左键  连击     Shift  闪避     Esc  暂停 / 改键" : slice ? L("WASD 移动    鼠标转镜    左键挥剑    Shift 闪避    2 剑气    R 重开    Esc 退出","WASD Move   Mouse Orbit   LMB Slash   Shift Dodge   2 Wave   R Restart   Esc Quit") : arena.ThirdPerson ? L("WASD 镜头相对移动    鼠标转镜    左键挥剑    Shift 闪避    1–4 技能    Tab 锻造    R 重试","WASD Move   Mouse Orbit   LMB Slash   Shift Dodge   1-4 Skills   Tab Forge   R Retry") : L("WASD 移动与转向    左键挥剑    Shift 闪避    滚轮缩放    Tab 锻造    R 重试    Esc 退出",
            "WASD   Move and turn      LMB   Slash      Shift   Dodge      Wheel   Zoom      Tab   Forge      R   Retry      Esc   Quit"),
            new Vector2(.5f,.5f), Vector2.zero,guide.sizeDelta,15,Paper,TextAnchor.MiddleCenter);

        endPanel = Panel(root,"Outcome",new Vector2(.5f,.5f),Vector2.zero,new Vector2(400,142),Ink);
        Panel(endPanel,"Upper rim",TopLeft,Vector2.zero,new Vector2(400,3),Bronze);
        result = Label(endPanel,"Result","",TopLeft,new Vector2(0,-17),new Vector2(400,62),35,Paper,TextAnchor.MiddleCenter);
        Label(endPanel,"Restart hint",L("R  再次试炼       Esc  退出","R   Battle again       Esc   Quit"),TopLeft,new Vector2(0,-81),new Vector2(400,37),18,Muted,TextAnchor.MiddleCenter);
        endPanel.gameObject.SetActive(false);
    }

    private string L(string zh, string en) => chinese ? zh : en;

    public void Display(float health,float maxHealth,int alive,int total,string state,float[] cooldowns)
    {
        int hp = Mathf.CeilToInt(Mathf.Max(health,0)), max = Mathf.CeilToInt(maxHealth);
        if (hp != lastHealth || max != lastMax)
        {
            vitality.text = hp + " / " + max;
            hpFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,217*Mathf.Clamp01(health/Mathf.Max(1,maxHealth)));
            lastHealth = hp;
            lastMax = max;
        }
        bool sealRoom=run && run.SealRoom;
        if (alive != lastAlive || total != lastTotal || lastSeal!=sealRoom)
        {
            lastSeal=sealRoom;
            if(sealRoom) objective.text=L("场上守军   ","Defenders   ")+alive;
            else if(training) objective.text=L("存活目标   ","Targets   ")+alive+" / "+total;
            else objective.text = (slice ? (slice.Chosen==SliceRun.Upgrade.None ? L("首战   ","First fight   ") : L("第二战   ","Second fight   ")) : L("清除失律傀儡   ","Purge constructs   ")) + Mathf.Clamp(total-alive,0,total) + " / " + total;
            lastAlive = alive;
            lastTotal = total;
        }
        if(run)
        {
            location.text=run.ModeTitle;
            if(player.Shield>0) vitality.text=hp+" +"+Mathf.CeilToInt(player.Shield);
            else if(vitality.text.Contains("+")) vitality.text=hp+" / "+max;
            for(int i=0;i<2;i++)
            {
                int skill=run.Skill(i);
                bindings[i].text=run.Binding(i);
                skillNames[i].text=run.SkillTitle(skill);
                int t=skill<0?-5:player.Sustaining(skill)?-2:Mathf.CeilToInt(cooldowns[skill]*10);
                if(shownTimes[i]==t) continue;
                shownTimes[i]=t;
                timers[i].text=t==-5?"战后学习":t==-2?"再次收招":t==0?"就绪":(t*.1f).ToString("0.0")+" s";
                skillAccents[i].color=t==0?Aqua:Muted*.65f;
            }
        }
        else if (cooldowns != null)
            for (int i=0;i<Mathf.Min(4,cooldowns.Length);i++)
            {
                int tenths = Mathf.CeilToInt(Mathf.Max(0,cooldowns[i])*10);
                if(player.Sustaining(i)) tenths=-2;
                Form form=player.Build.GetForm(i);
                string title=form==Form.Spike?L("钉地","Spike"):form==Form.Execute?L("凌空处决","Execution"):
                    form==Form.Channel?L("长旋","Vortex"):form==Form.Guard?L("架势","Guard"):
                    form==Form.Pommel?L("柄击","Pommel"):form==Form.Echo?L("回鸣","Echo"):
                    i==0?L("跳劈","Leap"):i==1?L("剑气","Wave"):i==2?L("旋风斩","Spin"):L("弹反","Parry");
                if(skillNames[i].text!=title) {skillNames[i].text=title; shownTimes[i]=-1;}
                if(form==Form.Execute && tenths==0)
                    tenths=player.ExecutionReady ? -3 : player.ExecutionPending ? -4 : 0;
                if (tenths == shownTimes[i]) continue;
                shownTimes[i] = tenths;
                timers[i].text = tenths==-3 ? L("按 1 · 处决","Press 1") : tenths==-4 ? L("等收招/入镜","View / recover") : tenths==-2 ? L("再次收招","End") : tenths == 0 ? (form==Form.Execute?L("等待条件","Waiting"):L("就绪","Ready")) : (tenths*.1f).ToString("0.0")+" s";
                skillAccents[i].color = tenths==-3 ? Bronze : tenths == 0 ? Aqua : Muted*.65f;
            }
        if(hammerTimer)
        {
            int value=Mathf.CeilToInt(player.HammerRemaining*10f);
            if(value==0 && player.HammerReady) value=-1;
            if(shownHammer!=value)
            {
                shownHammer=value;
                hammerTimer.text=value<0?L("按 5 · 重击","Press 5"):value==0?L("近身重控/倒地","Close / stagger"):
                    (value*.1f).ToString("0.0")+" s";
                hammerAccent.color=value<0?Bronze:Muted*.65f;
            }
        }
        if (state != previousState)
        {
            previousState = state;
            bool won = state == "Victory";
            endPanel.gameObject.SetActive(won || state=="Defeat");
            result.text = won ? (slice ? L("筛渣台 · 试炼完成","Trial complete") : L("炉心复鸣","The forge resounds")) : L("炉火已熄","The forge falls silent");
            result.color = won ? Aqua : Bronze;
        }
    }

    private static RectTransform Rect(RectTransform parent,string name,Vector2 anchor,Vector2 offset,Vector2 size)
    {
        var r = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=r.pivot=anchor;
        r.anchoredPosition=offset;
        r.sizeDelta=size;
        return r;
    }

    private static RectTransform Panel(RectTransform parent,string name,Vector2 anchor,Vector2 offset,Vector2 size,Color color)
    {
        var r = Rect(parent,name,anchor,offset,size);
        var image = r.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return r;
    }

    private Text Label(RectTransform parent,string name,string content,Vector2 anchor,Vector2 offset,Vector2 size,int points,Color color,TextAnchor align=TextAnchor.MiddleLeft)
    {
        var t = Rect(parent,name,anchor,offset,size).gameObject.AddComponent<Text>();
        t.font=font;
        t.fontSize=points;
        t.color=color;
        t.alignment=align;
        t.horizontalOverflow=HorizontalWrapMode.Overflow;
        t.verticalOverflow=VerticalWrapMode.Overflow;
        t.raycastTarget=false;
        t.text=content;
        return t;
    }

    private void OnDestroy()
    {
        if (font && font.dynamic && font != Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")) Destroy(font);
    }
}
