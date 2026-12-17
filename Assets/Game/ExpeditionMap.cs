using System;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class Expedition
{
    static readonly Color Visited=new Color32(82,98,101,255);
    static Vector2 Position(int col,int row) => new Vector2((col-4)*108,19+(1-row)*101);

    void Connector(Vector2 start,Vector2 end,Color tint)
    {
        Vector2 middle=(start+end)*.5f, span=end-start;
        var r=Box(modal,middle.x,middle.y,span.magnitude,2.5f,tint);
        r.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(span.y,span.x)*Mathf.Rad2Deg);
        r.GetComponent<Image>().raycastTarget=false;
    }

    void Map()
    {
        int current=data.column==8?-1:data.column;
        int next=current+1;
        Line(modal,"第 "+(data.Chapter+1)+" 幕  ·  "+Region(data.Chapter)+"   /   "+(recent??"选择下一站"),0,213,21,Gold);
        Line(modal,$"生命  {Mathf.CeilToInt(data.hp)} / 120     ·     炉币  {data.coins}     ·     伤害 +{data.Bonus}%     ·     入场护盾  {data.ward}     ·     {data.Loadout()}",0,171,16,Paper);
        bool[,] reachable=new bool[9,3];
        for(int row=0;row<3;row++) reachable[next,row]=data.Next(row);
        for(int c=0;c<8;c++)
        for(int i=0;i<3;i++)
        for(int j=0;j<3;j++)
        {
            if(!data.Linked(c,i,j)) continue;
            if(reachable[c,i]) reachable[c+1,j]=true;
            bool done=c<current && data.trail[c]==i && data.trail[c+1]==j;
            bool live=c==current && data.lane==i;
            Connector(Position(c,i),Position(c+1,j),live?Mint:done?Gold:reachable[c,i]?Visited:Slate);
        }
        for(int c=0;c<9;c++)
        for(int i=0;i<3;i++)
        {
            if(data.Single(c) && i!=1) continue;
            Stop kind=data.Node(c,i);
            bool selected=c<=current && data.trail[c]==i;
            bool active=c==next && reachable[c,i];
            Vector2 p=Position(c,i);
            var frame=Box(modal,p.x,p.y,78,43,active?Mint:selected?Gold:reachable[c,i]?Visited:Slate);
            var face=Box(frame,0,0,active?72:76,active?37:41,active?new Color32(32,92,84,255):Ink);
            Color color=active?Paper:selected?Gold:!reachable[c,i]?Visited:kind==Stop.Elite || kind==Stop.Boss?
                new Color32(252,142,110,255):RunData.Support(c)?Mint:Ash;
            Line(face,kind==Stop.Boss && (data.Chapter&1)==1?"霜后":RunData.Places[(int)kind],0,1,active?19:16,color);
            if(c==current && selected) Line(frame,"所在",0,-33,13,Gold);
            if(!active) continue;
            int row=i;
            var button=face.gameObject.AddComponent<Button>();
            button.targetGraphic=face.GetComponent<Image>();
            var colors=button.colors;
            colors.highlightedColor=new Color(1.6f,1.5f,1.4f);
            button.colors=colors;
            button.onClick.AddListener(()=>{if(guardFrame!=Time.frameCount) Travel(row);});
        }
        string guide=RunData.Support(next)?"营地可休整，商店消费炉币，锻炉强化技能，宝库与奇遇提供额外收益":
            next==8?Ruler(data.Chapter)+"   /   半血召援，击败后进入下一幕或完成远征":
            "巡逻 · 清场      援军 · 两波      炉印 · 占点止援      精英 · 额外炉币和永久增伤";
        Line(modal,guide,0,-145,16,Ash);
        Option("配置出战技能",-288,-207,()=>{armoryPage=picked>=4?1:0;Show(Page.Loadout);},null,270);
        Option("遗物图鉴",0,-207,()=>Show(Page.Relics),null,240);
        Option("保存并返回标题",288,-207,Title,null,270);
    }

    void Collection()
    {
        Line(modal,"遗物    /    亮色为已获得",0,211,25,Gold);
        for(int i=0;i<8;i++)
        {
            bool held=data.Holds(i);
            var slot=Box(modal,i%2==0?-231:231,126-i/2*81,445,71,held?Slate:new Color32(22,38,44,255));
            Line(slot,RunData.Relics[i],-148,0,20,held?Gold:Ash);
            Line(slot,RunData.Lore[i],55,0,16,held?Mint:Ash);
        }
        Option("返回路线图",0,-206,()=>Show(Page.Path),null,240);
    }

    void Travel(int row)
    {
        if(page!=Page.Path || !data.Next(row)) return;
        data.Move(row);
        if(data.pendingVisit)
        {
            SaveRun();
            Show(Page.Visit);
            return;
        }
        Enter();
    }

    int ExtraGift()
    {
        int count=0;
        var rng=new System.Random(data.seed^data.room*353^data.lane);
        int result=64+data.first;
        if(data.first<0) result=64+data.second;
        for(int i=0;i<64;i++)
            if(data.Learned(RunData.Of(i)) && !data.Has(i) && rng.Next(++count)==0) result=i;
        return result;
    }
    void Visit()
    {
        int col=data.column, row=data.lane;
        var node=data.Node(col,row);
        Line(modal,RunData.Places[(int)node],0,150,33,Paper);
        Line(modal,$"生命  {Mathf.CeilToInt(data.hp)} / 120       炉币  {data.coins}       入场护盾  {data.ward}",0,93,18,Gold);
        int gift=ExtraGift();
        int relic=data.Treasure(row);
        void Collect() { data.relics|=1<<relic; }
        void Rune() {data.Take(gift);data.bonusGifts++;}
        void Rest(int amount) { data.hp=Mathf.Min(120,data.hp+amount); }
        void Guard() { data.ward=Math.Min(60,data.ward+10); }
        void Buy(int pos,string name,string note,int price,Action apply,bool enabled=true)
        {
            bool can=enabled && data.coins>=price;
            string label=price>0?name+" · "+price:name;
            if(!can)
            {
                var unavailable=Box(modal,pos*156,-25,288,164,Slate);
                Line(unavailable,label,0,28,21,Ash);
                Line(unavailable,enabled?"炉币不足":"条件不足",0,-23,18,Ash);
                return;
            }
            Option(label,pos*156,-25,()=>
            {
                if(page!=Page.Visit || !data.pendingVisit || data.column!=col || data.lane!=row) return;
                data.coins-=price;
                apply();
                recent=RunData.Places[(int)node]+"   ·   "+name;
                data.pendingVisit=false;
                SaveRun();
                Show(Page.Path);
            },note,288);
        }
        string desc=data.Title(RunData.Of(gift))+"  /  "+RunData.Explain(gift);
        switch(node)
        {
            case Stop.Camp:
                Buy(-1,"休整","恢复 42 点生命",0,()=>Rest(42));
                Buy(1,"磨刃","本局伤害 +6%",0,()=>data.forge++);
                break;
            case Stop.Market:
                if(relic>=0) Buy(-2,RunData.Relics[relic],RunData.Lore[relic],data.room==1?18:35,Collect);
                else Buy(-2,RunData.Gift(gift),desc,35,Rune);
                Buy(0,"淬甲","每战入场护盾 +10",15,Guard,data.ward<60);
                Buy(2,"出售废铁","获得 12 炉币",0,()=>data.coins+=12);
                break;
            case Stop.Cache:
                Buy(-2,"钱匣","获得 45 炉币",0,()=>data.coins+=45);
                Buy(0,RunData.Gift(gift),desc,0,Rune);
                if(relic>=0) Buy(2,RunData.Relics[relic],RunData.Lore[relic],0,Collect);
                else Buy(2,"磨刃","本局伤害 +6%",0,()=>data.forge++);
                break;
            case Stop.Forge:
                Buy(-1,RunData.Gift(gift),desc,0,Rune);
                Buy(1,"复合锻造","每战入场护盾 +10\n本局伤害 +6%",30,()=>{Guard();data.forge++;},data.ward<60);
                break;
            case Stop.Event:
                if(((data.seed+data.room)&1)==0)
                {
                    Buy(-1,"献火","消耗 18 点生命\n本局伤害 +12%",0,()=>{data.hp-=18;data.forge+=2;},data.hp>18);
                    Buy(1,"封存余烬","获得 22 炉币并恢复 10 生命",0,()=>{data.coins+=22;Rest(10);});
                }
                else
                {
                    Buy(-1,"救援匠人","恢复 30 生命并获得\n每战入场护盾 +10",15,()=>{Rest(30);Guard();},data.ward<60);
                    Buy(1,"搜集残片","本局伤害 +6%\n获得 10 炉币",0,()=>{data.forge++;data.coins+=10;});
                }
                break;
        }
        Line(modal,"路线已锁定   ·   选择一项后继续前进",0,-144,17,Ash);
        Option("保存并返回标题",0,-204,Title,null,260);
    }
}
