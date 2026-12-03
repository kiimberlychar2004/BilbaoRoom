// PortfolioBuild.cs
// Editor-only helper: adds two menu items.
//
//   Bilbao > Build and Publish to Portfolio   (the one to use)
//       builds, re-exports the live 3D preview (PortfolioPreview.cs), then commits + pushes the portfolio repo,
//       so the website updates in one click.
//   Bilbao > Build for Portfolio
//       only builds; you commit + push the portfolio yourself.
//
// Building does:
//   1. Takes a screenshot of the room (from the window corner, looking back toward the entry)
//      and saves it as  <portfolio>/assets/bilbao_room.jpg  - the cover image for the portfolio card.
//   2. Applies web-friendly settings (compression that GitHub Pages can serve, our page template).
//   3. Builds the room for WebGL straight into  <portfolio>/bilbao-room/
//
// <portfolio> = the kiimberlychar2004.github.io folder next to this project in source\repos.
// Once the portfolio repo is pushed, GitHub Pages puts the new room on the website a minute later.

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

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
    static readonly Vector3 ShotPosition = new Vector3(2.3f + BlockoutBuilder.ExtraWidth, 1.55f, BlockoutBuilder.RoomLength - 0.25f);   // bed side of the widened room, by the window
    static readonly Vector3 ShotLookAt   = new Vector3(0.9f, 1.05f, 1.8f);

    [MenuItem("Bilbao/Build for Portfolio")]
    public static void Build()
    {
        BuildReport report = BuildIntoPortfolio();
        if (report == null) return;

        if (report.summary.result == BuildResult.Succeeded)
        {
            float mb = report.summary.totalSize / (1024f * 1024f);
            EditorUtility.DisplayDialog("Build finished",
                $"Bilbao Room was built into:\n{BuildFolder}\n\nSize: {mb:0.0} MB\n" +
                "Screenshot saved to assets/bilbao_room.jpg\n\nNext: commit + push the portfolio repo.", "OK");
        }
        else ShowBuildFailed(report);
    }

    [MenuItem("Bilbao/Build and Publish to Portfolio")]
    public static void BuildAndPublish()
    {
        BuildReport report = BuildIntoPortfolio();
        if (report == null) return;
        if (report.summary.result != BuildResult.Succeeded) { ShowBuildFailed(report); return; }

        // Re-export the live 3D preview on the portfolio card so it matches the room (a few seconds).
        bool newPreview = PortfolioPreview.Export() != null;

        float mb = report.summary.totalSize / (1024f * 1024f);
        if (!EditorUtility.DisplayDialog("Publish to your website?",
                $"Bilbao Room built fine ({mb:0.0} MB) with a new cover screenshot" +
                (newPreview ? " and 3D preview" : "") + ".\n\n" +
                "Publish it to kiimberlychar2004.github.io now?", "Publish", "Not now"))
            return;

        Publish();
    }

    // Takes the cover screenshot and builds the room into the portfolio folder.
    // Returns null if nothing was built (no portfolio folder, or you cancelled saving the scene).
    static BuildReport BuildIntoPortfolio()
    {
        if (!Directory.Exists(PortfolioFolder))
        {
            EditorUtility.DisplayDialog("Portfolio folder not found",
                "Expected the portfolio repo at:\n" + PortfolioFolder, "OK");
            return null;
        }

        // Make sure the room scene is the one open (asks to save other changes first).
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
            EditorSceneManager.OpenScene(ScenePath);

        TakeThumbnail();
        ApplyWebSettings();

        // Start from an empty build folder so no old files are left behind.
        if (Directory.Exists(BuildFolder)) Directory.Delete(BuildFolder, true);

        return BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = BuildFolder,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
    }

    static void ShowBuildFailed(BuildReport report)
    {
        EditorUtility.DisplayDialog("Build failed",
            "Result: " + report.summary.result + "\nSee the Console for the errors.\n\nThe website was not changed.", "OK");
    }

    // ---------- Publishing: commit + push the portfolio repo with git ----------

    static void Publish()
    {
        string git = FindGit();
        if (git == null)
        {
            EditorUtility.DisplayDialog("Built, but not published",
                "Couldn't find git on this computer.\n\nOpen GitHub Desktop, pick the portfolio repo, " +
                "commit the bilbao-room changes and click Push origin.", "OK");
            return;
        }

        try
        {
            EditorUtility.DisplayProgressBar("Publishing Bilbao Room", "Committing...", 0.3f);

            // Only the room build, its cover image and the 3D preview: anything else you're editing
            // in the portfolio is left alone. (-A so files the new build no longer has get removed too.)
            string files = "bilbao-room assets/bilbao_room.jpg";
            if (Directory.Exists(PortfolioPreview.OutputFolder)) files += " bilbao-preview";
            Git(git, PortfolioFolder, "add -A -- " + files);
            if (Git(git, PortfolioFolder, "diff --cached --quiet").exitCode == 0)
            {
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("Nothing new to publish",
                    "This build is identical to what's already on your website.", "OK");
                return;
            }

            // Name the commit after the BilbaoRoom version it was built from.
            string version = Git(git, ProjectFolder, "rev-parse --short HEAD").output.Trim();
            var commit = Git(git, PortfolioFolder,
                $"-c user.name=\"{AuthorName}\" -c user.email=\"{AuthorEmail}\" " +
                $"commit -m \"Bilbao Room: update from BilbaoRoom {version}\"");
            if (commit.exitCode != 0) throw new Exception("git commit failed:\n" + commit.output);

            EditorUtility.DisplayProgressBar("Publishing Bilbao Room", "Pushing to GitHub...", 0.7f);
            var push = Git(git, PortfolioFolder, "push", timeoutSeconds: 180);
            EditorUtility.ClearProgressBar();

            if (push.exitCode == 0)
            {
                EditorUtility.DisplayDialog("Published",
                    "Bilbao Room is on its way to your website.\n" +
                    "GitHub Pages usually shows it within a minute or two.", "OK");
            }
            else
            {
                Debug.LogWarning("git push output:\n" + push.output);
                EditorUtility.DisplayDialog("Committed, but not pushed",
                    "The new build is committed in the portfolio repo, but git couldn't push it " +
                    "(usually because this git isn't signed in to GitHub).\n\n" +
                    "Open GitHub Desktop, pick the portfolio repo and click Push origin.", "OK");
            }
        }
        catch (Exception e)
        {
            EditorUtility.ClearProgressBar();
            Debug.LogError(e);
            EditorUtility.DisplayDialog("Publishing failed",
                e.Message + "\n\nYou can still commit + push the portfolio with GitHub Desktop.", "OK");
        }
    }

    // Same author as all my other commits.
    const string AuthorName  = "kimberlychar";
    const string AuthorEmail = "kimberlycharlotte710@gmail.com";

    static string ProjectFolder => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    // Git for Windows if it's installed, otherwise the copy that comes with GitHub Desktop.
    static string FindGit()
    {
        if (Git("git", ProjectFolder, "--version").exitCode == 0) return "git";

        string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string gitForWindows = Path.Combine(programFiles, "Git", "cmd", "git.exe");
        if (File.Exists(gitForWindows)) return gitForWindows;

        string desktop = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GitHubDesktop");
        if (Directory.Exists(desktop))
        {
            string newest = Directory.GetDirectories(desktop, "app-*").OrderByDescending(d => d).FirstOrDefault();
            if (newest != null)
            {
                string bundled = Path.Combine(newest, "resources", "app", "git", "cmd", "git.exe");
                if (File.Exists(bundled)) return bundled;
            }
        }
        return null;
    }

    // Runs one git command and returns its exit code and everything it printed.
    static (int exitCode, string output) Git(string git, string folder, string args, int timeoutSeconds = 60)
    {
        try
        {
            var info = new ProcessStartInfo(git, args)
            {
                WorkingDirectory = folder,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using (Process process = Process.Start(info))
            {
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(timeoutSeconds * 1000))
                {
                    try { process.Kill(); } catch { }
                    return (-1, "git timed out: " + args);
                }
                return (process.ExitCode, stdout.Result + stderr.Result);
            }
        }
        catch (Exception e)
        {
            return (-1, e.Message); // git not found at that path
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
        // Give each build's files unique names (from their contents). Right after publishing, GitHub Pages
        // can briefly serve a mix of old and new files; with unique names a visitor always gets one
        // complete build or the other, never a mix (which crashes the game).
        PlayerSettings.WebGL.nameFilesAsHashes = true;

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
