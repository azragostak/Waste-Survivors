using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildScript
{
    [MenuItem("Build/Windows Standalone Build Al (64-bit)")]
    public static void BuildWindows()
    {
        string[] scenes = new string[]
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/SampleScene.unity"
        };

        string projectDir = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string outputDir = Path.Combine(projectDir, "Builds", "Windows");
        if (!Directory.Exists(outputDir))
            Directory.CreateDirectory(outputDir);

        string outputPath = Path.Combine(outputDir, "DogaKoruyucusu.exe");

        Debug.Log($"[BuildScript] Hedef: {outputPath}");
        Debug.Log($"[BuildScript] Sahneler: {string.Join(", ", scenes)}");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        if (summary.result == BuildResult.Succeeded)
        {
            string successMsg = $"[BuildScript] BUILD BAŞARILI! Boyut: {summary.totalSize / (1024 * 1024):F1} MB, Süre: {summary.totalTime.TotalSeconds:F1} sn";
            Debug.Log(successMsg);

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(0);
            }
            else
            {
                EditorUtility.RevealInFinder(outputPath);
                EditorUtility.DisplayDialog("Build Başarılı", $"Oyun başarıyla derlendi!\n\nDosya: {outputPath}\nBoyut: {summary.totalSize / (1024 * 1024):F1} MB", "Tamam");
            }
        }
        else
        {
            string failMsg = $"[BuildScript] BUILD BAŞARISIZ! Hata sayısı: {summary.totalErrors}";
            Debug.LogError(failMsg);

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }
            else
            {
                EditorUtility.DisplayDialog("Build Başarısız", $"Build sırasında hata oluştu. Konsol loglarını kontrol ediniz.", "Kapat");
            }
        }
    }
}
