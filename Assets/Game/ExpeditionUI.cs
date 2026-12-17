using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed partial class Expedition
{
    static readonly Color Gold=new Color32(245,185,99,255), Mint=new Color32(127,230,202,255),
        Paper=new Color32(250,245,225,255), Ash=new Color32(177,201,199,255),
        Slate=new Color32(33,56,62,255), Ink=new Color32(12,26,32,247);
    Font font;
    RectTransform root, modal, ribbon, bar;
    Canvas hud;
    Text banner, hint;
    string stage;
    int lastHP=-1;
    bool danger;

    readonly RectTransform[] tracks=new RectTransform[6], fills=new RectTransform[6];
    Camera lens;
    readonly Text[] roles=new Text[6];
    Text signalText;
    RectTransform signal;
    void LateUpdate()
    {
        if(!arena || !signal) return;
        Enemy source=null;
        if(Fighting)
            foreach(var foe in arena.Enemies)
                if(foe && foe.Alive && foe.Casting && foe.Alert.Length>0 &&
                    (!source || foe.TimeUntilStrike<source.TimeUntilStrike)) source=foe;
        signal.gameObject.SetActive(source!=null);
        if(source) {
            signalText.text=source.RoleName+"    /    "+source.Alert;
            signalText.color=Color.Lerp(source.Accent,Color.white,.55f);
        }
        for(int i=0;i<tracks.Length;i++)
        {
            var target=i<arena.Enemies.Count?arena.Enemies[i]:null;
            var track=tracks[i];
            bool visible=Fighting && target && target.Alive && target!=boss;
            if(visible)
            {
                var p=lens.WorldToViewportPoint(target.HealthBarAnchor+Vector3.up*.13f);
                visible=p.z>0 && p.x>.03f && p.x<.97f && p.y>.17f && p.y<.86f;
                if(visible)
                {
                    track.anchorMin=track.anchorMax=new Vector2(p.x,p.y);
                    fills[i].sizeDelta=new Vector2(56*target.Health/target.MaxHealth,4);
                    fills[i].GetComponent<Image>().color=target.Telegraphing?Color.white:target.Accent;
                    roles[i].text=(int)target.Role>=2?target.RoleName:"";
                }
            }
            if(track.gameObject.activeSelf!=visible) track.gameObject.SetActive(visible);
        }
    }

    void SetupUI()
    {
        hud=GetComponentInChildren<Canvas>();
        font=hud.GetComponentInChildren<Text>(true).font;
        if(!EventSystem.current)
        {
            var events=new GameObject("Expedition input",typeof(EventSystem),typeof(StandaloneInputModule));
            events.GetComponent<EventSystem>().sendNavigationEvents=false;
        }
        var go=new GameObject("Expedition",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        root=(RectTransform)go.transform;
        root.SetParent(transform,false);
        var canvas=go.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder=40;
        var scaler=go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720);
        scaler.matchWidthOrHeight=.5f;
        lens=Camera.main;
        for(int i=0;i<tracks.Length;i++)
        {
            tracks[i]=Box(root,0,0,60,8,Ink);
            roles[i]=Line(tracks[i],"",0,15,15,Paper);
            roles[i].gameObject.AddComponent<Outline>().effectColor=Color.black;
            fills[i]=Box(tracks[i],-28,0,56,4,Gold);
            fills[i].pivot=new Vector2(0,.5f);
        }
        signal=Box(root,0,-111,339,32,Ink);
        signal.anchorMin=signal.anchorMax=new Vector2(.5f,1);
        signalText=Line(signal,"",0,0,17,Paper);
        ribbon=Box(root,0,-57,450,68,Ink);
        ribbon.anchorMin=ribbon.anchorMax=new Vector2(.5f,1);
        banner=Line(ribbon,"",0,14,22,Gold);
        hint=Line(ribbon,"",0,-13,16,Paper);
        bar=Box(ribbon,-210,-31,420,4,Gold);
        bar.pivot=new Vector2(0,.5f);
    }

    static RectTransform Box(Transform parent,float x,float y,float w,float h,Color color)
    {
        var r=new GameObject("Panel",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
        r.SetParent(parent,false);
        r.anchoredPosition=new Vector2(x,y);
        r.sizeDelta=new Vector2(w,h);
        r.GetComponent<Image>().color=color;
        return r;
    }

    Text Line(Transform parent,string value,float x,float y,int size,Color color)
    {
        var t=new GameObject("Caption",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
        t.transform.SetParent(parent,false);
        t.rectTransform.anchoredPosition=new Vector2(x,y);
        t.rectTransform.sizeDelta=new Vector2(400,40);
        t.font=font;
        t.color=color;
        t.fontSize=size;
        t.alignment=TextAnchor.MiddleCenter;
        t.horizontalOverflow=HorizontalWrapMode.Overflow;
        t.verticalOverflow=VerticalWrapMode.Overflow;
        t.raycastTarget=false;
        t.text=value;
        return t;
    }

    void Option(string name,float x,float y,Action action,string detail=null,int width=300)
    {
        int height=detail==null?54:164;
        var r=Box(modal,x,y,width,height,Slate);
        var b=r.gameObject.AddComponent<Button>();
        b.targetGraphic=r.GetComponent<Image>();
        var colors=b.colors;
        colors.highlightedColor=new Color(1.35f,1.8f,1.7f);
        colors.pressedColor=Mint;
        b.colors=colors;
        b.onClick.AddListener(()=>{ if(Time.frameCount!=guardFrame) action(); });
        Box(r,0,height*.5f-1,width,2,Mint).GetComponent<Image>().raycastTarget=false;
        Line(r,name,0,detail==null?0:39,detail==null?20:26,Mint);
        if(detail!=null)
        {
            var body=Line(r,detail,0,-22,18,Paper);
            body.horizontalOverflow=HorizontalWrapMode.Wrap;
            body.rectTransform.sizeDelta=new Vector2(width-16,88);
        }
    }

    static string Clock(float seconds) => $"{(int)seconds/60:00}:{(int)seconds%60:00}";

    void Show(Page next)
    {
        if(next==Page.Path && data.pendingVisit) next=Page.Visit;
        page=next;
        guardFrame=Time.frameCount;
        Time.timeScale=Fighting?1:0;
        hud.enabled=Fighting;
        ribbon.gameObject.SetActive(Fighting);
        if(modal) { modal.gameObject.SetActive(false); Destroy(modal.gameObject); }
        EventSystem.current.SetSelectedGameObject(null);
        if(Fighting)
        {
            stage=(data.endless?$"无尽   {data.room}":$"{data.room:00}   /   {RunData.Last}")+"    "+RoomTitle+"   ·   "+(data.Boss?Region(data.Cycle):RunData.Places[data.encounter]);
            bar.gameObject.SetActive(boss && boss.Alive);
            lastHP=-1;
            UpdateBanner();
            return;
        }
        Cursor.lockState=CursorLockMode.None;
        Cursor.visible=true;
        if(next==Page.Title)
        {
            modal=Box(root,280,0,456,2200,Ink);
            Box(modal,-227,0,2,2200,Gold);
            Line(modal,"R E S O N A N T    F O R G E",0,254,16,Gold);
            Line(modal,"鸣  炉",0,177,72,Paper);
            Line(modal,"铸途   /   十二战重燃炉心",0,104,18,Ash);
            Option(story==null?"普通远征   /   12 战":$"普通远征   /   第 {story.room} 战",0,43,()=>SelectMode(false));
            Option(endlessSave==null?"无尽试炼":$"无尽试炼   /   第 {endlessSave.room} 战",0,-25,()=>SelectMode(true));
            Option("设置",-79,-93,()=>Settings(Page.Title),null,142);
            Option("退出",79,-93,()=>Application.Quit(),null,142);
            int wins=PlayerPrefs.GetInt(Key+"wins");
            Line(modal,$"远征通关  {wins}     /     无尽最高过关  {PlayerPrefs.GetInt(Key+"depth")}",0,-169,16,Gold);
            Line(modal,wins>0?"最快远征   "+Clock(PlayerPrefs.GetFloat(Key+"record")):"两种模式独立保存入场进度",0,-205,16,Ash);
            Line(modal,"左键连击   ·   Shift 闪避   ·   战后学技能",0,-254,15,Ash);
            return;
        }
        modal=Box(root,0,0,4000,2400,new Color32(5,14,19,197));
        Box(modal,0,0,1000,530,Ink);
        Box(modal,0,264,1000,3,Gold);
        if(next==Page.Settings || next==Page.Bind)
        {
            Controls(next==Page.Bind);
            return;
        }
        var record=next==Page.Confirm?saved:data;
        if(next==Page.Path) { Map(); return; }
        if(next==Page.Relics) { Collection(); return; }
        Line(modal,(record.endless?"无 尽 试 炼":"炉 心 远 征")+"     /     "+record.seed,0,214,16,Gold);
        if(next==Page.Visit) { Visit(); return; }
        if(next==Page.Confirm)
        {
            Line(modal,saved.pendingVisit?$"继续   ·   {RunData.Places[(int)saved.Node(saved.column,saved.lane)]}":saved.atMap?$"路线图    ·    已过 {saved.room} 战":$"第 {saved.room} 战    ·    {((saved.Cycle&1)==1?IceRooms:RunData.Rooms)[saved.Stage]}",0,117,35,Paper);
            Line(modal,saved.Loadout()+"     /     生命 "+Mathf.CeilToInt(saved.hp),0,52,20,Mint);
            Option("继续本局",0,-26,()=>Begin(true));
            Option("覆盖存档并重开",0,-99,()=>Begin(false));
            Option("返回",0,-172,()=>Show(Page.Title));
            return;
        }
        if(next==Page.Pause)
        {
            Line(modal,"战斗暂停",0,146,35,Paper);
            for(int i=0;i<2;i++)
            {
                int skill=Skill(i);
                Line(modal,Binding(i)+"    "+data.Title(skill)+(skill>=0?"    /    "+data.Runes(skill):""),0,78-i*43,15,Mint);
            }
            Option("继续战斗",0,-39,()=>Show(Page.Battle));
            Option("设置与改键",-165,-113,()=>Settings(Page.Pause));
            Option("返回标题",165,-113,Title);
            Line(modal,"返回标题后从本战入场状态继续",0,-191,16,Ash);
            return;
        }
        if(next==Page.Loadout) { Armory(); return; }
        if(next==Page.Reward)
        {
            Line(modal,data.known==0?"挑选第一项技能":"选择一份战利品",0,150,34,Paper);
            Line(modal,$"第 {data.room} 战完成     /     炉币 +{Income}     /     生命恢复 {RecoveryHP}"+(data.elite?"     /     精英增伤":""),0,94,17,Gold);
            for(int i=0;i<3;i++)
            {
                int index=i,id=choices[i],skill=RunData.Of(id);
                float x=(i-1)*313;
                Line(modal,id<0?"新技能":data.Title(skill)+(id>=64?"  /  可叠加":"  /  专属强化"),x,46,17,Gold);
                Option(RunData.Gift(id),x,-59,()=>Choose(index),RunData.Explain(id),292);
            }
            Line(modal,"三选一    ·    空槽自动装备    ·    在路线图上可随时换装",0,-192,17,Ash);
            return;
        }
        Line(modal,next==Page.Victory?"炉心复鸣":"余烬散尽",0,139,46,Paper);
        Line(modal,$"第 {data.room} 战     /     击败 {data.kills}     /     弹反 {data.parries}     /     {Clock(data.seconds)}",0,60,21,Gold);
        Line(modal,data.Loadout(),0,0,18,Mint);
        Option("再来一局",-165,-111,Restart);
        Option("返回标题",165,-111,Title);
        Line(modal,"鸣炉    ·    美术资源  KayKit  /  Kay Lousberg",0,-208,15,Ash);
    }

    void Adjust(bool audio)
    {
        if(audio)
        {
            AudioListener.volume=AudioListener.volume>.9f?0:Mathf.Min(1,AudioListener.volume+.2f);
            PlayerPrefs.SetFloat(Key+"audio",AudioListener.volume);
            arena.Sound("parry");
        }
        else
        {
            Sensitivity=Sensitivity>=1.6f?.6f:Sensitivity+.2f;
            PlayerPrefs.SetFloat(Key+"look",Sensitivity);
        }
        PlayerPrefs.Save();
        Show(Page.Settings);
    }

    bool fullScreen;
    void ApplyScreen(bool full)
    {
        fullScreen=full;
        if(full)
        {
            var desktop=Screen.currentResolution;
            Screen.SetResolution(desktop.width,desktop.height,FullScreenMode.FullScreenWindow);
        }
        else Screen.SetResolution(PlayerPrefs.GetInt(Key+"windowW",1280),
            PlayerPrefs.GetInt(Key+"windowH",720),FullScreenMode.Windowed);
    }
    void ToggleScreen()
    {
        if(!fullScreen)
        {
            PlayerPrefs.SetInt(Key+"windowW",Screen.width);
            PlayerPrefs.SetInt(Key+"windowH",Screen.height);
        }
        ApplyScreen(!fullScreen);
        PlayerPrefs.SetInt(Key+"fullscreen",fullScreen?1:0);
        PlayerPrefs.Save();
        Show(Page.Settings);
    }

    void Controls(bool binding)
    {
        if(binding)
        {
            Line(modal,"为槽位 "+(listening+1)+" 按下新按键",0,98,32,Paper);
            Line(modal,"字母、数字、空格、Ctrl、Alt、Tab、鼠标右键 / 中键 / 侧键",0,27,19,Mint);
            Line(modal,"移动、闪避和左键保留    ·    重复键自动互换    ·    Esc 取消",0,-25,17,Ash);
            Line(modal,bindingError,0,-95,20,Gold);
            return;
        }
        Line(modal,"设 置",0,189,33,Paper);
        Option("技能一    /    "+Binding(0),-165,96,()=>Listen(0));
        Option("技能二    /    "+Binding(1),165,96,()=>Listen(1));
        Option($"音量    {AudioListener.volume:P0}",-165,12,()=>Adjust(true));
        Option($"镜头速度    {Sensitivity:F1}",165,12,()=>Adjust(false));
        Option(fullScreen?"全屏    /    开":"全屏    /    关",0,-70,ToggleScreen);
        Option("恢复 Q  /  E",-165,-152,()=>{keys[0]=KeyCode.Q;keys[1]=KeyCode.E;SaveKeys();Show(Page.Settings);});
        Option("返回",165,-152,()=>Show(settingsFrom));
    }

    int armoryPage;
    void Armory()
    {
        Line(modal,"配置出战技能   /   "+(armoryPage+1)+" · 2",0,163,30,Paper);
        Line(modal,"点击槽位装备，重复装备可互换    /    "+data.Loadout(),0,114,16,Ash);
        for(int i=0;i<4;i++)
        {
            int skill=i+4*armoryPage;
            float y=57-i*65;
            bool owned=data.Learned(skill);
            Line(modal,data.Title(skill),-410,y,20,owned?Mint:Ash);
            var line=Line(modal,owned?data.Runes(skill):"尚未学习",-137,y,15,skill==picked?Gold:Ash);
            line.horizontalOverflow=HorizontalWrapMode.Wrap;
            line.rectTransform.sizeDelta=new Vector2(407,60);
            if(!owned) continue;
            for(int j=0;j<2;j++)
            {
                int slot=j;
                Option((Skill(j)==skill?"已装  ":"装入  ")+Binding(j),177+j*176,y,
                    ()=>{data.Assign(slot,skill); SaveRun(); Show(Page.Loadout);},null,160);
            }
        }
        Option(armoryPage==0?"下一页   ›":"‹   上一页",-153,-207,()=>{armoryPage=1-armoryPage;Show(Page.Loadout);},null,244);
        Option("返回路线图",153,-207,()=>Show(Page.Path),null,244);
    }

    void UpdateBanner()
    {
        int hp=boss && boss.Alive?Mathf.CeilToInt(boss.Health):0;
        bool alert=warning && warning.enabled;
        if(alert==danger && hp==lastHP) return;
        lastHP=hp;
        danger=alert;
        if(NeedsSeal)
        {
            hint.color=alert?Gold:Paper;
            banner.text=stage+(alert?(refuge?"   进入金圈":"   离开红圈"):"    "+sealedCount+" / 2");
            return;
        }
        banner.text=hp>0?Ruler(data.Cycle)+"   /   "+hp:stage;
        bar.gameObject.SetActive(hp>0);
        if(hp>0) bar.sizeDelta=new Vector2(420*boss.Health/boss.MaxHealth,4);
        hint.color=alert?(refuge?Gold:new Color(1,.48f,.25f)):Paper;
        hint.text=alert?(refuge?(perimeter?"外圈压制":Glacier?"暴风雪":"外墙熔潮")+"   ·   进入场地中央金圈":
            (Glacier?"霜爆":"熔火将至")+"   ·   迅速离开红圈"):
            hp>0?(Glacier?(enraged?"镜界   /   躲开交叉冰棱":"留意扇形齐射和冰棱"):
                (enraged?"狂热   /   注意援军":"侧闪冲锋，远离落点")):
            data.encounter==(int)Stop.Seal?"两枚炉印已点亮   ·   清除剩余敌人":NeedsWave?"第一波   /   清场后有援军":reinforced?"最后一波   /   肃清敌人":
            data.room==1?"按住左键连击，Shift 闪避，战后学习技能":"伤害 +"+data.Bonus+"%     /     "+data.Loadout();
    }
}
