using System.IO;
using UnityEditor;
using UnityEngine;

// Builds Builds/GalaxyStrike.apk once when Builds/build.trigger exists (lets tools trigger a build in the open editor).
[InitializeOnLoad]
static class ApkAutoBuild
{
    const string Trigger = "Builds/build.trigger";

    static ApkAutoBuild() => EditorApplication.delayCall += () => { if (File.Exists(Trigger)) { File.Delete(Trigger); Build(); } };

    [MenuItem("Tools/Build APK")]
    static void Build()
    {
        EditorUserBuildSettings.buildAppBundle = false;
        // R8 minify ignored proguard-user.txt (GPGS keep rules) and Medium stripping can drop SDK reflection targets -> crash after splash.
        PlayerSettings.Android.minifyRelease = false;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path),
            locationPathName = "Builds/GalaxyStrike.apk",
            target = BuildTarget.Android,
        });
        File.WriteAllText("Builds/build.result", r.summary.result + " " + r.summary.totalErrors + " errors");
        Debug.Log("APK build: " + r.summary.result);
    }
}
