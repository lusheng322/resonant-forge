using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ForgeBuild
{
    [MenuItem("鸣炉/构建炉心远征")]
    public static void Expedition()
    {
        ForgeArtImport.Prepare();
        Milestone("Expedition","Resonance",false);
    }

    [MenuItem("鸣炉/构建技能训练场")]
    public static void SkillLab()
    {
        ForgeArtImport.Prepare();
        Milestone("SkillLabParry","SkillLab",true);
    }

    [MenuItem("鸣炉/构建瞬影贯地样片")]
    public static void ShadowLab()
    {
        ForgeArtImport.Prepare();
        Milestone("ShadowLab","ForgeArt",true);
    }

    [MenuItem("鸣炉/构建实际素材动作样片")]
    public static void ArtLab()
    {
        ForgeArtImport.Prepare();
        Milestone("ArtLab","ForgeArt",true);
    }

    [MenuItem("鸣炉/构建落砧动作训练场")]
    public static void PressLab() => Milestone("PressLab","ResonantForge",true);

    [MenuItem("鸣炉/构建按键落砧训练场")]
    public static void ExecutionLab() => Milestone("ExecutionLab","ResonantForge",true);

    [MenuItem("鸣炉/构建筛渣台双战切片")]
    public static void SlagSlice()
    {
        ForgeArtImport.Prepare();
        Milestone("SlagSliceDungeon", "SlagSlice", false);
    }

    static void Milestone(string folder,string executable,bool overhead)
    {
        string output="Builds/"+folder;
        Directory.CreateDirectory(output);
        var result=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/Foundry.unity"},output+"/"+executable+".exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
        if(result.summary.result!=BuildResult.Succeeded) throw new Exception(result.summary.result.ToString());
        if(overhead) File.WriteAllText(output+"/Overhead.cmd","@echo off\r\nstart \"\" \"%~dp0"+executable+".exe\" -overhead\r\n");
    }

    [MenuItem("鸣炉/构建第三人称对照灰盒")]
    public static void Graybox()
    {
        Directory.CreateDirectory("Builds/Graybox");
        var result=BuildPipeline.BuildPlayer(new[]{"Assets/Scenes/Foundry.unity"},"Builds/Graybox/ResonantForge.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
        if(result.summary.result!=BuildResult.Succeeded) throw new Exception(result.summary.result.ToString());
        File.WriteAllText("Builds/Graybox/Overhead.cmd","@echo off\r\nstart \"\" \"%~dp0ResonantForge.exe\" -overhead\r\n");
    }

    [MenuItem("鸣炉/生成训练场并构建 Windows")]
    public static void Windows()
    {
        const string path="Assets/Scenes/Foundry.unity";
        const string materialPath="Assets/Resources/ForgeMetal.mat";
        if (!AssetDatabase.LoadAssetAtPath<Material>(materialPath))
        {
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Game/ForgeMetal.shader");
            AssetDatabase.CreateAsset(new Material(shader),materialPath);
        }
        Directory.CreateDirectory("Assets/Scenes");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var root=new GameObject("鸣炉 · 筛渣台");
        var arena=Type.GetType("ForgeArena, Forge.Runtime",true);
        root.AddComponent(arena);
        EditorSceneManager.SaveScene(scene,path);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(path,true)};
        PlayerSettings.productName="Resonant Forge";
        PlayerSettings.companyName="Forge Workshop";
        PlayerSettings.defaultScreenWidth=1280;
        PlayerSettings.defaultScreenHeight=720;
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.runInBackground=true;
        PlayerSettings.SplashScreen.show=false;
        AssetDatabase.SaveAssets();
        var report=BuildPipeline.BuildPlayer(new[]{path},"Builds/ForgeLab/ResonantForge.exe",BuildTarget.StandaloneWindows64,BuildOptions.None);
        if(report.summary.result!=BuildResult.Succeeded) throw new Exception(report.summary.result.ToString());
        Debug.Log("FORGE BUILD OK "+report.summary.totalSize);
    }
}

