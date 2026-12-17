using UnityEngine;

public sealed partial class Expedition
{
    bool Glacier => (data.Cycle&1)==1;
    static string Region(int chapter) => (chapter&1)==0?"赤铜炉城":"霜镜庭院";
    static string Ruler(int chapter) => (chapter&1)==0?"守炉之王":"霜镜女皇";
    static readonly string[] IceRooms={"","风雪门","白晶桥","冰湖祭台","镜廊","长夜殿","星霜王庭"};
    string RoomTitle => (Glacier?IceRooms:RunData.Rooms)[data.Stage];

    Vector3 lastPlayerPosition,velocity;
    internal Vector3 Forecast(float seconds)
    {
        var p=Hero.transform.position;
        var straight=p+velocity*seconds;
        // Estimate a curved path only when movement is predominantly tangential.
        float radius=p.magnitude;
        if(radius>3 && velocity.sqrMagnitude>6)
        {
            float angular=Vector3.Cross(p,velocity).y/(radius*radius);
            float alignment=Mathf.Abs(Vector3.Dot(p.normalized,velocity.normalized));
            float blend=Mathf.Clamp01(1-alignment*2.5f);
            var arc=Quaternion.Euler(0,angular*seconds*Mathf.Rad2Deg,0)*p;
            straight=Vector3.Lerp(straight,arc,blend);
        }
        return Fighter.Confine(straight);
    }

    Foe Formation(int i,int count,bool reinforcements)
    {
        if(data.Boss) return Glacier?Foe.Oracle:Foe.King;
        if(data.room==1) return Foe.Scout;
        if(reinforcements)
        {
            if(i==0) return data.Stage%2==0?Foe.Runner:Foe.Lantern;
            if(i==count-1 && data.Cycle>0) return Foe.Seer;
            return i==1 && data.Stage>=4?Foe.Heavy:Foe.Scout;
        }
        if(i==0) return data.Stage>=4 || data.elite?Foe.Heavy:Foe.Scout;
        if(i==1) return data.Stage switch {
            1=>Foe.Seer, 2=>Foe.Lantern, 3=>Foe.Runner, 4=>Foe.Seer, _=>Foe.Weaver
        };
        if(i==2 && data.room>=4) return data.Stage==4?Foe.Runner:Foe.Lantern;
        if(i==3 && data.Stage>=5) return Foe.Seer;
        if(i==count-1 && data.elite && data.Stage!=5) return Foe.Weaver;
        return Foe.Scout;
    }

    Enemy Deploy(Vector3 position,Foe role,int index)
    {
        bool final=role==Foe.King || role==Foe.Oracle;
        var enemy=arena.SpawnLabEnemy(position,final || role==Foe.Heavy);
        float factor=role switch {
            Foe.Weaver=>1.16f, Foe.Runner=>1.42f, Foe.Seer=>1.15f, _=>1f
        };
        enemy.Tune(final?4.65f+data.Cycle*2.45f:Vitality*factor,Force,final,Power);
        if(final || data.elite || role==Foe.Heavy) enemy.Armor(final);
        enemy.Specialize(arena,role,role==Foe.King?.65f:final?1.1f:.48f+.46f*index);
        return enemy;
    }
}
