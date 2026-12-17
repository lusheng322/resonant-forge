using UnityEngine;
using UnityEngine.Rendering;

internal static class WavePresentation
{
    public static ForgeWave Blade(Vector3 position)
    {
        GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        blade.name = "离刃碎弧";
        Collider shape = blade.GetComponent<Collider>();
        shape.enabled = false;
        Object.Destroy(shape);
        blade.transform.position = position;
        blade.transform.localScale = new Vector3(.84f,.13f,.46f);
        Renderer renderer = blade.GetComponent<Renderer>();
        renderer.sharedMaterial = Resources.Load<Material>("ForgeMetal");
        var tint = new MaterialPropertyBlock();
        tint.SetColor("_Color", new Color(.27f,.93f,1f));
        renderer.SetPropertyBlock(tint);
        return blade.AddComponent<ForgeWave>();
    }

    public static void Burst(ForgeArena arena, Vector3 position, float radius)
    {
        GameObject halo = new GameObject("爆鸣冲击边缘");
        halo.transform.position = new Vector3(position.x, .24f, position.z);
        arena.TrackEffect(halo.transform);
        Ring(halo, radius, .095f, new Color(1f,.49f,.11f));
        Object.Destroy(halo, .14f);
    }

    public static void Ring(GameObject obj, float radius, float width, Color color)
    {
        var line = obj.AddComponent<LineRenderer>();
        line.sharedMaterial = Resources.Load<Material>("ForgeMetal");
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", color);
        line.SetPropertyBlock(block);
        line.generateLightingData = true;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.useWorldSpace = false;
        line.loop = true;
        line.widthMultiplier = width;
        line.positionCount = 48;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = 2f * Mathf.PI * i / line.positionCount;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle)*radius, 0, Mathf.Sin(angle)*radius));
        }
    }
}
