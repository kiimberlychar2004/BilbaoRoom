// LightingTest.cs
// Editor-only helper: adds the menu item  Bilbao > Lighting Test: Golden Hour
//
// Sets up "late golden sun" lighting and bakes it:
//   - Warm sun coming through the window (the only strong light, like a film "key light").
//   - Ceiling lights dimmed (the sun is the star); the warm kitchen strip stays on.
//   - Baked global illumination: light bounces off floor/walls, corners go soft. Unity calculates
//     this once in the editor and stores it in textures ("lightmaps"), so it's cheap at runtime -
//     good for the web build too.
//   - A reflection probe so steel, granite, glass and the mirror reflect the room.
//   - Light probes: a grid of points that remember the baked light, so things that MOVE (the cupboard,
//     wardrobe, fridge and bathroom doors) are lit to match the room. Small things (bottles, cups, pens)
//     use them too instead of taking up lightmap space.
//   - Rounds the furniture edges first (RoundedEdges.cs), so the bake sees the final shapes.
//   - A post-processing "colour grade" in the style of The Last of Us: faded colour, cool shadows,
//     warm highlights, bloom, film grain, vignette. Plus light haze and visible sun beams with
//     floating dust (SunShafts.cs).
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
    // Sun: 28 deg above the horizon, coming almost straight in through the window. At this height it
    // lays a bright patch (with the window frame's cross shadow) across the floor and the bed. Lower
    // than ~20 deg it misses the floor and only hits the wall above the desk.
    static readonly Vector3 SunAngle  = new Vector3(28f, 192f, 0f);
    static readonly Color   SunColour = new Color(1f, 0.80f, 0.60f);      // warm, but not orange
    const float SunIntensity = 4f;
    // Brightness (the room was far too dark with only the low sun):
    const bool  RoomLightsOn       = true;   // ceiling, corridor and bathroom lights on, as on a real evening
    const float RoomLightIntensity = 0.7f;   // kept low: the sun should be the star, the lamps just fill in
    const float RoomLightSpread    = 150f;   // they shine downward in this wide cone (degrees), not up onto the ceiling
    const float Exposure           = 0.05f;  // overall brightness after the bake (0 = none; +1 = twice as bright)
    const float BounceLight        = 1.6f;   // how much light bounces off walls into the shadows (1 = physically correct)
    const float AmbientIntensity   = 1.1f;   // soft sky light coming in
    const float CornerShadows      = 0.5f;   // ambient occlusion in corners (0 = none, 1 = strong)
    const float Warmth             = 4f;     // colour temperature of the whole picture (0 = neutral, 15+ = orange)
    const float BloomStrength      = 0.25f;  // glow around the brightest bits (window, sun patches)
    const float FilmContrast       = 22f;    // punch between sunlit and shadowed areas (0 = flat, 30 = harsh)
    const float FilmFade           = 10f;    // how much colour is drained out (0 = full colour)
    const float FilmGrainAmount    = 0.15f;  // fine film grain (0 = none)
    const float ShaftStrength      = 0.012f; // how visible the beams of sunlight in the air are (0 = none)
    const float HazeDensity        = 0f;     // milky haze in the air (0 = none; it washed everything out)
    const float VignetteStrength   = 0.25f;  // darker screen edges
    // Everything from BloomStrength down (plus Exposure and Warmth) changes the look WITHOUT a re-bake:
    // use Bilbao > Lighting: Refresh Look (no bake) to try new numbers in seconds.

    // Re-applies only the colour grade, haze and sun beams (seconds, no re-bake), for trying out numbers.
    [MenuItem("Bilbao/Lighting: Refresh Look (no bake)")]
    public static void RefreshLook()
    {
        GameObject root = GameObject.Find("Lighting");
        if (root == null) { EditorUtility.DisplayDialog("Not baked yet", "Run Bilbao > Lighting Test: Golden Hour once first.", "OK"); return; }
        foreach (string n in new[] { "ColourGrade", "SunShaft_Light", "SunShaft_Dust" })
        {
            Transform old = root.transform.Find(n);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        }
        AddColourGrade(root.transform);
        AddHaze();
        SunShafts.Build(root.transform, ShaftStrength);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }

    [MenuItem("Bilbao/Lighting Test: Golden Hour")]
    public static void Run()
    {
        if (GameObject.Find("Room") == null)
        {
            EditorUtility.DisplayDialog("No room", "Open the BilbaoRoom scene (or run Set Up Room Scene) first.", "OK");
            return;
        }

        RoundedEdges.Apply(GameObject.Find("Room"));
        SetUpLights();
        if (GameObject.Find("Outside") != null) OutsideView.Build();   // the view outside follows the sun's new angle
        KeepSeeThroughThingsOutOfBake();
        SmallThingsUseLightProbes();
        Transform lightingRoot = FreshRoot("Lighting");
        AddReflectionProbe(lightingRoot);
        AddLightProbes(lightingRoot);
        AddColourGrade(lightingRoot);
        AddHaze();
        SunShafts.Build(lightingRoot, ShaftStrength);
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
                // Room lights: on and baked (warm, soft shadows, free at runtime), or off for a pure-daylight look.
                // They hang just under the ceiling, so as round "bulbs" they burnt a white hot spot onto it.
                // Real ceiling lights shine down: make them wide downward cones instead.
                light.gameObject.SetActive(RoomLightsOn);
                light.type = LightType.Spot;
                light.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // pointing at the floor
                light.spotAngle = RoomLightSpread;
                light.innerSpotAngle = RoomLightSpread * 0.5f;
                light.intensity = RoomLightIntensity;
                light.shadows = LightShadows.Soft;
                light.shadowRadius = 0.15f;
                light.lightmapBakeType = LightmapBakeType.Baked;
            }
        }

        RenderSettings.ambientMode = AmbientMode.Skybox; // soft sky light also comes in through the window
        RenderSettings.ambientIntensity = AmbientIntensity;
    }

    // Glass and the sky placeholder would block the sun in the bake, so they don't take part in it.
    static void KeepSeeThroughThingsOutOfBake()
    {
        GameObject roomGo = GameObject.Find("Room");
        if (roomGo == null) return;
        foreach (Transform t in roomGo.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (n != "Glass" && n != "View_Placeholder" && !n.StartsWith("ShowerGlass")) continue;
            GameObject go = t.gameObject;
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            GameObjectUtility.SetStaticEditorFlags(go, flags & ~StaticEditorFlags.ContributeGI);
        }
    }

    // A reflection probe the size of the room, so shiny things reflect the room (not the default sky).
    // Anything under ~15 cm gets its light from the probes rather than its own patch of lightmap:
    // looks the same at that size, bakes faster and keeps the lightmaps (and the web download) small.
    static void SmallThingsUseLightProbes()
    {
        GameObject room = GameObject.Find("Room");
        foreach (MeshRenderer r in room.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!r.gameObject.isStatic) continue;   // moving things use probes already
            Vector3 size = r.bounds.size;
            bool small = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < 0.15f;
            ReceiveGI want = small ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
            if (r.receiveGI == want) continue;
            Undo.RecordObject(r, "Golden hour");
            r.receiveGI = want;
        }
    }

    // A grid of light probes through the room: every ~40-45 cm, at floor, cupboard, eye and ceiling height.
    static void AddLightProbes(Transform parent)
    {
        GameObject go = new GameObject("RoomLightProbes");
        go.transform.SetParent(parent, false);
        var probes = new System.Collections.Generic.List<Vector3>();
        // Across the room: kitchen side and corridor, then the bathroom / bed side, which sits ExtraWidth
        // further over in the widened room (BlockoutBuilder.Widen.cs). Misses the bathroom's corridor wall.
        float w = BlockoutBuilder.ExtraWidth;
        float[] xs = { 0.2f, 0.65f, 1.05f, 1.4f, 1.6f, 1.75f + w, 2.15f + w, 2.55f + w };
        foreach (float y in new[] { 0.15f, 0.6f, 1.1f, 1.7f, 2.2f })
            foreach (float x in xs)
                for (float z = 0.2f; z <= BlockoutBuilder.RoomLength - 0.15f; z += 0.45f)
                    probes.Add(new Vector3(x, y, z));
        go.AddComponent<LightProbeGroup>().probePositions = probes.ToArray();
    }

    static void AddReflectionProbe(Transform parent)
    {
        GameObject go = new GameObject("RoomReflections");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(BlockoutBuilder.RoomWidth / 2f, 1.3f, BlockoutBuilder.RoomLength / 2f);
        ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Baked;
        probe.size = new Vector3(BlockoutBuilder.RoomWidth, 2.5f, BlockoutBuilder.RoomLength);
        probe.boxProjection = true; // reflections line up with the room's walls
        probe.resolution = 256;
    }

    // The colour grade: a global post-processing volume. Every setting is written on every run, so
    // changing a number at the top and running the menu again always takes effect.
    // The "Last of Us" look: soft filmic highlights, slightly faded/desaturated colour, cool green-teal
    // shadows against warm sunlit highlights, a little film grain and a darker frame edge.
    static void AddColourGrade(Transform parent)
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }

        var tone = Effect<Tonemapping>(profile);
        tone.mode.Override(TonemappingMode.Neutral);           // soft highlights without crushing the darks

        var white = Effect<WhiteBalance>(profile);
        white.temperature.Override(Warmth);
        white.tint.Override(-4f);                              // a hint of green, like the game

        var colour = Effect<ColorAdjustments>(profile);
        colour.postExposure.Override(Exposure);
        colour.contrast.Override(FilmContrast);
        colour.saturation.Override(-FilmFade);                 // muted, lived-in colours

        var split = Effect<SplitToning>(profile);              // shadows cool, highlights warm
        split.shadows.Override(new Color(0.38f, 0.52f, 0.50f));
        split.highlights.Override(new Color(0.78f, 0.62f, 0.45f));
        split.balance.Override(-15f);

        var lgg = Effect<LiftGammaGain>(profile);
        lgg.lift.Override(new Vector4(1f, 1f, 1f, 0f));       // (0 = off: lifting them made it look milky)

        var bloom = Effect<Bloom>(profile);
        bloom.threshold.Override(1.1f);                        // only the window and sun patches glow
        bloom.intensity.Override(BloomStrength);
        bloom.scatter.Override(0.75f);
        bloom.tint.Override(new Color(1f, 0.9f, 0.78f));

        var grain = Effect<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Thin2);
        grain.intensity.Override(FilmGrainAmount);
        grain.response.Override(0.85f);                        // grain mostly in the darker areas

        var vignette = Effect<Vignette>(profile);
        vignette.intensity.Override(VignetteStrength);          // darker edges draw the eye inward
        vignette.smoothness.Override(0.5f);

        foreach (VolumeComponent c in profile.components) EditorUtility.SetDirty(c);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        GameObject go = new GameObject("ColourGrade");
        go.transform.SetParent(parent, false);
        Volume volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    // Finds an effect in the profile, or adds it (stored inside the profile file).
    static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T existing)) { existing.active = true; return existing; }
        T added = profile.Add<T>(false);
        AssetDatabase.AddObjectToAsset(added, profile);
        return added;
    }

    // Fog, very light and warm: far things go a little hazy, like dusty air in a sunlit room.
    static void AddHaze()
    {
        RenderSettings.fog = HazeDensity > 0f;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = HazeDensity;
        RenderSettings.fogColor = new Color(0.62f, 0.57f, 0.50f);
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
        settings.lightmapResolution = 40;     // texels per metre: crisp soft shadows in a small room
        settings.lightmapPadding = 2;
        settings.lightmapMaxSize = 2048;
        settings.directSampleCount = 32;
        settings.indirectSampleCount = 256;
        settings.environmentSampleCount = 256;
        settings.maxBounces = 4;              // light bounces around the room up to 4 times
        settings.indirectScale = BounceLight; // extra bounce light, for warmth and so shadows aren't black
        settings.ao = true;                   // soft darkening where surfaces meet
        settings.aoMaxDistance = 0.25f;       // only right where surfaces meet
        settings.aoExponentIndirect = CornerShadows;
        settings.aoExponentDirect = 0f;       // never darken the sunlit patch
        settings.lightmapCompression = LightmapCompression.NormalQuality;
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
