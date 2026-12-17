using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed partial class ForgeDungeon
{
    GameObject foundry,glacier,forges;
    Transform snowfall;

    internal void Dress(bool cold,bool final)
    {
        if(!glacier) BuildRegions();
        foundry.SetActive(!cold);
        forges.SetActive(!cold);
        glacier.SetActive(cold);
        SetHall(cold);
        Camera.main.backgroundColor=cold?new Color32(75,113,174,255):new Color32(111,73,65,255);
        RenderSettings.ambientSkyColor=cold?new Color(.45f,.61f,.95f):new Color(.65f,.48f,.38f);
        RenderSettings.ambientEquatorColor=cold?new Color(.34f,.56f,.78f):new Color(.41f,.34f,.31f);
        paving.color=cold?new Color(.45f,.69f,.87f):new Color(.59f,.48f,.41f);
        RenderSettings.fog=cold;
        RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogColor=new Color(.44f,.68f,.86f);
        RenderSettings.fogStartDistance=14;
        RenderSettings.fogEndDistance=58;
        if(final) paving.color*=.81f;
    }
    void Update()
    {
        if(snowfall && snowfall.gameObject.activeInHierarchy)
            snowfall.localPosition=Vector3.down*Mathf.Repeat(Time.time*1.5f,8);
    }

    Mesh Spire()
    {
        var vertices=new List<Vector3>();
        var faces=new List<int>();
        for(int i=0;i<6;i++)
        {
            float a=i*Mathf.PI/3,b=(i+1)*Mathf.PI/3;
            Vector3 p=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a)),q=new Vector3(Mathf.Sin(b),0,Mathf.Cos(b));
            Vector3 r=p*.73f+Vector3.up*.68f,s=q*.73f+Vector3.up*.68f;
            vertices.AddRange(new[]{p,q,r,q,s,r,r,s,Vector3.up});
        }
        for(int i=0;i<vertices.Count;i++) faces.Add(i);
        var mesh=new Mesh{name="六棱冰柱"};
        mesh.SetVertices(vertices);
        mesh.SetTriangles(faces,0);
        mesh.RecalculateNormals();
        meshes.Add(mesh);
        return mesh;
    }

    void BuildRegions()
    {
        glacier=Root("霜镜庭院");
        forges=Root("赤铜炉城");
        Mesh Primitive(PrimitiveType type)
        {
            var obj=GameObject.CreatePrimitive(type);
            var mesh=obj.GetComponent<MeshFilter>().sharedMesh;
            obj.SetActive(false);
            Destroy(obj);
            return mesh;
        }
        var cube=Primitive(PrimitiveType.Cube);
        var drum=Primitive(PrimitiveType.Cylinder);
        var crystal=Spire();
        var steel=Resources.Load<Material>("ForgeMetal");
        var rng=new System.Random(9182);
        void AddMesh(Mesh mesh,Vector3 pos,Vector3 size,Quaternion rot)
        {
            batch.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(pos,rot,size)});
        }
        void Bake(Transform root,string title,Color color,float glow=0)
        {
            Surface(root,title,steel);
            var renderer=root.GetChild(root.childCount-1).GetComponent<MeshRenderer>();
            var properties=new MaterialPropertyBlock();
            properties.SetColor("_Color",color);
            properties.SetColor("_EmissionColor",color*glow);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.SetPropertyBlock(properties);
        }
        for(int layer=0;layer<3;layer++)
        {
            for(int j=0;j<42;j++)
            {
                var rot=Quaternion.Euler(0,j*360f/42+layer*4,0);
                float r=layer==0?37:layer==1?22:14;
                float w=layer==0?rng.Next(4,9):layer==1?rng.Next(2,5):.8f;
                float h=layer==0?rng.Next(12,29):layer==1?rng.Next(6,16):rng.Next(4,8);
                AddMesh(crystal,rot*new Vector3(0,-1,r),new Vector3(w,h,w),
                    rot*Quaternion.Euler(rng.Next(0,13),0,rng.Next(-13,14)));
            }
            Bake(glacier.transform,"冰峰 "+layer,layer==0?new Color(.52f,.7f,.93f):layer==1?
                new Color(.17f,.39f,.66f):new Color(.21f,.76f,.98f),layer==2?.28f:0);
        }
        for(int pass=0;pass<3;pass++)
        {
            for(int i=0;i<4;i++)
            {
                var rot=Quaternion.Euler(0,i*90,0);
                for(int k=-1;k<=1;k+=2)
                {
                    Vector3 p=rot*new Vector3(4*k,0,11.95f);
                    if(pass==0)
                    {
                        AddMesh(cube,p+Vector3.up*3.5f,new Vector3(1.1f,7,1.1f),rot);
                        AddMesh(cube,p+Vector3.up*6.65f,new Vector3(1.65f,.43f,1.65f),rot);
                        AddMesh(cube,p+rot*new Vector3(-1.92f*k,7.68f,0),new Vector3(4.8f,.72f,.91f),rot*Quaternion.Euler(0,0,-k*24));
                    }
                    else if(pass==1)
                    {
                        AddMesh(crystal,p+Vector3.up*6.9f,new Vector3(.76f,3,.76f),rot);
                        AddMesh(cube,p+rot*new Vector3(0,4.7f,-.57f),new Vector3(.18f,3.5f,.08f),rot);
                    }
                    else
                    {
                        for(int n=0;n<3;n++)
                        {
                            Vector3 foot=rot*new Vector3(k*(7.3f+.62f*n),.2f,10.91f);
                            AddMesh(crystal,foot,new Vector3(.58f,3+n*.95f,.68f),rot*Quaternion.Euler(2,0,-k*7));
                        }
                    }
                }
            }
            Bake(glacier.transform,"霜桥 "+pass,pass==0?new Color(.18f,.26f,.49f):new Color(.5f,.89f,1),pass==0?0:.32f);
        }

        for(int pass=0;pass<3;pass++)
        {
            for(int i=0;i<4;i++)
            for(int k=-1;k<=1;k+=2)
            {
                var rot=Quaternion.Euler(0,i*90,0);
                Vector3 p=rot*new Vector3(7*k,0,12.4f);
                if(pass==0)
                {
                    AddMesh(drum,p+Vector3.up*2.7f,new Vector3(2.65f,2.7f,2.65f),rot);
                    AddMesh(drum,p+Vector3.up*6.2f,new Vector3(1.55f,1.1f,1.55f),rot);
                    AddMesh(drum,p+rot*new Vector3(k*3,3.8f,0),new Vector3(1.1f,3,1.1f),rot*Quaternion.Euler(0,0,90));
                }
                else if(pass==1)
                {
                    for(int n=0;n<3;n++) AddMesh(drum,p+Vector3.up*(3+n*1.07f),new Vector3(2.85f,.16f,2.85f),rot);
                    AddMesh(drum,p+Vector3.up*7.3f,new Vector3(2,.2f,2),rot);
                }
                else
                {
                    for(int n=-2;n<=2;n++)
                    {
                        var turn=rot*Quaternion.Euler(0,n*21,0);
                        AddMesh(cube,p+turn*new Vector3(0,4.65f,-1.32f),new Vector3(.22f,.78f,.09f),turn);
                    }
                    AddMesh(drum,p+Vector3.up*6.92f,new Vector3(1.68f,.11f,1.68f),rot);
                }
            }
            Bake(forges.transform,"炼炉 "+pass,pass==0?new Color(.17f,.19f,.24f):pass==1?new Color(.69f,.31f,.12f):
                new Color(1,.28f,.035f),pass==2?.85f:0);
        }

        // Flush inlays stay below attack telegraphs and introduce no obstacles.
        for(int side=0;side<2;side++)
        {
            for(int i=0;i<(side==0?8:6);i++)
            {
                float angle=360f*i/(side==0?8:6);
                var turn=Quaternion.Euler(0,angle,0);
                AddMesh(cube,turn*new Vector3(0,.013f,8.2f),new Vector3(side==0?6.8f:9.5f,.012f,.092f),turn);
                if(side==1)
                {
                    AddMesh(cube,turn*new Vector3(0,.013f,4.2f),new Vector3(.056f,.012f,8.4f),turn);
                    for(int k=-1;k<=1;k+=2)
                        AddMesh(cube,turn*new Vector3(k*.76f,.013f,5.6f),new Vector3(.07f,.012f,2.1f),turn*Quaternion.Euler(0,k*45,0));
                }
            }
            Bake(side==0?forges.transform:glacier.transform,"地面镶嵌",side==0?new Color(.89f,.41f,.12f):new Color(.42f,.65f,.83f),side==0?.18f:.025f);
        }
        snowfall=Root("风雪").transform;
        snowfall.SetParent(glacier.transform,false);
        for(int i=0;i<440;i++)
        {
            var at=new Vector3(rng.Next(-150,150)*.1f,rng.Next(0,80)*.1f,rng.Next(-150,150)*.1f);
            for(int n=0;n<2;n++) AddMesh(cube,at+Vector3.up*(8*n),Vector3.one*.043f,Quaternion.identity);
        }
        Bake(snowfall,"霜雪",Color.white,.5f);
    }
}
