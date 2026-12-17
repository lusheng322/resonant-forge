using System;
using System.Collections.Generic;

[Serializable]
internal sealed partial class RunData
{
    public const int Last=12;
    public int seed, room=1, kills, parries, heat, known;
    public bool[] runes=new bool[64];
    public int[] ranks=new int[24];
    public int coins, forge, ward, bonusGifts, relics;
    public static readonly string[] Relics={"风靴","双生齿轮","余烬匣","雷鸣鼓","旅商印","破晓石","归魂灯","逆焰镜"};
    public static readonly string[] Lore={
        "闪避冷却缩短至 0.8 秒","交替施放不同技能时\n前一技能冷却减 1 秒",
        "每战首次受致命伤时\n保留 1 生命并短暂无敌","普攻第三击召来落雷",
        "每战额外获得 12 炉币","每战首次施放技能时\n获得 20 护盾",
        "每战胜利额外回复 8 生命","护盾被打破时震退近敌"};
    public bool Holds(int index) => (relics & (1<<index))!=0;
    public int Treasure(int row)
    {
        int start=new Random(unchecked(seed^room*727^row*179)).Next(Relics.Length);
        for(int i=0;i<Relics.Length;i++)
        {
            int index=(start+i)%Relics.Length;
            if(!Holds(index)) return index;
        }
        return -1;
    }
    public bool atMap, pendingVisit;
    public int column, lane=1, encounter;
    public int[] trail=new int[9]{1,0,0,0,0,0,0,0,0};
    public int first=-1, second=-1;
    public bool elite, endless;
    public float hp=120, seconds;
    public int Stage => (room-1)%6+1;
    public int Cycle => (room-1)/6;
    public bool Boss => Stage==6;
    public int Bonus => forge*6+(heat<=5?heat*9:45+(heat-5)*3);
    public static readonly string[] Rooms={"","入炉前厅","风箱廊","淬火池","铸模间","封印台","地心熔炉"};
    public static readonly string[] Skills={"跳劈","剑气","旋风斩","弹反","连锁雷","霜阵","影袭","哨塔"};
    public static readonly string[] Basics={"跃向前方敌人\n造成近身重击","沿朝向发射剑气\n远距离削弱敌人","横扫周身敌人\n适合近身解围","迎向攻击瞬间格挡\n打断攻击并反伤","自动雷击附近敌人\n最多传导三人","原地布下冰霜领域\n连续脉冲控场","向前瞬移斩击\n伤害沿途敌人","部署自动哨塔\n连续攻击附近敌人"};
    public static readonly string[] Names={"流星","回锋","裂纹","坠星","风眼","铁壁","回鸣","燎原","震荡","星轨","汲火","余响","余震","破阵","流火","腾云","震雷","重整","扇刃","冰锋","逐电","烙印","涡流","碎刃","余旋","热浪","回春","从容","震退","返刃","金身","霹雳","分叉","轰鸣","静电","复击","引雷","残压","雷铠","天罚","霜域","冰牢","极寒","冰针","雪崩","霜甲","冰心","回流","疾驰","残影","焚径","归刀","破风","浮空","奔雷","连步","双生","速射","长明","爆矢","钩索","超载","联防","点燃"};
    public static readonly string[] Details={
        "追踪并穿透敌人\n继续索敌","穿透目标后\n折返巡铸者","命中后分裂\n覆盖后排","扩大范围\n命中附带眩晕","聚拢敌人\n末段击飞",
        "旋转期间减伤 45%\n抵抗重击打断","弹反成功时\n反击周围敌人","命中引爆\n波及周围敌人","变为钉地\n冲击波击飞敌人","变为可移动长旋\n再按技能键收招","成功弹反\n回复 6 点生命","成功弹反\n另一技能冷却减 2 秒",
        "落地后再震击一次",
        "落地将近敌推开",
        "落点留下燃烧区",
        "起跳时获得短暂无敌",
        "落地向最近三敌降雷",
        "落地获得 12 点护盾",
        "向两侧额外各发一道",
        "命中附加短暂眩晕",
        "命中时向邻敌传导雷电",
        "命中后留下燃烧区",
        "半径扩大至 4.8 米",
        "末段向四方发出剑气",
        "末段再震击周围敌人",
        "旋转结束留下燃烧区",
        "每次旋转命中回复 2 生命",
        "弹反窗口延长至 0.40 秒",
        "弹反成功推开周围敌人",
        "弹反时反射三道剑气",
        "成功后获得 1.2 秒无敌",
        "成功后向最近三敌降雷",
        "额外传导两个目标",
        "雷击造成范围爆炸",
        "雷击附带眩晕",
        "延迟再击首个目标",
        "首个目标脚下燃烧",
        "只命中一人时追加重击",
        "每命中一人获 4 护盾",
        "每第三次施放雷击全场",
        "领域半径扩大 1.6 米",
        "首次脉冲额外眩晕",
        "延长两次脉冲",
        "首尾向四方发射剑气",
        "末次脉冲击飞敌人",
        "领域内每次脉冲获 4 护盾",
        "站在领域内每次回复 2 生命",
        "每次脉冲向中心聚敌",
        "位移距离延长 2 米",
        "延迟重复路径伤害",
        "路径中点留下燃烧区",
        "终点向后发射剑气",
        "路径伤害宽度翻倍",
        "沿途击飞敌人",
        "终点落雷攻击三敌",
        "命中两敌返还一半冷却",
        "额外布置一座哨塔",
        "发射间隔缩短至 0.45 秒",
        "每座多发射三次",
        "命中触发小范围爆炸",
        "命中将敌人拉向哨塔",
        "哨塔消失时爆炸击飞",
        "每轮开火为玩家增加护盾",
        "首发在敌人脚下留下燃烧区"};
    static readonly int[] Owner={1,1,1,0,2,2,3,1,0,2,3,3,0,0,0,0,0,0,1,1,1,1,2,2,2,2,2,3,3,3,3,3,4,4,4,4,4,4,4,4,5,5,5,5,5,5,5,5,6,6,6,6,6,6,6,6,7,7,7,7,7,7,7,7};
    static readonly Mod[][] Gifts={
        new[]{Mod.Seek,Mod.Pierce,Mod.Relay}, new[]{Mod.Return,Mod.Pierce},new[]{Mod.Split},
        new[]{Mod.LeapArea,Mod.LeapStun},new[]{Mod.Pull,Mod.SpinLaunch},new[]{Mod.Armor},
        new[]{Mod.Counter,Mod.WideCounter},new[]{Mod.Blast},new[]{Mod.ShockLaunch,Mod.LeapArea},new[]{Mod.Swift},
        Array.Empty<Mod>(),Array.Empty<Mod>()};
    public bool Has(int id) => runes[id];
    public bool Learned(int skill) => skill>=0 && skill<Skills.Length && (known & (1<<skill))!=0;
    public bool Active(int skill) => Learned(skill) && (skill==first || skill==second);
    public int Slot(int index) => index==0?first:second;
    public void Assign(int index,int skill)
    {
        if(!Learned(skill) || index<0 || index>1) return;
        if(index==0) { if(second==skill) second=first; first=skill; }
        else { if(first==skill) first=second; second=skill; }
    }
    public bool Valid()
    {
        if(room<1 || (!endless && room>Last) || !(hp>0 && hp<=120) || heat<0 || heat>room ||
           relics<0 || relics>255 || known<0 || known>255 || ranks==null || ranks.Length!=24 || runes==null || runes.Length!=64 ||
           encounter<0 || encounter>4 || ward<0 || ward>60 || coins<0 || column<0 || column>8 || lane<0 || lane>2 || trail==null || trail.Length!=9 ||
           seconds<0 || float.IsNaN(seconds) || float.IsInfinity(seconds)) return false;
        if(pendingVisit && (!atMap || !Support(column) || trail[column]!=lane || !Linked(column-1,trail[column-1],lane))) return false;
        if(first!=-1 && !Learned(first) || second!=-1 && !Learned(second) || first>=0 && first==second) return false;
        long count=0;
        int learned=0;
        for(int i=0;i<8;i++) if(Learned(i)) learned++;
        for(int i=0;i<24;i++)
        {
            if(ranks[i]<0 || !Learned(i%8) && ranks[i]!=0) return false;
            count+=ranks[i];
        }
        if((first>=0?1:0)+(second>=0?1:0)!=Math.Min(2,learned)) return false;
        for(int i=0;i<Names.Length;i++) if(Has(i))
        {
            if(!Learned(Owner[i])) return false;
            count++;
        }
        return count+learned==room-1L+(atMap?1:0)+bonusGifts;
    }

    public static int Of(int id) => id<0?-1-id:id<64?Owner[id]:id%8;
    public static string Gift(int id) => id<0?Skills[Of(id)]:id<64?Names[id]:new[]{"迅捷","护持","震波"}[(id-64)/8];
    public static string Explain(int id) => id<0?Basics[Of(id)]:id<64?Details[id]:new[]{"缩短技能冷却，收益递减","施放时获得额外 4 点护盾","施放时对近敌追加 6 点伤害"}[(id-64)/8];

    public int[] Offer(int salt=0)
    {
        var rng=new Random(unchecked(seed ^ (room*7919) ^ (heat*397) ^ (salt*65537)));
        var fresh=new List<int>();
        var pool=new List<int>();
        var extra=new List<int>();
        for(int s=0;s<8;s++)
        {
            if(!Learned(s)) { fresh.Add(-1-s); continue; }
            for(int i=0;i<64;i++) if(Owner[i]==s && !Has(i)) pool.Add(i);
            for(int i=0;i<3;i++) extra.Add(64+i*8+s);
        }
        int Draw(List<int> deck)
        {
            int index=rng.Next(deck.Count);
            int id=deck[index];
            deck.RemoveAt(index);
            return id;
        }
        var result=new int[3];
        bool learn=fresh.Count>0 && rng.Next(4)==0;
        for(int i=0;i<3;i++)
            result[i]=known==0 || (i==2 && learn)?Draw(fresh):Draw(pool.Count>0?pool:extra);
        return result;
    }

    public void Take(int id)
    {
        int skill=Of(id);
        if(id<0)
        {
            known|=1<<skill;
            if(first<0) first=skill;
            else if(second<0) second=skill;
        }
        else if(id<64) runes[id]=true;
        else ranks[id-64]++;
    }
    public float Cooldown(int skill) => .55f+.45f/(1+.25f*ranks[skill]);
    public string Title(int skill) => skill<0?"空槽":skill==0 && Has(8)?"钉地":skill==2 && Has(9)?"长旋":Skills[skill];
    public string Runes(int skill)
    {
        var list=new List<string>();
        for(int i=0;i<Names.Length;i++) if(Has(i) && Owner[i]==skill) list.Add(Names[i]);
        for(int i=skill;i<24;i+=8) if(ranks[i]>0) list.Add(Gift(64+i)+ranks[i]);
        return list.Count==0?"基础":string.Join(" · ",list);
    }
    public void Equip(SkillBuild build)
    {
        build.Clear();
        if(Active(3)) build.Add(Mod.Counter);
        for(int i=0;i<Gifts.Length;i++)
            if(Has(i) && Active(Owner[i])) foreach(var mod in Gifts[i]) build.Add(mod);
        if(Active(0) && Has(8)) build.SetForm(0,Form.Spike);
        if(Active(2) && Has(9)) build.SetForm(2,Form.Channel);
    }
    public string Loadout() => Title(first)+"    /    "+Title(second);
}

internal enum Stop { Battle, Horde, Seal, Elite, Boss, Camp, Market, Cache, Event, Forge }

internal sealed partial class RunData
{
    public static readonly string[] Places={"巡逻","援军","炉印","精英","炉王","营地","商店","宝库","奇遇","锻炉"};
    public int Chapter => Cycle+(Boss && atMap?1:0);
    public bool Single(int col) => col==8 || col==0 && Chapter==0;
    public static bool Support(int col) => col==1 || col==4 || col==7;
    public Stop Node(int col,int row)
    {
        if(col==8) return Stop.Boss;
        if(col==0 && Chapter==0) return Stop.Battle;
        var rng=new Random(unchecked(seed+Chapter*98317+col*631));
        int index=(row+rng.Next(3))%3;
        if(Support(col))
        {
            if(index==0) return Stop.Camp;
            if(index==1) return col==4?Stop.Forge:Stop.Market;
            return rng.Next(2)==0?Stop.Cache:Stop.Event;
        }
        if(index==0) return Stop.Elite;
        if(index==1) return (col==3 || col==6)?Stop.Seal:Stop.Horde;
        return Stop.Battle;
    }

    public bool Linked(int col,int from,int to)
    {
        if(col<0 || col>=8 || from<0 || from>2 || to<0 || to>2) return false;
        if(Single(col)) return from==1;
        if(col==7) return to==1;
        if(from==to) return true;
        if(Math.Abs(from-to)>1) return false;
        // Alternate convergence and divergence. Adjacent paths never cross.
        int edge=Math.Min(from,to);
        int pattern=new Random(unchecked(seed^Chapter*473^edge*827^(col/2)*17)).Next(2);
        bool inward=pattern==col%2;
        return inward?to==1:from==1;
    }
    public bool Next(int row) => !pendingVisit && row>=0 && row<3 && (column==8 || Linked(column,lane,row));
    public int NextColumn => (column+1)%9;

    public void Move(int row)
    {
        if(!Next(row)) throw new InvalidOperationException("Disconnected route");
        column=NextColumn;
        if(column==0) Array.Clear(trail,0,9);
        lane=row;
        trail[column]=lane;
        if(Support(column)) { pendingVisit=true; return; }
        var stop=Node(column,row);
        encounter=(int)stop;
        elite=stop==Stop.Elite;
        room++;
        atMap=false;
    }
}
