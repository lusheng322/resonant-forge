using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed partial class ForgeDungeon : MonoBehaviour
{
    private const string Folder = "Dungeon/";
    private const float WallWidth = 22.3f;
    private const float WallHeight = 2.7f;
    private const float WallCenter = 10.95f;
    private const float WallDepth = .4f;
    private const float TileSpan = 2.04f;

    private sealed class Module
    {
        internal readonly List<CombineInstance> Parts = new();
        internal Bounds Bounds;
    }

    private readonly Dictionary<string, Module> modules = new();
    private readonly List<CombineInstance> batch = new();
    private readonly List<Mesh> meshes = new();
    private Material stone;
    private Material paving;
    private GameObject firstHall, secondHall;
    internal bool SecondHallVisible => secondHall && secondHall.activeSelf && !firstHall.activeSelf;

    internal void Build(bool slice)
    {
        stone = Resources.Load<Material>(Folder + "DungeonStone");
        if (!stone) throw new InvalidOperationException("Missing KayKit dungeon atlas material.");
        paving = new Material(stone) { name = "Foundry paving", color = new Color(.66f, .71f, .78f) };

        var scenery = Root(slice ? "筛渣台 · 石厅" : "技能训练场 · 石砌庭院");
        var slab = Root("Walkable slab");
        var floor = slab.AddComponent<BoxCollider>();
        floor.center = new Vector3(0, -.12f, 0);
        floor.size = new Vector3(24, .24f, 24);

        Add("Floor", new Vector3(0, -.48f, 0), new Vector3(26.52f, .22f, 26.52f));
        for (int x = -6; x <= 6; x++)
        {
            for (int z = -6; z <= 6; z++)
            {
                bool worn = (Mathf.Abs(x) > 3 || Mathf.Abs(z) > 4) && (x * x + z * 3 + 24) % 7 == 0;
                string tile = z == 5 && Mathf.Abs(x) <= 1 ? "Grate" : worn ? "FloorWorn" : "Floor";
                Add(tile, new Vector3(x * TileSpan, -.22f, z * TileSpan),
                    new Vector3(TileSpan, .22f, TileSpan), (x - z) * 90f);
            }
        }
        Surface(scenery.transform, "KayKit 石地板", paving);

        for (int side = 0; side < 4; side++)
        {
            float yaw = side * 90f;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            var wall = Root("Foundry perimeter " + side);
            wall.transform.SetPositionAndRotation(rotation * new Vector3(0, WallHeight * .5f, WallCenter), rotation);
            wall.layer = ForgeOrbit.WallLayer;
            wall.AddComponent<BoxCollider>().size = new Vector3(WallWidth, WallHeight, WallDepth);

            const int segments = 7;
            float span = WallWidth / segments;
            for (int i = -3; i <= 3; i++)
            {
                bool doorway = slice && i == 0 && (side == 0 || side == 2);
                Vector3 position = rotation * new Vector3(i * span, 0, WallCenter);
                string module = doorway ? "Doorway" : (i + side) % 4 == 2 ? "WallCracked" : "Wall";
                Add(module, position, new Vector3(span, WallHeight, WallDepth), yaw);
            }
            Add("Pillar", rotation * new Vector3(11.18f, 0, 11.18f), new Vector3(.89f, 3.16f, .89f), yaw);
            Surface(scenery.transform, "KayKit 石墙 " + side);
        }

        if (slice)
        {
            firstHall = BuildHall("首战 · 入炉前厅", false);
            secondHall = BuildHall("次战 · 筛渣石厅", true);
            secondHall.SetActive(false);
        }
        else
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Add("Pillar", new Vector3(side * 6.1f, 0, 10.98f), new Vector3(1.10f, 3.30f, .62f));
                Add("Torch", new Vector3(side * 3.65f, 1.40f, 10.59f), new Vector3(.38f, .78f, .29f));
                AddTorchLight(scenery.transform, new Vector3(side * 3.65f, 2.10f, 10.12f));
            }
            Surface(scenery.transform, "KayKit 庭院柱与火把");
        }
    }

    // Distant foundries share three combined meshes and have no gameplay colliders.
    internal void BuildSkyline()
    {
        foundry=Root("外炉城");
        var parent=foundry.transform;
        Camera.main.backgroundColor=new Color32(86,112,137,255);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mesh=cube.GetComponent<MeshFilter>().sharedMesh;
        cube.SetActive(false);
        Destroy(cube);
        var rng=new System.Random(42);
        for(int layer=0;layer<3;layer++)
        {
            int count=layer==0?52:30;
            for(int i=0;i<count;i++)
            {
                var yaw=Quaternion.Euler(0,360f*i/count,0);
                float radius=layer==0?48:28;
                float height=layer==0?rng.Next(8,23):6+(i*37%8);
                void Block(float x,float y,float z,float w,float h,float d)
                {
                    batch.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(
                        yaw*new Vector3(x,y,z+radius),yaw,new Vector3(w,h,d))});
                }
                if(layer==2)
                {
                    for(int k=-1;k<=1;k++) Block(k*.75f,height-2.1f,-1.83f,.27f,1.5f,.1f);
                    Block(0,height+.28f,0,2.85f,.21f,2.85f);
                    continue;
                }
                float width=layer==0?5.5f:3.6f;
                Block(0,height/2,0,width,height,width);
                Block(0,height-.35f,0,width+.56f,.65f,width+.56f);
                Block(0,height+.85f,0,2.6f,1.8f,2.6f);
                Block(0,height+1.8f,0,3,.25f,3);
                if(layer==1) Block(2.9f,4,0,3,1.1f,1.5f);
            }
            Surface(parent,"铸塔 "+layer,Resources.Load<Material>("ForgeMetal"));
            var renderer=parent.GetChild(layer).GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_Color",layer==0?new Color32(75,96,116,255):new Color32(43,58,75,255));
            if(layer==2) tint.SetColor("_EmissionColor",new Color(1,.31f,.044f));
            renderer.SetPropertyBlock(tint);
        }
    }

    internal void SetHall(bool second)
    {
        firstHall.SetActive(!second);
        secondHall.SetActive(second);
    }

    internal void ShowSecondHall()
    {
        if (!firstHall || !secondHall) return;
        firstHall.SetActive(false);
        secondHall.SetActive(true);
    }

    private GameObject BuildHall(string name, bool second)
    {
        var hall = Root(name);
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * (second ? 8.75f : 5.3f);
            Add("Pillar", new Vector3(x, 0, 10.98f), new Vector3(1.15f, second ? 3.7f : 3.24f, .62f));
            Add(second ? "BannerBlue" : "BannerRed", new Vector3(x, .86f, 10.59f),
                new Vector3(1.08f, 1.58f, .11f), 180f);
            Add("Torch", new Vector3(side * 2.55f, 1.37f, 10.50f), new Vector3(.38f, .76f, .34f));
            Add("Barrel", new Vector3(side * 11.63f, 0, 10.3f), new Vector3(.68f, .78f, .62f), side * 24f);
            AddTorchLight(hall.transform, new Vector3(side * 2.55f, 2.10f, 10.03f));
        }
        Surface(hall.transform, name + " · KayKit 道具");
        return hall;
    }

    private static void AddTorchLight(Transform parent, Vector3 position)
    {
        var torch = new GameObject("Torch light").AddComponent<Light>();
        torch.transform.SetParent(parent, false);
        torch.transform.localPosition = position;
        torch.type = LightType.Point;
        torch.range = 4.6f;
        torch.color = new Color32(255, 156, 77, 255);
        torch.intensity = 1.15f;
        torch.shadows = LightShadows.None;
    }

    private GameObject Root(string name)
    {
        var root = new GameObject(name);
        root.transform.SetParent(transform, false);
        return root;
    }

    private void Add(string name, Vector3 bottom, Vector3 size, float yaw = 0f)
    {
        if (!modules.TryGetValue(name, out Module model))
        {
            var prefab = Resources.Load<GameObject>(Folder + name);
            if (!prefab) throw new InvalidOperationException($"Missing KayKit dungeon module {name}.");
            model = new Module();
            bool hasBounds = false;
            foreach (var filter in prefab.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                if (!mesh) continue;
                Matrix4x4 source = filter.transform.localToWorldMatrix;
                Bounds bounds = mesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f);
                    Vector3 point = source.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents, sign));
                    if (hasBounds) model.Bounds.Encapsulate(point);
                    else { model.Bounds = new Bounds(point, Vector3.zero); hasBounds = true; }
                }
                for (int part = 0; part < mesh.subMeshCount; part++)
                    model.Parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = part, transform = source });
            }
            if (!hasBounds || Mathf.Min(model.Bounds.size.x, model.Bounds.size.y, model.Bounds.size.z) < .0001f)
                throw new InvalidOperationException($"KayKit dungeon module {name} has no usable mesh bounds.");
            modules.Add(name, model);
        }

        Vector3 pivot = model.Bounds.center;
        pivot.y = model.Bounds.min.y;
        Vector3 scale = new(size.x / model.Bounds.size.x, size.y / model.Bounds.size.y, size.z / model.Bounds.size.z);
        Matrix4x4 placement = Matrix4x4.TRS(bottom, Quaternion.Euler(0, yaw, 0), scale) * Matrix4x4.Translate(-pivot);
        foreach (var part in model.Parts)
        {
            var instance = part;
            instance.transform = placement * part.transform;
            batch.Add(instance);
        }
    }

    private void Surface(Transform parent, string name, Material material = null)
    {
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.CombineMeshes(batch.ToArray());
        batch.Clear();
        meshes.Add(mesh);
        var surface = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        surface.transform.SetParent(parent, false);
        surface.GetComponent<MeshFilter>().sharedMesh = mesh;
        surface.GetComponent<MeshRenderer>().sharedMaterial = material ? material : stone;
    }

    private void OnDestroy()
    {
        foreach (Mesh mesh in meshes) Destroy(mesh);
        if (paving) Destroy(paving);
    }
}
