// SunShafts.cs
// Editor-only: called by Bilbao > Lighting Test: Golden Hour (LightingTest.cs). Adds the "Last of Us"
// atmosphere to the sunlight coming through the window:
//
//   SunShaft_Light  a soft glowing beam of light in the air, from the window down to the floor.
//                   It's a stack of faint see-through sheets filling the box the beam passes through; the
//                   shader (Assets/Shaders/SunShaft.shader) lights each sheet up only inside the beam, so
//                   together they look like a volume of light, with the window's middle bar as a dark gap.
//   SunShaft_Dust   tiny dust specks drifting slowly around the room, only visible inside the beam
//                   (Assets/Shaders/SunDust.shader), like dust sparkling in real sunlight.
//
// The beam is worked out from the sun's angle and the window's glass, so it always lines up with the
// baked sun patch. Neither takes part in the bake. PerformanceGuard.cs hides the beam on slow devices.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

public static class SunShafts
{
    const string MeshPath  = "Assets/Models/Generated/SunShaft_Sheets.asset";
    const string ShaftMat  = "Assets/Materials/Room/SunShaft.mat";
    const string DustMat   = "Assets/Materials/Room/SunDust.mat";
    const int    DustCount = 450;

    public static void Build(Transform parent, float strength)
    {
        Light sun = RenderSettings.sun;
        GameObject glass = GameObject.Find("Glass");
        if (sun == null || glass == null || strength <= 0f) return;

        // ---- The window: the clear glass between the frame pieces ----
        Bounds g = glass.GetComponent<Renderer>().bounds;
        float x0 = Edge("Frame_Left",   b => b.max.x, g.min.x);
        float x1 = Edge("Frame_Right",  b => b.min.x, g.max.x);
        float y0 = Edge("Frame_Bottom", b => b.max.y, g.min.y);
        float y1 = Edge("Frame_Top",    b => b.min.y, g.max.y);
        float midX = Edge("Frame_Middle", b => b.center.x, (x0 + x1) / 2f);
        float midHalf = Edge("Frame_Middle", b => b.extents.x, 0.04f);
        float windowZ = g.center.z;
        Vector3 dir = sun.transform.forward;              // the way the light travels
        if (dir.z > -0.05f || dir.y > -0.05f) { Debug.LogWarning("Sun shafts: the sun isn't shining in through the window."); return; }

        // ---- The box the beam passes through: from the glass to where it reaches the floor ----
        var corners = new List<Vector3>();
        foreach (float x in new[] { x0, x1 })
            foreach (float y in new[] { y0, y1 })
            {
                Vector3 c = new Vector3(x, y, windowZ);
                corners.Add(c);
                corners.Add(c + dir * (y / -dir.y));      // where this corner's ray hits the floor
            }
        Bounds box = new Bounds(corners[0], Vector3.zero);
        foreach (Vector3 c in corners) box.Encapsulate(c);
        // Keep it inside the room.
        Vector3 min = Vector3.Max(box.min, new Vector3(0.02f, 0.02f, 0.02f));
        Vector3 max = Vector3.Min(box.max, new Vector3(BlockoutBuilder.RoomWidth - 0.02f, 2.45f, windowZ - 0.04f));
        float length = y1 / -dir.y;                       // longest path, top of the window to the floor

        // ---- Materials (settings rewritten every run, so they follow the sun) ----
        Vector4 rect = new Vector4(x0, x1, y0, y1);
        Color sunColour = sun.color;
        Material shaft = LoadOrMake(ShaftMat, "Bilbao/SunShaft");
        Material dust  = LoadOrMake(DustMat,  "Bilbao/SunDust");
        foreach (Material m in new[] { shaft, dust })
        {
            if (m == null) return;
            m.SetVector("_Rect", rect);
            m.SetVector("_Mullion", new Vector4(midX, midHalf, 0, 0));
            m.SetFloat("_WindowZ", windowZ);
            m.SetVector("_SunDir", dir);
            m.SetColor("_Color", Color.Lerp(sunColour, Color.white, 0.25f));
            EditorUtility.SetDirty(m);
        }
        shaft.SetFloat("_Strength", strength);
        shaft.SetFloat("_Length", length);

        // ---- The beam: faint sheets across the box in all three directions ----
        Mesh sheets = SheetMesh(min, max);
        GameObject beam = new GameObject("SunShaft_Light");
        beam.transform.SetParent(parent, false);
        beam.AddComponent<MeshFilter>().sharedMesh = sheets;
        MeshRenderer r = beam.AddComponent<MeshRenderer>();
        r.sharedMaterial = shaft;
        NoLighting(r);

        // ---- Dust specks ----
        GameObject specks = new GameObject("SunShaft_Dust");
        specks.transform.SetParent(parent, false);
        specks.transform.position = (min + max) / 2f;
        ParticleSystem ps = specks.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;                              // already floating when the game starts
        main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.008f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.5f), Color.white);
        main.maxParticles = DustCount;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = DustCount / 13f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = max - min;

        var noise = ps.noise;                             // slow, lazy swirling
        noise.enabled = true;
        noise.strength = 0.03f;
        noise.frequency = 0.3f;
        noise.scrollSpeed = 0.05f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        var fade = ps.colorOverLifetime;                  // fade in and out instead of popping
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var pr = specks.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = dust;
        NoLighting(pr);
        ps.Play();
    }

    // A mesh of evenly spaced flat rectangles filling the box: some facing along X, some along Y, some along Z,
    // so the beam looks solid from any direction.
    static Mesh SheetMesh(Vector3 min, Vector3 max)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var tris = new List<int>();
        void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
        {
            int i = verts.Count;
            verts.AddRange(new[] { a, b, c, d });
            normals.AddRange(new[] { n, n, n, n });
            tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        const int perAxis = 9;
        for (int k = 1; k <= perAxis; k++)
        {
            float f = k / (perAxis + 1f);
            float x = Mathf.Lerp(min.x, max.x, f), y = Mathf.Lerp(min.y, max.y, f), z = Mathf.Lerp(min.z, max.z, f);
            Sheet(new Vector3(x, min.y, min.z), new Vector3(x, max.y, min.z), new Vector3(x, max.y, max.z), new Vector3(x, min.y, max.z), Vector3.right);
            Sheet(new Vector3(min.x, y, min.z), new Vector3(min.x, y, max.z), new Vector3(max.x, y, max.z), new Vector3(max.x, y, min.z), Vector3.up);
            Sheet(new Vector3(min.x, min.y, z), new Vector3(max.x, min.y, z), new Vector3(max.x, max.y, z), new Vector3(min.x, max.y, z), Vector3.forward);
        }
        var mesh = new Mesh { name = "SunShaft_Sheets" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();

        if (AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath) != null) AssetDatabase.DeleteAsset(MeshPath);
        AssetDatabase.CreateAsset(mesh, MeshPath);
        return mesh;
    }

    // Light effects don't cast shadows, take part in the bake or need light probes.
    static void NoLighting(Renderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
    }

    static float Edge(string name, System.Func<Bounds, float> pick, float fallback)
    {
        GameObject go = GameObject.Find(name);
        Renderer r = go != null ? go.GetComponent<Renderer>() : null;
        return r != null ? pick(r.bounds) : fallback;
    }

    static Material LoadOrMake(string path, string shaderName)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        Shader shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogWarning("Sun shafts: couldn't find shader " + shaderName); return null; }
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
