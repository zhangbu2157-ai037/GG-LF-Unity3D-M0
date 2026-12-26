using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 由 Build.ps1 复制到独立工程的 Editor 目录，在副本内配置 Windows Player。
public static class WindowsBuild
{
    public static void Build()
    {
        const string scene = "Assets/Scenes/Main.unity";
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(scene))
            throw new FileNotFoundException(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scene, true) };
        PlayerSettings.productName = "草坪碎片";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.forceSingleInstance = true;
        PlayerSettings.SplashScreen.show = false;

        // 运行时按名称创建的材质不会自动出现在场景依赖中。
        var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
        var included = settings.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in new[] { "Standard", "Unlit/Color", "Unlit/Transparent", "Sprites/Default" })
        {
            var shader = Shader.Find(name);
            if (!shader) throw new InvalidOperationException(name);
            bool found = false;
            for (int i = 0; i < included.arraySize; i++)
                found |= included.GetArrayElementAtIndex(i).objectReferenceValue == shader;
            if (found) continue;
            int n = included.arraySize++;
            included.GetArrayElementAtIndex(n).objectReferenceValue = shader;
        }
        settings.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        var destination = Path.GetFullPath("Output/Game/LawnFragments.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        var report = BuildPipeline.BuildPlayer(new[] { scene }, destination,
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException(report.summary.result.ToString());
        Debug.Log("Player built: " + destination);
    }
}
