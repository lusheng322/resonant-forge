using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

internal static class ForgeArtImport
{
    private const string Folder = "Assets/Resources/ActionSample/";

    internal static void Prepare()
    {
        PrepareModel("KnightSample", "knight_texture", "Death_A", "Dodge_Forward", "Block", "Block_Attack", "Blocking",
            "1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Slice_Horizontal", "1H_Melee_Attack_Chop",
            "1H_Melee_Attack_Jump_Chop", "1H_Melee_Attack_Stab", "2H_Melee_Attack_Chop",
            "2H_Melee_Attack_Spin", "2H_Melee_Attack_Spinning", "Jump_Land");
        PrepareModel("Skeleton_Minion", "skeleton_texture", "1H_Melee_Attack_Chop", "Hit_A", "Hit_B",
            "Jump_Idle", "Lie_Pose", "Lie_StandUp", "Death_A");
        PrepareModel("Skeleton_Warrior", "skeleton_texture", "2H_Melee_Attack_Chop", "Hit_A", "Hit_B",
            "Jump_Idle", "Lie_Pose", "Lie_StandUp", "Death_B");
        PrepareGreatsword();
        PrepareDungeon();
        AssetDatabase.SaveAssets();
    }

    internal static void PrepareDungeon()
    {
        const string folder = "Assets/Resources/Dungeon/";
        const string material = folder + "DungeonStone.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(material)) return;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "dungeon_texture.png");
        if (!texture) throw new InvalidOperationException("Missing KayKit Dungeon 1.1 texture atlas.");
        var stone = new Material(Shader.Find("Standard")) { mainTexture = texture, color = new Color(.87f, .92f, .97f) };
        stone.SetFloat("_Glossiness", .13f);
        AssetDatabase.CreateAsset(stone, material);
        AssetDatabase.SaveAssets();
    }

    internal static void PrepareGreatsword()
    {
        const string bake = Folder + "SlamBake.fbx";
        const string destination = Folder + "Melee_2H_Slam.anim";
        if (AssetImporter.GetAtPath(bake) is ModelImporter importer)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
            var source = (AnimationClip)Array.Find(AssetDatabase.LoadAllAssetsAtPath(bake),
                asset => asset is AnimationClip && asset.name.Contains(ForgeArtActor.GreatswordSlam) &&
                    !asset.name.StartsWith("__preview__", StringComparison.Ordinal));
            if (!source || source.length < 2.8f)
                throw new InvalidOperationException("SlamBake.fbx is missing the full retargeted clip.");
            var extracted = new AnimationClip();
            EditorUtility.CopySerialized(source, extracted);
            extracted.name = ForgeArtActor.GreatswordSlam;
            var settings = AnimationUtility.GetAnimationClipSettings(extracted);
            settings.stopTime = source.length;
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(extracted, settings);
            AssetDatabase.CreateAsset(extracted, destination);
            AssetDatabase.SaveAssets();
            AssetDatabase.DeleteAsset(bake);
        }
        if (!AssetDatabase.LoadAssetAtPath<AnimationClip>(destination))
            throw new InvalidOperationException("Missing the baked knight slam animation.");
        const string palette = Folder + "GreatswordPalette.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(palette)) return;

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "greatsword_texture.png");
        var material = new Material(Shader.Find("Standard")) { mainTexture = texture };
        material.SetFloat("_Glossiness", .18f);
        AssetDatabase.CreateAsset(material, palette);
    }

    private static void PrepareModel(string name, string textureName, params string[] required)
    {
        string path = Folder + name + ".fbx";
        if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
            throw new System.InvalidOperationException("Missing FBX: " + path);
        if (importer.animationType != ModelImporterAnimationType.Generic ||
            importer.materialImportMode != ModelImporterMaterialImportMode.None || !importer.importAnimation)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = true;
            importer.SaveAndReimport();
        }

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + textureName + ".png");
        if (!texture) throw new System.InvalidOperationException("Missing texture: " + textureName);
        string palettePath = Folder + name + "Palette.mat";
        var palette = AssetDatabase.LoadAssetAtPath<Material>(palettePath);
        if (!palette)
        {
            Shader shader = Shader.Find("Standard");
            if (!shader) throw new System.InvalidOperationException("Standard shader unavailable");
            palette = new Material(shader) { mainTexture = texture };
            palette.SetFloat("_Glossiness", .18f);
            AssetDatabase.CreateAsset(palette, palettePath);
        }

        var clips = System.Array.FindAll(AssetDatabase.LoadAllAssetsAtPath(path),
            value => value is AnimationClip && !value.name.StartsWith("__preview__", System.StringComparison.Ordinal));
        var missing = new HashSet<string>(required) { "Idle", "Walking_A", "Running_A" };
        foreach (var clip in clips)
        {
            int start = clip.name.LastIndexOf('|') + 1;
            int end = clip.name.EndsWith("_Rig", StringComparison.Ordinal) ? clip.name.Length - 4 : clip.name.Length;
            missing.Remove(clip.name.Substring(start, end - start));
        }
        if (missing.Count > 0)
            throw new InvalidOperationException($"{name} is missing required clips: {string.Join(", ", missing)}");
        Debug.Log("ART IMPORT " + name + " clips=" + string.Join(", ", System.Array.ConvertAll(clips, clip => clip.name)));
    }
}

internal sealed class DungeonModelImport : AssetPostprocessor
{
    private void OnPreprocessModel()
    {
        if (!assetPath.StartsWith("Assets/Resources/Dungeon/", StringComparison.Ordinal)) return;
        var importer = (ModelImporter)assetImporter;
        importer.isReadable = true;
        importer.importAnimation = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
    }
}

