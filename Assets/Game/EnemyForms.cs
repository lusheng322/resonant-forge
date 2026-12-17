using UnityEngine;

public sealed partial class Enemy
{
    static void Glow(Renderer r,Color c)
    {
        var props=new MaterialPropertyBlock();
        props.SetColor("_Color",c);
        props.SetColor("_EmissionColor",c*.68f);
        r.SetPropertyBlock(props);
    }
    LineRenderer Trace(Color color,float width)
    {
        var line=new GameObject("敌方术式").AddComponent<LineRenderer>();
        line.transform.SetParent(transform,false);
        line.sharedMaterial=eye.sharedMaterial;
        line.widthMultiplier=width;
        line.numCornerVertices=2;
        Glow(line,color);
        return line;
    }
    LineRenderer Mark(Color c,float width)
    {
        if(shown==tell.Count) tell.Add(Trace(c,width));
        var l=tell[shown++];
        Glow(l,c);
        l.widthMultiplier=width;
        l.enabled=true;
        l.loop=false;
        l.alignment=LineAlignment.View;
        return l;
    }
    void HideMarks()
    {
        for(int i=0;i<shown;i++) tell[i].enabled=false;
        shown=0;
    }
    void Path(Vector3 a,Vector3 b,Color c,float width)
    {
        var l=Mark(c,width);
        l.positionCount=2;
        l.SetPosition(0,a+Vector3.up*.13f);
        l.SetPosition(1,b+Vector3.up*.13f);
    }
    void Flash(Vector3 a,Vector3 b,Color c)
    {
        var line=Trace(c,.46f);
        line.positionCount=2;
        line.SetPosition(0,a+Vector3.up*.38f);
        line.SetPosition(1,b+Vector3.up*.38f);
        Destroy(line.gameObject,.24f);
    }
    void Band(Vector3 a,Vector3 b,float radius,Color color)
    {
        Vector3 side=Vector3.Cross(Vector3.up,(b-a).normalized)*radius;
        Path(a+side,b+side,color,.085f);
        Path(a-side,b-side,color,.085f);
        if(Role==Foe.Oracle)
        {
            Path(a,b,new Color(.14f,.07f,.72f),.42f);
            var stripe=tell[shown-1];
            stripe.alignment=LineAlignment.TransformZ;
            stripe.transform.rotation=Quaternion.Euler(90,0,0);
        }
        else Path(a,b,color,.032f);
    }
    void Circle(Vector3 p,float radius,Color color)
    {
        var l=Mark(color,.105f);
        l.loop=true;
        l.positionCount=40;
        for(int i=0;i<40;i++)
        {
            float angle=i*Mathf.PI/20;
            l.SetPosition(i,p+new Vector3(Mathf.Cos(angle)*radius,.11f,Mathf.Sin(angle)*radius));
        }
    }

    void CreateRegalia()
    {
        var metal=new Color(.11f,.14f,.25f);
        var gold=new Color(.84f,.48f,.17f);
        var frost=new Color(.61f,.86f,1);
        customBody=Role!=Foe.Runner && Role!=Foe.King;
        if(customBody && art) art.gameObject.SetActive(false);
        mantle=new GameObject(RoleName).transform;
        mantle.SetParent(pose,false);
        void Piece(PrimitiveType type,Vector3 position,Vector3 size,Vector3 angles,Color shade,bool lit=false)
        {
            var r=Part(mantle,"饰件",type,position,size,shade);
            r.transform.localRotation=Quaternion.Euler(angles);
            if(lit) Glow(r,shade);
        }
        void Gem(Vector3 center,float size,Color c)
        {
            Piece(PrimitiveType.Cube,center,Vector3.one*size,new Vector3(35,0,45),c,true);
        }
        void Disk(float y,float w,float h,Color c)
        {
            Piece(PrimitiveType.Cylinder,Vector3.up*y,new Vector3(w,h*.5f,w),Vector3.zero,c);
        }
        if(!customBody)
        {
            if(Wide)
            {
                Disk(1.68f,1.08f,.14f,gold);
                for(int i=0;i<8;i++)
                {
                    float angle=i*45;
                    var v=Quaternion.Euler(0,angle,0)*Vector3.forward;
                    Piece(PrimitiveType.Cube,Vector3.up*1.91f+v*.48f,new Vector3(.12f,.46f,.13f),new Vector3(16,angle,0),gold);
                    Gem(Vector3.up*2.15f+v*.55f,.125f,Accent);
                }
            }
            else
            {
                for(int s=-1;s<=1;s+=2)
                    Piece(PrimitiveType.Cube,new Vector3(s*.29f,1.64f,-.16f),new Vector3(.15f,.25f,.87f),new Vector3(33,0,s*20),Accent,true);
                Piece(PrimitiveType.Cube,new Vector3(0,1.11f,-.29f),new Vector3(.83f,.88f,.12f),new Vector3(13,0,0),new Color(.85f,.08f,.04f));
            }
            return;
        }
        if(Role==Foe.Lantern || Role==Foe.Weaver)
        {
            Piece(PrimitiveType.Sphere,Vector3.up*1.09f,new Vector3(1.02f,.93f,.84f),Vector3.zero,metal);
            Disk(1.54f,.69f,.13f,gold);
            Disk(.67f,.64f,.14f,gold);
            Gem(new Vector3(0,1.1f,.4f),.36f,Accent);
            for(int s=-1;s<=1;s+=2)
            {
                for(int k=0;k<3;k++)
                    Piece(PrimitiveType.Cube,new Vector3(s*(.59f+.17f*k),1.08f+.12f*k,0),
                        new Vector3(.15f,.91f-.12f*k,.25f),new Vector3(0,0,-s*(Role==Foe.Weaver?10:37)),k==2?Accent:gold,k==2);
                if(Role==Foe.Weaver)
                {
                    Gem(new Vector3(s*.65f,1.85f,0),.22f,Accent);
                    Piece(PrimitiveType.Cube,new Vector3(0,1.89f,0),new Vector3(s==1?.2f:.62f,s==1?.62f:.2f,.17f),Vector3.zero,Accent,true);
                }
            }
            return;
        }

        bool queen=Role==Foe.Oracle;
        Color cloak=queen?new Color(.17f,.42f,.76f):new Color(.38f,.12f,.55f);
        Disk(.48f,1.03f,.26f,cloak);
        Disk(.66f,.91f,.14f,queen?frost:gold);
        Disk(.93f,.74f,.5f,cloak);
        Disk(1.25f,.94f,.19f,metal);
        Piece(PrimitiveType.Sphere,Vector3.up*1.57f,Vector3.one*.72f,Vector3.zero,metal);
        for(int s=-1;s<=1;s+=2)
        {
            Gem(new Vector3(s*.13f,1.59f,.32f),.12f,Accent);
            Piece(PrimitiveType.Cube,new Vector3(s*.49f,1.09f,.17f),new Vector3(.28f,.64f,.34f),new Vector3(-35,0,s*17),cloak);
            Gem(new Vector3(s*.61f,1.03f,.48f),.21f,Accent);
            if(queen)
                for(int j=0;j<4;j++)
                {
                    var center=new Vector3(s*(.68f+.22f*j),1.33f+.14f*j,-.41f);
                    Piece(PrimitiveType.Cube,center,new Vector3(.18f,1.38f-.21f*j,.17f),new Vector3(0,0,-s*28),frost);
                    Gem(center+new Vector3(s*.18f,.52f-.07f*j,0),.16f,Accent);
                }
        }
        Disk(1.86f,queen?.85f:1.33f,.1f,queen?frost:gold);
        if(queen)
        {
            for(int j=-2;j<=2;j++)
                Piece(PrimitiveType.Cube,new Vector3(j*.16f,2.05f,.23f),new Vector3(.12f,.63f-.13f*Mathf.Abs(j),.16f),
                    new Vector3(0,0,-j*10),Accent,true);
        }
        else
        {
            Disk(2,.71f,.2f,cloak);
            Disk(2.16f,.43f,.15f,cloak);
            Gem(Vector3.up*2.32f,.17f,Accent);
        }
    }

    void FloatBody()
    {
        float bob=Mathf.Sin(motionTime*3.5f)*.085f;
        if(Casting) bob+=.16f*Mathf.Clamp01(1-remaining/windup);
        mantle.localPosition=Vector3.up*bob;
        mantle.localRotation=Quaternion.Euler(Controlled?-23:moving?9:0,0,Controlled?11:0);
        mantle.localScale=Vector3.one*(flashTime>0?.91f:1);
    }
}
