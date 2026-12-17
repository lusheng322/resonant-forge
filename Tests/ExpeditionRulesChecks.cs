using System;
using System.Collections.Generic;

class ExpeditionRulesChecks
{
    static void Require(bool ok,string tag) { if(!ok) throw new Exception(tag); }
    static void Main()
    {
        int states=0, eligible=0, fresh=0;
        var kinds=new HashSet<Stop>();
        int[] owned=new int[8];
        for(int i=0;i<64;i++)
        {
            owned[RunData.Of(i)]++;
            Require(RunData.Explain(i).Length>0 && RunData.Gift(i).Length>0,"description");
        }
        foreach(int count in owned) Require(count==8,"rune count");
        for(int seed=0;seed<128;seed++)
        {
            var rng=new Random(seed);
            var data=new RunData{seed=seed,endless=true};
            for(int j=0;j<8;j++)
            {
                int item=data.Treasure(j%3);
                Require(item>=0 && !data.Holds(item),"distinct relic");
                data.relics |= 1<<item;
            }
            Require(data.Treasure(0)==-1,"relic exhaustion");
            for(int n=1;n<=256;n++)
            {
                Require(data.Valid() && data.Boss==(n%6==0),"battle save");
                int[] a=data.Offer(), b=data.Offer();
                Require(a.Length==3 && new HashSet<int>(a).Count==3,"three distinct rewards");
                int lessons=0;
                for(int i=0;i<3;i++)
                {
                    int skill=RunData.Of(a[i]);
                    Require(a[i]==b[i] && (a[i]<0)==!data.Learned(skill),"eligibility");
                    if(a[i]<0) lessons++;
                    if(a[i]>=0 && a[i]<64) Require(!data.Has(a[i]),"duplicate rune");
                }
                Require(n==1?lessons==3:lessons<=1,"new skill limit");
                if(n>1 && data.known!=255){eligible++; fresh+=lessons;}
                int pick=a[rng.Next(3)];
                data.Take(pick);
                data.atMap=true;
                Require(data.Valid(),"map save");
                int selected=RunData.Of(pick);
                data.Assign(rng.Next(2),selected);
                Require(data.Active(selected),"swap");
                var build=new SkillBuild();
                data.Equip(build);
                Require(build.Has(Mod.ShockLaunch)==(data.Active(0)&&data.Has(8)),"launch");
                Require(build.Has(Mod.Swift)==(data.Active(2)&&data.Has(9)),"channel");
                Require(build.Has(Mod.Counter)==data.Active(3),"counter");
                Require(build.Has(Mod.Split)==(data.Active(1)&&data.Has(2)),"split");
                if(data.NextColumn==0)
                {
                    for(int c=0;c<8;c++) for(int row=0;row<3;row++)
                        Require(data.Linked(c,row,0)||data.Linked(c,row,1)||data.Linked(c,row,2),"dead end");
                }
                int steps=0;
                while(data.atMap)
                {
                    var next=new List<int>();
                    for(int r=0;r<3;r++) if(data.Next(r)) next.Add(r);
                    Require(next.Count>0 && ++steps<=2,"route length");
                    int row=next[rng.Next(next.Count)];
                    kinds.Add(data.Node(data.NextColumn,row));
                    data.Move(row);
                    Require(data.Valid(),"node save");
                    if(RunData.Support(data.column))
                    {
                        Require(data.pendingVisit && !data.Next(0) && !data.Next(1) && !data.Next(2),"visit locked");
                        data.pendingVisit=false;
                        Require(data.Valid(),"visit resolved");
                    }
                }
                Require(data.room==n+1 && data.Boss==(data.column==8),"progress");
                states++;
            }
        }
        Require(kinds.Count==10,"all node types");
        Require(fresh*100/eligible>=21 && fresh*100/eligible<=29,"frequency");
        Require(!new RunData{first=1}.Valid() && !new RunData{room=2}.Valid(),"invalid save");
        Require(!new RunData{known=1,first=0,second=0,room=2}.Valid(),"duplicate slot");
        Console.WriteLine("PASS "+states+" transitions, "+kinds.Count+" node types, 64 runes. New skill offers "+fresh+"/"+eligible);
    }
}

