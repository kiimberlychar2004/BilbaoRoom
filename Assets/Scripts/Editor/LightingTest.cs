// LightingTest.cs
// Editor-only helper: adds the menu item  Bilbao > Lighting Test: Golden Hour
//
// Sets up "late golden sun" lighting and bakes it:
//   - Low, warm sun coming through the window (the only strong light, like a film "key light").
//   - Ceiling lights off (it's daytime); the warm kitchen strip stays on.
//   - Baked global illumination: light bounces off floor/walls, corners go soft. Unity calculates
//     this once in the editor and stores it in textures ("lightmaps"), so it's cheap at runtime -
//     good for the web build too.
//   - A reflection probe so steel, granite, glass and the mirror reflect the room.
//   - A post-processing "colour grade": filmic tonemapping, warm white balance, bloom, vignette.
//
// Everything it changes is in the scene or in Assets/Settings, so Git can undo it.
// Rebuilding the room (Build Block-out) after this means you need to run the test (bake) again.

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class LightingTest
{
    const string LightingSettingsPath = "Assets/Settings/BilbaoGoldenHour.lighting";
    const string VolumeProfilePath    = "Assets/Settings/BilbaoGoldenHour_PostFX.asset";

    // ---------- The look (tweak these and run the menu again) ----------
    static readonly Vector3 SunAngle  = new Vector3(16f, 205f, 0f);       // 16 deg above horizon, from the window side, slightly toward the desk
    static readonly Color   SunColour = new Color(1f, 0.66f, 0.38f);      // golden
    const float SunIntensity = 2.6f;

    [MenuItem("Bilbao/Lighting Test: Golden Hour")]
    public static void Run()
    {
        if (GameObject.Find("Room") == null)
        {
            EditorUtility.DisplayDialog("No room", "Open the BilbaoRoom scene (or run Set Up Room Scene) first.", "OK");
            return;
        }

        SetUpLights();
        KeepSeeThroughThingsOutOfBake();
        Transform lightingRoot = FreshRoot("Lighting");
        AddReflectionProbe(lightingRoot);
        AddColourGrade(lightingRoot);
        EnablePostProcessingOnCamera();
        ApplyLightingSettings();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();

        // Bake in the background (progress bar at the bottom-right of the editor).
        Lightmapping.bakeCompleted -= OnBakeDone;
        Lightmapping.bakeCompleted += OnBakeDone;
        Lightmapping.BakeAsync();
        Debug.Log("Golden hour: baking lighting... watch the progress bar at the bottom-right.");
    }

    static void OnBakeDone()
    {
        Lightmapping.bakeCompleted -= OnBakeDone;
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Golden hour bake finished. Press Play and walk around!");
    }

    // ------------------------------------------------------------------
    static void SetUpLights()
    {
        foreach (Light light in Object.FindObjectsOfType<Light>(true))
        {
            Undo.RecordObject(light, "Golden hour");
            Undo.RecordObject(light.transform, "Golden hour");
            Undo.RecordObject(light.gameObject, "Golden hour");

            if (light.type == LightType.Directional)
            {
                // The sun.
                light.transform.rotation = Quaternion.Euler(SunAngle);
                light.color = SunColour;
                light.intensity = SunIntensity;
                light.shadows = LightShadows.Soft;
                light.shadowAngle = 1.5f;                          // slightly soft shadow edges, like real sun
                light.lightmapBakeType = LightmapBakeType.Baked;   // fully baked: costs nothing at runtime
                RenderSettings.sun = light;                        // the sky colour follows this light
            }
            else if (light.name.StartsWith("UnderCabinet"))
            {
                // Warm kitchen strip stays on.
                light.shadows = LightShadows.Soft;
                light.shadowRadius = 0.05f;
                light.lightmapBakeType = LightmapBakeType.Baked;
            }
            else if (light.name.StartsWith("Ceiling_Light") || light.name == "Corridor_Light" || light.name == "Bathroom_Light")
            {
                // Daytime: room lights off.
                light.gameObject.SetActive(false);
            }
        }

        RenderSettings.ambientMode = AmbientMode.Skybox; // soft sky light also comes in through the window
        RenderSettings.ambientIntensity = 1f;
    }

    // Glass and the sky placeholder would block the sun in the bake, so they don't take part in it.
    static void KeepSeeThroughThingsOutOfBake()
    {
        string[] names = { "Glass", "ShowerGlass_Front", "ShowerGlass_Side", "View_Placeholder" };
        foreach (string n in names)
        {
            GameObject go = GameObject.Find(n);
            if (go == null) continue;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            GameObjectUtility.SetStaticEditorFlags(go, flags & ~StaticEditorFlags.ContributeGI);
        }
    }

    // A reflection probe the size of the room, so shiny things reflect the room (not the default sky).
    static void AddReflectionProbe(Transform parent)
    {
        GameObject go = new GameObject("RoomReflections");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(1.35f, 1.3f, 2.75f);
        ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Baked;
        probe.size = new Vector3(2.7f, 2.5f, 5.5f);
        probe.boxProjection = true; // reflections line up with the room's walls
        probe.resolution = 256;
    }

    // The colour grade: a global post-processing volume.
    static void AddColourGrade(Transform parent)
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tonemap = profile.Add<Tonemapping>(true);
            tonemap.mode.value = TonemappingMode.ACES;          // filmic: soft highlights, rich darks

            var white = profile.Add<WhiteBalance>(true);
            white.temperature.value = 12f;                      // a touch warmer

            var colour = profile.Add<ColorAdjustments>(true);
            colour.postExposure.value = 0.35f;                  // ACES darkens a bit; lift it back
            colour.contrast.value = 12f;
            colour.saturation.value = -8f;                      // slightly muted, cinematic

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.value = 1f;                         // only the brightest bits glow (the window)
            bloom.intensity.value = 0.6f;
            bloom.scatter.value = 0.7f;

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.value = 0.28f;                   // darker edges draw the eye inward
            vignette.smoothness.value = 0.5f;

            // Store the effect settings inside the profile file.
            foreach (VolumeComponent component in profile.components)
                AssetDatabase.AddObjectToAsset(component, profile);
            AssetDatabase.SaveAssets();
        }

        GameObject go = new GameObject("ColourGrade");
        go.transform.SetParent(parent, false);
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    static void EnablePostProcessingOnCamera()
    {
        foreach (Camera cam in Object.FindObjectsOfType<Camera>())
        {
            var data = cam.GetUniversalAdditionalCameraData();
            Undo.RecordObject(data, "Golden hour");
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing; // cheap edge smoothing
        }
    }

    static void ApplyLightingSettings()
    {
        LightingSettings settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
        if (settings == null)
        {
            settings = new LightingSettings { name = "BilbaoGoldenHour" };
            AssetDatabase.CreateAsset(settings, LightingSettingsPath);
        }

        settings.bakedGI = true;
        settings.realtimeGI = false;
        settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU; // falls back to CPU if needed
        settings.lightmapResolution = 24;     // texels per metre - plenty for a small room
        settings.lightmapPadding = 2;
        settings.lightmapMaxSize = 2048;
        settings.directSampleCount = 32;
        settings.indirectSampleCount = 256;
        settings.environmentSampleCount = 256;
        settings.maxBounces = 4;              // light bounces around the room up to 4 times
        settings.indirectScale = 1.2f;        // a little extra bounce light, for warmth
        settings.ao = true;                   // soft darkening where surfaces meet
        settings.aoMaxDistance = 0.4f;
        EditorUtility.SetDirty(settings);

        Lightmapping.lightingSettings = settings;
    }

    // Deletes an old root object of this name (from a previous run) and makes a new one.
    static Transform FreshRoot(string name)
    {
        GameObject old = GameObject.Find(name);
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject root = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(root, "Golden hour");
        return root.transform;
    }
}
