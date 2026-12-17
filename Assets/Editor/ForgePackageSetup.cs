using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

public static class ForgePackageSetup
{
    static AddAndRemoveRequest request;
    public static void Configure()
    {
        string[] unusedTemplatePackages = {
            "com.unity.2d.sprite", "com.unity.2d.tilemap", "com.unity.ai.navigation",
            "com.unity.analytics", "com.unity.collab-proxy", "com.unity.ide.rider",
            "com.unity.multiplayer.center", "com.unity.purchasing", "com.unity.timeline",
            "com.unity.xr.legacyinputhelpers"
        };
        request = Client.AddAndRemove(new[]{"com.unity.ugui@2.0.0"}, unusedTemplatePackages);
        EditorApplication.update += Poll;
    }
    static void Poll()
    {
        if (!request.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (request.Status == StatusCode.Failure) Debug.LogError(request.Error.message);
        EditorApplication.Exit(request.Status == StatusCode.Success ? 0 : 1);
    }
}
