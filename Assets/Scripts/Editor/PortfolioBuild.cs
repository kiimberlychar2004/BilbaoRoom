// PortfolioBuild.cs
// Editor-only helper: adds the menu item  Bilbao > Build for Portfolio
// One click:
//   1. Takes a screenshot of the room (from the window corner, looking back toward the entry)
//      and saves it as  <portfolio>/assets/bilbao_room.jpg  - the cover image for the portfolio card.
//   2. Applies web-friendly settings (compression that GitHub Pages can serve, our page template).
//   3. Builds the room for WebGL straight into  <portfolio>/bilbao-room/
//
// <portfolio> = the kiimberlychar2004.github.io folder next to this project in source\repos.
// After building: commit + push the portfolio repo, and the room is playable on the website.

using System.IO;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;

public static class PortfolioBuild
{
    const string ScenePath = "Assets/Scenes/BilbaoRoom.unity";

    // The portfolio repo sits next to this project: source\repos\kiimberlychar2004.github.io
    static string PortfolioFolder =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "kiimberlychar2004.github.io"));
    static string BuildFolder   => Path.Combine(PortfolioFolder, "bilbao-room");
    static string ThumbnailPath => Path.Combine(PortfolioFolder, "assets", "bilbao_room.jpg");

    // Where the screenshot is taken from: standing by the window, looking back toward the entry
    // (like reference photo 1). Change these if you want a different shot.
    static readonly Vector3 ShotPosition = new Vector3(2.3f, 1.55f, 5.25f);
    static readonly Vector3 ShotLookAt   = new Vector3(0.9f, 1.05f, 1.8f);

    [MenuItem("Bilbao/Build for Portfolio")]
    public static void Build()
    {
        if (!Directory.Exists(PortfolioFolder))
        {
            EditorUtility.DisplayDialog("Portfolio folder not found",
                "Expected the portfolio repo at:\n" + PortfolioFolder, "OK");
            return;
        }

        // Make sure the room scene is the one open (asks to save other changes first).
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath);

        TakeThumbnail();
        ApplyWebSettings();

        // Start from an empty build folder so no old files are left behind.
        if (Directory.Exists(BuildFolder)) Directory.Delete(BuildFolder, true);

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = BuildFolder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);

        if (report.summary.result == BuildResult.Succeeded)
        {
            float mb = report.summary.totalSize / (1024f * 1024f);
            EditorUtility.DisplayDialog("Build finished",
                $"Bilbao Room was built into:\n{BuildFolder}\n\nSize: {mb:0.0} MB\n" +
                "Screenshot saved to assets/bilbao_room.jpg\n\nNext: commit + push the portfolio repo.", "OK");
            EditorUtility.RevealInFinder(BuildFolder);
        }
        else
        {
            EditorUtility.DisplayDialog("Build failed",
                "Result: " + report.summary.result + "\nSee the Console for the errors.", "OK");
        }
    }

    // Used by the automatic build on GitHub (.github/workflows/update-portfolio.yml), which runs Unity
    // with no window and nobody to click OK. Same web settings and page as the menu item, but it builds
    // into  Build/bilbao-room  inside this project (ignored by git); the workflow then copies that
    // folder into the portfolio repo. It skips the screenshot (there's no screen to render to there),
    // so the portfolio keeps its current cover image until you next use the menu item.
    public static void BuildForCI()
    {
        string output = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Build", "bilbao-room"));
        ApplyWebSettings();
        if (Directory.Exists(output)) Directory.Delete(output, true);

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });

        bool ok = report.summary.result == BuildResult.Succeeded;
        Debug.Log("Portfolio build " + (ok ? "succeeded: " + output : "FAILED: " + report.summary.result));
        // Tell GitHub whether it worked, so a failed build never replaces the live room.
        EditorApplication.Exit(ok ? 0 : 1);
    }

    // Renders the room from ShotPosition into a 1280x720 JPG.
    static void TakeThumbnail()
    {
        const int width = 1280, height = 720;

        // A temporary camera, hidden and never saved into the scene.
        GameObject go = new GameObject("ThumbnailCamera") { hideFlags = HideFlags.HideAndDontSave };
        Camera cam = go.AddComponent<Camera>();
        cam.transform.position = ShotPosition;
        cam.transform.LookAt(ShotLookAt);
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.05f;

        RenderTexture rt = new RenderTexture(width, height, 24) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render();

        // Copy the rendered image from the GPU into a texture we can save.
        RenderTexture.active = rt;
        Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        image.Apply();
        RenderTexture.active = null;

        File.WriteAllBytes(ThumbnailPath, image.EncodeToJPG(88));

        // Clean up the temporary objects.
        cam.targetTexture = null;
        rt.Release();
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(go);
    }

    static void ApplyWebSettings()
    {
        PlayerSettings.productName = "Bilbao Room";

        // GitHub Pages can't send the "this file is compressed" header Unity normally needs,
        // so Unity's own loader decompresses the files instead (decompression fallback).
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true; // repeat visits load faster

        // Our own page (Assets/WebGLTemplates/Portfolio): full-size canvas, loading bar, controls hint.
        PlayerSettings.WebGL.template = "PROJECT:Portfolio";

        MakeWebGraphicsLighter();
    }

    // The web build uses the "Balanced" quality level (Project Settings > Quality, WebGL column),
    // which uses this URP settings file. The editor uses "High Fidelity", so it isn't affected.
    const string WebPipelinePath = "Assets/Settings/URP-Balanced.asset";

    // Browsers are much slower than the editor: switch off the expensive extras for the web build.
    static void MakeWebGraphicsLighter()
    {
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(WebPipelinePath);
        if (urp == null)
        {
            Debug.LogWarning("Couldn't find " + WebPipelinePath + " - web graphics settings not changed.");
            return;
        }

        // SerializedObject edits the same fields you'd see in the Inspector.
        var settings = new SerializedObject(urp);
        settings.FindProperty("m_SupportsHDR").boolValue = false;          // not needed: no bloom/glow effects
        settings.FindProperty("m_MSAA").intValue = 1;                      // no anti-aliasing (costly in browsers)
        settings.FindProperty("m_SoftShadowsSupported").boolValue = false; // hard-edged sun shadows are much cheaper
        settings.FindProperty("m_ShadowDistance").floatValue = 12f;        // room is 5.5 m long; 50 m wasted detail
        settings.ApplyModifiedPropertiesWithoutUndo();

        // Turn off SSAO (soft contact shadows) - the single most expensive effect in the browser.
        SerializedProperty renderers = settings.FindProperty("m_RendererDataList");
        for (int i = 0; i < renderers.arraySize; i++)
        {
            var data = renderers.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableRendererData;
            if (data == null) continue;
            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
            {
                if (feature != null && feature.GetType().Name.Contains("AmbientOcclusion"))
                {
                    feature.SetActive(false);
                    EditorUtility.SetDirty(data);
                }
            }
        }

        EditorUtility.SetDirty(urp);
        AssetDatabase.SaveAssets();
    }
}
