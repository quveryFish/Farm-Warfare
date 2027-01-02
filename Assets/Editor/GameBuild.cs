using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Rendering;
using UnityEngine;

// Збірка гри, стиснута й без зайвого. Звичайне File > Build так сильно не стискає.
public static class GameBuild
{
    private const string Folder = "Builds/Windows";

    [MenuItem("Farm Warfare/Build for Windows")]
    public static void Windows()
    {
        // Стара збірка лишає файли, яких нова вже не має
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = Folder + "/FarmWarfare.exe",
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.CompressWithLz4HC
        });
        if (report.summary.result != BuildResult.Succeeded) return;

        foreach (string debug in Directory.GetDirectories(Folder, "*_DoNotShip")) Directory.Delete(debug, true);
        long size = new DirectoryInfo(Folder).GetFiles("*", SearchOption.AllDirectories).Sum(file => file.Length);
        Debug.Log("Windows build: " + size / (1024 * 1024) + " MB in " + Folder);
    }
}

// Пакет нейромереж потрібен лише помічникові в редакторі, але його шейдери лежать у Resources і йдуть у кожну збірку
public class StripInference : IPreprocessComputeShaders, IPreprocessShaders
{
    private const string Package = "Packages/com.unity.ai.inference";

    public int callbackOrder => 0;

    public void OnProcessComputeShader(ComputeShader shader, string kernel, IList<ShaderCompilerData> data)
    {
        if (AssetDatabase.GetAssetPath(shader).StartsWith(Package)) data.Clear();
    }

    public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
    {
        if (AssetDatabase.GetAssetPath(shader).StartsWith(Package)) data.Clear();
    }
}

// DirectML потрібен для нейромереж на відеокарті. Гра їх не має, а без файлу Unity працює далі
public class StripDirectML : IPostprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneWindows64) return;
        string file = Path.Combine(Path.GetDirectoryName(report.summary.outputPath), "DirectML.dll");
        if (File.Exists(file)) File.Delete(file);
    }
}
