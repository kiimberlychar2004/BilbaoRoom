// BlockoutBuilder.Props.cs
// Part of BlockoutBuilder. Turns the last few "boxes standing in for things" into real shapes,
// with fabric textures drawn in code (Assets/Textures/Room/Gen_*.png):
//   - the jacket on the coat hook by the door: a hanging jacket (hood, shoulders, sleeves, zip, pocket zips),
//   - the green box on the bed: my front-zip hoodie, lying crumpled on the duvet (zip + drawstrings),
//   - both suitcases, moved into the gap between the bed's foot and the window wall so the walkway is
//     clear: ribbed hard shells with a zip band, spinner wheels, a trolley handle and a carry handle,
//   - the bathroom toilet (rounded ceramic bowl, seat + closed lid, cistern with a chrome flush button)
//     and sink (a real basin, mixer tap, bottle trap),
//   - and the pink towel in the bathroom is gone: it's the pink blanket on my desk chair.
//
// Bilbao > Detail Props  does it to the room that's open now. It also runs at the end of
// Bilbao > Apply Photo Textures, so every "Add ..." menu keeps it. Running it again rebuilds them.
// Positions are read from the room as it is (the bed, the coat hook, ...), so it works on the widened room.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;

public static partial class BlockoutBuilder
{
    const string PropMeshFolder = "Assets/Models/Generated";
    const string GenTextureFolder = "Assets/Textures/Room";

    [MenuItem("Bilbao/Detail Props")]
    public static void DetailPropsInOpenRoom()
    {
        if (GameObject.Find("Room") == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        materialCache.Clear();
        Undo.SetCurrentGroupName("Detail Props");
        PhotoTextures.Apply();   // runs DetailProps at the end (and saves the scene)
        Debug.Log("Detailed the jacket, hoodie, suitcases, toilet and sink.");
    }

    // Called by PhotoTextures.Apply. Doesn't save the scene (the caller does).
    public static void DetailProps(GameObject roomObject)
    {
        Transform room = roomObject.transform;
        if (!AssetDatabase.IsValidFolder(PropMeshFolder)) Directory.CreateDirectory(PropMeshFolder);

        RemoveByName(room, "PinkTowel");   // it's the pink blanket hanging on my chair

        // The black box that was on the floor by the bed is my second (cabin) suitcase.
        Transform cabin = FindIn(room, "CabinSuitcase");
        Transform oldBox = FindIn(room, "Backpack");
        if (cabin == null && oldBox != null) { Undo.RecordObject(oldBox.gameObject, "Detail Props"); oldBox.name = "CabinSuitcase"; cabin = oldBox; }

        Transform bedBase = FindIn(room, "BedBase");
        Transform floor = FindIn(room, "Floor");
        Renderer bedR = bedBase != null ? bedBase.GetComponent<Renderer>() : null;
        float wallZ = floor != null ? floor.GetComponent<Renderer>().bounds.max.z : 5.5f;   // window wall

        if (bedR != null)
        {
            Bounds bed = bedR.bounds;
            // Both suitcases side by side between the bed's foot and the window wall, big one by the wall.
            // (the wall piece sticking out by the window takes the corner, so they sit just clear of it)
            Transform pier = FindIn(room, "Wall_WindowPier");
            float rightEdge = pier != null ? Mathf.Min(bed.max.x, pier.GetComponent<Renderer>().bounds.min.x - 0.01f) : bed.max.x;
            float bigX = rightEdge - 0.03f - 0.21f;
            Transform big = FindIn(room, "Suitcase");
            if (big != null)
                Suitcase(big, new Vector3(bigX, 0.325f, wallZ - 0.012f - 0.125f), new Vector3(0.42f, 0.65f, 0.25f),
                         "Suitcase_Shell", new Color(0.05f, 0.05f, 0.06f), 0.07f);
            if (cabin != null)
                Suitcase(cabin, new Vector3(bigX - 0.21f - 0.04f - 0.18f, 0.275f, wallZ - 0.012f - 0.11f), new Vector3(0.36f, 0.55f, 0.22f),
                         "Suitcase_CabinShell", new Color(0.13f, 0.14f, 0.19f), 0.09f);

            Transform mattress = FindIn(room, "Mattress");
            if (mattress != null) Hoodie(room, mattress, FindIn(room, "Duvet"), bed);

            // My black utility backpack, standing on the floor against the window wall, just left of the suitcases.
            Backpack(room, bedBase.parent, new Vector3(bigX - 0.21f - 0.04f - 0.36f - 0.06f - 0.16f, 0f, wallZ));
        }

        Transform jacket = FindIn(room, "Jacket"), hook = FindIn(room, "CoatHook");
        if (jacket != null && hook != null) Jacket(jacket, hook);

        Transform bowl = FindIn(room, "ToiletBowl"), tank = FindIn(room, "ToiletTank");
        if (bowl != null && tank != null) Toilet(bowl, tank);

        Transform sink = FindIn(room, "Sink");
        if (sink != null) BathroomSink(sink, FindIn(room, "SinkPipe"), FindIn(room, "SinkTap"));

        AssetDatabase.SaveAssets();
    }

    // ======================================================================
    // Suitcases
    // ======================================================================
    static void Suitcase(Transform t, Vector3 position, Vector3 size, string shellName, Color shellColor, float ribSpacing)
    {
        var m = new PropMesh(2);   // 0 = hard shell, 1 = black plastic (zip band, wheels, handles)
        float hx = size.x / 2f, hz = size.z / 2f;
        const float wheel = 0.05f, e = 0.025f;           // wheel height; how round the shell's top/bottom edges are
        float y0 = -size.y / 2f + wheel, y1 = size.y / 2f;
        const float n = 8f;                               // boxy, with rounded corners

        // Shell, with raised vertical ribs on the front and back faces (fading out near the edges).
        Func<Vector3, Vector3> ribs = p =>
        {
            float face = Mathf.Clamp01((Mathf.Abs(p.z) - hz * 0.75f) / (hz * 0.25f));
            float ends = Mathf.Clamp01((p.y - (y0 + e)) / 0.03f) * Mathf.Clamp01(((y1 - e) - p.y) / 0.03f);
            float sides = Mathf.Clamp01((hx - Mathf.Abs(p.x)) / 0.04f);
            float rib = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * p.x / ribSpacing), 4f);
            p.z += Mathf.Sign(p.z) * 0.007f * rib * face * ends * sides;
            return p;
        };
        m.Loft(new[] {
            R(y0, 0f, 0f, n), R(y0, hx - e, hz - e, n), R(y0 + e * 0.3f, hx - e * 0.3f, hz - e * 0.3f, n), R(y0 + e, hx, hz, n),
            R(y0 + e + 0.03f, hx, hz, n), R(y1 - e - 0.03f, hx, hz, n),
            R(y1 - e, hx, hz, n), R(y1 - e * 0.3f, hx - e * 0.3f, hz - e * 0.3f, n), R(y1, hx - e, hz - e, n), R(y1, 0f, 0f, n) },
            192, 0, Matrix4x4.identity, ribs);

        // Zip band around the middle, where the two halves meet (a loop standing in the X-Y plane).
        float yc = (y0 + y1) / 2f, hy = (y1 - y0) / 2f;
        Matrix4x4 standUp = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f));   // the loft's Y -> world Z
        m.Loft(new[] { R(-0.006f, hx + 0.003f, hy - 0.004f, n, 0f, -yc), R(0.006f, hx + 0.003f, hy - 0.004f, n, 0f, -yc) },
               96, 1, standUp);

        // Four spinner wheels.
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                Vector3 c = new Vector3(sx * (hx - 0.04f), 0f, sz * (hz - 0.04f));
                m.RoundBox(new Vector3(c.x, y0 - 0.008f, c.z), new Vector3(0.04f, 0.018f, 0.04f), 6f, 1, Quaternion.identity);
                float wy = -size.y / 2f + 0.022f;
                m.Cylinder(new Vector3(c.x - 0.009f, wy, c.z), new Vector3(c.x + 0.009f, wy, c.z), 0.022f, 1);
            }

        // Trolley handle (retracted) at the back, carry handle on top.
        float back = hz - 0.035f;
        foreach (float sx in new[] { -0.07f, 0.07f })
            m.Cylinder(new Vector3(sx, y1 - 0.01f, back), new Vector3(sx, y1 + 0.025f, back), 0.008f, 1);
        m.RoundBox(new Vector3(0f, y1 + 0.03f, back), new Vector3(0.17f, 0.022f, 0.028f), 6f, 1, Quaternion.identity);
        m.RoundBox(new Vector3(0f, y1 + 0.022f, -0.01f), new Vector3(0.13f, 0.018f, 0.028f), 6f, 1, Quaternion.identity);
        foreach (float sx in new[] { -0.055f, 0.055f })
            m.RoundBox(new Vector3(sx, y1 + 0.008f, -0.01f), new Vector3(0.02f, 0.02f, 0.03f), 6f, 1, Quaternion.identity);

        Texture2D pebble = GenTexture("Pebble_Normal", 256, (u, v) =>
            Mathf.Pow(TileNoise(u, v, 40, 5), 2f) * 0.7f + TileNoise(u, v, 80, 6) * 0.3f, true, 3f);
        Material shell = TexturedMat(shellName, shellColor, 0.72f, null, pebble, 0.05f, 0.35f);
        Use(t, m.Build("Prop_" + t.name), new[] { shell, Black }, position, size);
    }

    // ======================================================================
    // Hoodie, lying crumpled on the duvet near the foot of the bed
    // ======================================================================
    static void Hoodie(Transform room, Transform mattress, Transform duvet, Bounds bed)
    {
        // My olive-green zip hoodie (photos), tossed loose and messy on the bed: hood toward the pillow,
        // one sleeve flung out, one flopped over, the long silver zip, the kangaroo pocket, ribbed hem,
        // and my hand-drawn doodles on the front ("H*TWORSE", "CITY OF STARS", the star guy, the heart,
        // the flower bunny) - cut straight out of the photo (References/hoodie_front.png).
        RemoveByName(room, "GreenBag");   // the box that stood in for it
        RemoveByName(room, "Hoodie");
        float fallback = mattress.position.y + mattress.lossyScale.y / 2f + 0.03f;
        // (lies over the tops of the duvet's lumps, 6 cm around, so no crease pokes through it)
        Func<float, float, float> surface = SurfaceHeight(duvet, fallback, 3);
        Bounds top = mattress.GetComponent<Renderer>().bounds;   // it all stays on the mattress, nothing hangs off

        // Garment layout in its own flat coordinates (metres): u across, w toward the hood.
        // A little turned on the bed (15 degrees), hood toward the pillow.
        Vector3 centre = new Vector3(bed.center.x + 0.12f, 0f, bed.max.z - 0.6f);
        float turn = 15f * Mathf.Deg2Rad;
        Vector2 right = new Vector2(Mathf.Cos(turn), -Mathf.Sin(turn)), toHood = new Vector2(-Mathf.Sin(turn), -Mathf.Cos(turn));
        Vector3 World(Vector2 g) { Vector2 p = new Vector2(centre.x, centre.z) + right * g.x + toHood * g.y; return new Vector3(p.x, 0f, p.y); }

        // Parts (distance to each edge: negative inside) and how puffy each one is.
        float Body(Vector2 g)    => RoundBoxSdf(g, new Vector2(0f, -0.03f), new Vector2(0.27f, 0.3f), 0.05f);
        float Hood(Vector2 g)    => EllipseSdf(g, new Vector2(0f, 0.35f), new Vector2(0.17f, 0.14f));   // lies flat, wide
        float SleeveL(Vector2 g) => CapsuleSdf(g, new Vector2(-0.24f, 0.2f), new Vector2(-0.34f, -0.3f), 0.07f);
        float SleeveR(Vector2 g) => CapsuleSdf(g, new Vector2(0.24f, 0.2f), new Vector2(0.34f, -0.3f), 0.07f);
        float Pocket(Vector2 g)  => RoundBoxSdf(g, new Vector2(0f, -0.16f), new Vector2(0.19f, 0.08f), 0.03f);
        float Puff(float d, float h) => h * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-d / 0.04f));
        // the ribbed hem band: a slightly thicker strip along the bottom (soft, not a sawtooth)
        float Hem(Vector2 g) => 0.003f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.25f, -0.28f, g.y));
        float Torso(Vector2 g) => Puff(Body(g), 0.022f) + Puff(Hood(g), 0.018f)
                                  + Puff(Pocket(g), 0.005f) + 0.0025f * Mathf.Exp(-Pocket(g) * Pocket(g) / 0.00002f) + Hem(g);
        // distance to the hoodie's outline (negative inside), for a clean edge
        float Outline(Vector2 g) => Mathf.Min(Mathf.Min(Body(g), Hood(g)), Mathf.Min(SleeveL(g), SleeveR(g)));

        // ---- Loose and messy: the flat pattern above gets bent, twisted and rumpled on its way onto the bed ----
        // One sleeve flung out, the other flopped in across the front, the hood fallen to one side,
        // the body a bit twisted, no edge straight, and soft folds everywhere (drooping at the edges).
        Vector2 Rot(Vector2 p, Vector2 pivot, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 d = p - pivot;
            return pivot + new Vector2(d.x * c - d.y * sn, d.x * sn + d.y * c);
        }
        Vector2 shL = new Vector2(-0.24f, 0.2f), cuffL = new Vector2(-0.34f, -0.3f);
        Vector2 shR = new Vector2(0.24f, 0.2f),  cuffR = new Vector2(0.34f, -0.3f);
        float Along(Vector2 g, Vector2 a, Vector2 b) => Mathf.Clamp01(Vector2.Dot(g - a, b - a) / (b - a).sqrMagnitude);
        float PartOf(float partSdf, Vector2 g) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.01f, -0.04f, partSdf - Body(g)));
        float FoldedR(Vector2 g) => PartOf(SleeveR(g), g) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Along(g, shR, cuffR) / 0.3f));
        Vector2 Messy(Vector2 g)
        {
            Vector2 p = g;
            float wl = PartOf(SleeveL(g), g) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Along(g, shL, cuffL) / 0.3f));
            p = Vector2.Lerp(p, Rot(p, shL, -30f), wl);                       // left sleeve flung out
            p = Vector2.Lerp(p, Rot(p, shR, -62f), FoldedR(g));               // right sleeve flopped in over the front
            p = Vector2.Lerp(p, Rot(p, new Vector2(0f, 0.25f), 24f), PartOf(Hood(g), g));   // hood fallen sideways
            p = Rot(p, Vector2.zero, 10f * g.y / 0.3f);                       // body twisted
            p += new Vector2(Mathf.PerlinNoise(g.x * 2.3f + 5f, g.y * 2.3f) - 0.5f,
                             Mathf.PerlinNoise(g.x * 2.3f, g.y * 2.3f + 11f) - 0.5f) * 0.05f;   // no straight edges
            return p;
        }
        float Height(Vector2 g)
        {
            float edgeFall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-Outline(g) / 0.05f));   // edges droop onto the bed
            float folds = 0.022f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Vector2.Dot(g, new Vector2(0.8f, 0.6f)) * 13f + 1.3f)), 3f)
                        + 0.016f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Vector2.Dot(g, new Vector2(-0.5f, 0.86f)) * 17f + 0.4f)), 3f)
                        + 0.02f * (Mathf.PerlinNoise(g.x * 4f + 7f, g.y * 4f + 2f) - 0.5f)
                        + 0.006f * Mathf.PerlinNoise(g.x * 12f, g.y * 12f);
            return Torso(g) + Puff(SleeveL(g), 0.03f) + Puff(SleeveR(g), 0.03f)
                   + folds * edgeFall + 0.028f * FoldedR(g);                    // the folded sleeve lies on top
        }
        Vector3 origin = new Vector3(centre.x, 0f, centre.z);
        Vector3 Place(Vector2 g, float lift)
        {
            Vector3 w = World(Messy(g));
            w.x = Mathf.Clamp(w.x, top.min.x + 0.03f, top.max.x - 0.03f);
            w.z = Mathf.Clamp(w.z, top.min.z + 0.03f, top.max.z - 0.03f);
            w.y = surface(w.x, w.z) + 0.008f + Mathf.Max(0f, Height(g)) + lift;
            return w - origin;
        }

        var m = new PropMesh(3);   // 0 = fleece, 1 = zip, 2 = drawstrings
        // (the grid runs over the flat pattern; each point is placed on the bed through Place.
        //  The pattern's w runs toward the pillow, i.e. the other way to the grid's own second axis,
        //  so it's read backwards: otherwise the cloth comes out mirrored, facing down, and invisible.)
        m.Grid(-0.6f, 0.6f, -0.65f, 0.55f, 0.008f, 0, (a, b) =>
        {
            Vector2 g = new Vector2(a, -b);
            float edge = Outline(g);
            if (edge > 0.009f) return null;                    // not on the hoodie (one grid step outside is pulled onto the edge)
            if (edge > 0f)
            {
                // just outside: pull the point onto the outline, so the edge is a smooth curve, not grid steps
                const float e = 0.001f;
                Vector2 grad = new Vector2(Outline(g + new Vector2(e, 0f)) - Outline(g - new Vector2(e, 0f)),
                                           Outline(g + new Vector2(0f, e)) - Outline(g - new Vector2(0f, e)));
                g -= grad.normalized * edge;
            }
            return Place(g, 0f);
        });

        // The zip right down the front (hem to neck, its pull hanging at the bottom) and the two drawstrings.
        Vector3 OnTorso(Vector2 g, float lift) => Place(g, lift);
        m.Ribbon(Line(new Vector2(0f, -0.33f), new Vector2(0f, 0.26f), 50, g => OnTorso(g, 0.002f)), Vector3.up, 0.01f, 1);
        m.Ribbon(Line(new Vector2(0f, -0.33f), new Vector2(0f, -0.37f), 4, g => OnTorso(g, 0.003f)), Vector3.up, 0.012f, 1);
        foreach (float side in new[] { -1f, 1f })
            m.Ribbon(Line(new Vector2(side * 0.05f, 0.28f), new Vector2(side * 0.07f, 0.13f), 16, g => OnTorso(g, 0.003f)), Vector3.up, 0.007f, 2);

        Texture2D fleece = GenTexture("Fleece", 256, (u, v) => 0.86f + 0.14f * (0.6f * TileNoise(u, v, 64, 1) + 0.4f * TileNoise(u, v, 16, 3)), false);
        Texture2D fleeceN = GenTexture("Fleece_Normal", 256, (u, v) => 0.55f * TileNoise(u, v, 64, 1) + 0.3f * TileNoise(u, v, 128, 2) + 0.15f * TileNoise(u, v, 16, 3), true, 4f);
        Material green = TexturedMat("Hoodie_Green", new Color(0.46f, 0.5f, 0.12f), 0.05f, fleece, fleeceN, 0.15f, 0.6f);
        green.SetColor("_BaseColor", new Color(0.46f, 0.5f, 0.12f));   // the olive from the photos
        Material strings = Mat("Hoodie_Strings", new Color(0.5f, 0.54f, 0.16f), 0.05f);

        GameObject go = new GameObject("Hoodie", typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(go, "Detail Props");
        go.transform.SetParent(mattress.parent, true);
        go.transform.position = origin;
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(mattress.gameObject));
        go.GetComponent<MeshFilter>().sharedMesh = m.Build("Prop_Hoodie");
        go.GetComponent<MeshRenderer>().sharedMaterials = new[] { green, ZipMetal, strings };

        // The doodles: a thin layer just above the front, showing the drawings cut out of the photo.
        Texture2D drawings = HoodieDrawingsTexture();
        if (drawings == null) return;
        const float u0 = -0.27f, u1 = 0.27f, w0 = -0.33f, w1 = 0.27f, step = 0.01f;
        int nu = Mathf.RoundToInt((u1 - u0) / step) + 1, nw = Mathf.RoundToInt((w1 - w0) / step) + 1;
        var dv = new List<Vector3>(); var duv = new List<Vector2>(); var dt = new List<int>();
        for (int j = 0; j < nw; j++)
            for (int i = 0; i < nu; i++)
            {
                Vector2 g = new Vector2(u0 + i * step, w0 + j * step);
                dv.Add(OnTorso(g, 0.0015f));
                // seen from the bed's foot the photo's left is the garment's +u side, so u runs backwards
                duv.Add(new Vector2((u1 - g.x) / (u1 - u0), (g.y - w0) / (w1 - w0)));
            }
        for (int j = 0; j < nw - 1; j++)
            for (int i = 0; i < nu - 1; i++)
            {
                Vector2 g = new Vector2(u0 + (i + 0.5f) * step, w0 + (j + 0.5f) * step);
                if (Body(g) > -0.01f) continue;                          // only on the hoodie's front
                int a = j * nu + i;
                dt.AddRange(new[] { a, a + 1, a + nu, a + 1, a + nu + 1, a + nu });   // facing up
            }
        var dm = new Mesh { name = "Prop_HoodieDrawings" };
        dm.SetVertices(dv); dm.SetUVs(0, duv); dm.SetTriangles(dt, 0);
        dm.RecalculateNormals(); dm.RecalculateBounds();
        string meshPath = "Assets/Models/Generated/Prop_HoodieDrawings.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(dm, meshPath);

        Material ink = Mat("Hoodie_Drawings", Color.white, 0.1f);
        ink.SetTexture("_BaseMap", drawings);
        ink.SetColor("_BaseColor", Color.white);
        ink.SetFloat("_AlphaClip", 1f);
        ink.SetFloat("_Cutoff", 0.5f);
        ink.EnableKeyword("_ALPHATEST_ON");
        ink.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        EditorUtility.SetDirty(ink);

        GameObject drawGo = new GameObject("Hoodie_Drawings", typeof(MeshFilter), typeof(MeshRenderer));
        drawGo.transform.SetParent(go.transform, false);
        drawGo.GetComponent<MeshFilter>().sharedMesh = dm;
        var drawRend = drawGo.GetComponent<MeshRenderer>();
        drawRend.sharedMaterial = ink;
        drawRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drawRend.receiveGI = ReceiveGI.LightProbes;   // lit like the hoodie under it, without its own lightmap
        GameObjectUtility.SetStaticEditorFlags(drawGo, StaticEditorFlags.BatchingStatic);
    }

    // Cuts the drawings off the front of my hoodie photo into a see-through texture (made once):
    // the light paint strokes (cream outlines, the pink "CITY OF STARS") stay, the olive fleece,
    // the zip (the hoodie has its own) and any bedding round the edges go clear.
    static Texture2D HoodieDrawingsTexture()
    {
        string path = $"{GenTextureFolder}/Hoodie_Drawings.png";
        if (!File.Exists(path))
        {
            string photo = Path.Combine(Application.dataPath, "..", "References", "hoodie_front.png");
            if (!File.Exists(photo)) { Debug.LogWarning("No References/hoodie_front.png: the hoodie has no drawings."); return null; }
            var src = new Texture2D(2, 2);
            src.LoadImage(File.ReadAllBytes(photo));
            // the hoodie's front in the photo (pixels from the top-left): below the hood to the hem
            const float sx0 = 330f, sx1 = 1390f, sy0 = 760f, sy1 = 1870f, zipX = 862f;
            const int size = 512;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = sx0 + (x + 0.5f) / size * (sx1 - sx0);
                    float fyTop = sy0 + (1f - (y + 0.5f) / size) * (sy1 - sy0);
                    Color c = src.GetPixelBilinear(fx / src.width, 1f - fyTop / src.height);
                    float paint = Mathf.Max(Mathf.InverseLerp(0.3f, 0.42f, c.b), Mathf.InverseLerp(0.14f, 0.24f, c.r - c.g));
                    if (c.b > c.r - 0.04f) paint = 0f;                    // lavender bedding, not paint
                    if (Mathf.Abs(fx - zipX) < 28f) paint = 0f;           // the zip
                    Color ink = Color.Lerp(c, Color.white, 0.15f);
                    ink.a = paint;
                    px[y * size + x] = ink;
                }
            UnityEngine.Object.DestroyImmediate(src);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ======================================================================
    // My black utility backpack (a boxy training backpack): a squared-off main body, and on the front a
    // tall pocket on the left, a flap pocket with a pull loop and a zipped pocket on the right, a wide
    // zipped pocket across the bottom with a small label patch, a grab handle on top, zip pulls.
    // It stands on the floor and leans back against the window wall. 'spot' = where (x, floor, wall z).
    // ======================================================================
    static void Backpack(Transform room, Transform parent, Vector3 spot)
    {
        RemoveByName(room, "MyBackpack");
        const float w = 0.32f, h = 0.48f, d = 0.18f, lean = 8f;
        var m = new PropMesh(3);   // 0 = black fabric, 1 = zips + pulls, 2 = label
        float fz = -d / 2f;        // its front faces the room (-Z); the back is toward the wall
        m.RoundBox(new Vector3(0f, h / 2f, 0f), new Vector3(w, h, d), 6f, 0, Quaternion.identity);
        // front pockets
        m.RoundBox(new Vector3(-0.075f, 0.3f,   fz - 0.014f), new Vector3(0.11f, 0.22f, 0.03f), 5f, 0, Quaternion.identity);   // tall left
        m.RoundBox(new Vector3(0.072f,  0.39f,  fz - 0.01f),  new Vector3(0.12f, 0.07f, 0.022f), 5f, 0, Quaternion.identity);  // flap
        m.RoundBox(new Vector3(0.072f,  0.282f, fz - 0.014f), new Vector3(0.12f, 0.1f, 0.03f), 5f, 0, Quaternion.identity);    // right
        m.RoundBox(new Vector3(0f,      0.11f,  fz - 0.018f), new Vector3(0.28f, 0.15f, 0.04f), 5f, 0, Quaternion.identity);   // bottom
        m.RoundBox(new Vector3(0.085f,  0.075f, fz - 0.039f), new Vector3(0.05f, 0.03f, 0.003f), 3f, 2, Quaternion.identity);  // label
        // zips: across the bottom pocket, round the main compartment's top, and their pulls
        m.Ribbon(new List<Vector3> { new Vector3(-0.125f, 0.172f, fz - 0.039f), new Vector3(0.125f, 0.172f, fz - 0.039f) }, Vector3.back, 0.006f, 1);
        var top = new List<Vector3>();
        for (int i = 0; i <= 12; i++) { float t = i / 12f; top.Add(new Vector3(Mathf.Lerp(-w / 2f + 0.03f, w / 2f - 0.03f, t), h + 0.001f, 0f)); }
        m.Ribbon(top, Vector3.up, 0.006f, 1);
        m.Cylinder(new Vector3(-0.11f, 0.17f, fz - 0.042f), new Vector3(-0.11f, 0.13f, fz - 0.044f), 0.004f, 1, 8);
        m.Cylinder(new Vector3(0.0f, h + 0.002f, -0.01f), new Vector3(0.0f, h + 0.002f, -0.04f), 0.004f, 1, 8);
        m.Cylinder(new Vector3(0.072f, 0.355f, fz - 0.023f), new Vector3(0.072f, 0.33f, fz - 0.026f), 0.005f, 0, 8);   // flap loop
        // grab handle on top: a little arch
        Vector3 prev = new Vector3(-0.05f, h, 0.02f);
        for (int i = 1; i <= 6; i++)
        {
            float t = i / 6f;
            Vector3 next = new Vector3(Mathf.Lerp(-0.05f, 0.05f, t), h + 0.035f * Mathf.Sin(t * Mathf.PI), 0.02f);
            m.Cylinder(prev, next, 0.007f, 0, 8);
            prev = next;
        }

        Texture2D twill = GenTexture("Twill", 256, (u, v) => 0.88f + 0.12f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (u + v) * 40f)), false);
        Texture2D twillN = GenTexture("Twill_Normal", 256, (u, v) => 0.6f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (u + v) * 40f)) + 0.4f * TileNoise(u, v, 64, 4), true, 2.5f);
        Material fabric = TexturedMat("Backpack_Black", new Color(0.06f, 0.06f, 0.07f), 0.2f, twill, twillN, 0.05f, 0.4f);
        Material zips = Mat("Backpack_Zips", new Color(0.03f, 0.03f, 0.035f), 0.5f);
        Material label = Mat("Backpack_Label", new Color(0.55f, 0.55f, 0.55f), 0.2f);

        GameObject go = new GameObject("MyBackpack", typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(go, "Detail Props");
        go.transform.SetParent(parent, true);
        // leaning back: its top rests on the wall, its bottom a little out from it
        float back = d / 2f + h * Mathf.Sin(lean * Mathf.Deg2Rad) + 0.01f;
        go.transform.SetPositionAndRotation(new Vector3(spot.x, 0f, spot.z - back), Quaternion.Euler(lean, 0f, 0f));
        go.GetComponent<MeshFilter>().sharedMesh = m.Build("Prop_Backpack");
        go.GetComponent<MeshRenderer>().sharedMaterials = new[] { fabric, zips, label };
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(parent.gameObject) | StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
        BoxCollider col = go.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, h / 2f, 0f);
        col.size = new Vector3(w, h, d);
    }

    // Height of the duvet's top at (x, z) in world space, smoothed (so things lie on it, not in it).
    static Func<float, float, float> SurfaceHeight(Transform duvet, float fallback, int reach = 1)
    {
        const float cell = 0.02f;
        var top = new Dictionary<long, float>();
        long Key(int a, int b) => ((long)a << 32) ^ (uint)b;
        MeshFilter mf = duvet != null ? duvet.GetComponent<MeshFilter>() : null;
        if (mf != null && mf.sharedMesh != null)
        {
            Matrix4x4 toWorld = duvet.localToWorldMatrix;
            foreach (Vector3 lv in mf.sharedMesh.vertices)
            {
                Vector3 w = toWorld.MultiplyPoint3x4(lv);
                long k = Key(Mathf.FloorToInt(w.x / cell), Mathf.FloorToInt(w.z / cell));
                if (!top.TryGetValue(k, out float y) || w.y > y) top[k] = w.y;
            }
        }
        // Highest point within a cell of each cell, so creases don't poke through.
        float Peak(int a, int b)
        {
            float best = float.MinValue;
            for (int i = -reach; i <= reach; i++)
                for (int j = -reach; j <= reach; j++)
                    if (top.TryGetValue(Key(a + i, b + j), out float y) && y > best) best = y;
            return best > float.MinValue ? best : fallback;
        }
        return (x, z) =>
        {
            float fx = x / cell - 0.5f, fz = z / cell - 0.5f;
            int a = Mathf.FloorToInt(fx), b = Mathf.FloorToInt(fz);
            float tx = fx - a, tz = fz - b;
            return Mathf.Lerp(Mathf.Lerp(Peak(a, b), Peak(a + 1, b), tx), Mathf.Lerp(Peak(a, b + 1), Peak(a + 1, b + 1), tx), tz);
        };
    }

    // ======================================================================
    // Jacket hanging from the coat hook by the front door
    // ======================================================================
    // Hung up the way a real jacket is: by the little fabric hanging loop inside its collar, which you can
    // see as a ring over the hook's arm. The collar is pinched up to that loop, the shoulders slope steeply
    // away from it, the body and sleeves hang straight down, and the fabric falls in folds fanning out from
    // the loop. The hood hangs down the back, against the wall. The hook is a real one now too: a round
    // wall plate with an arm curving up at the tip.
    static void Jacket(Transform jacket, Transform hook)
    {
        // Where the wall is: the old hook box stuck out 5 cm from it; the new hook's origin is on the wall.
        MeshFilter hookMesh = hook.GetComponent<MeshFilter>();
        bool newHook = hookMesh != null && hookMesh.sharedMesh != null && hookMesh.sharedMesh.name == "Prop_CoatHook";
        Vector3 hp = hook.position;
        float wallX = newHook ? hp.x : hp.x - hook.lossyScale.x / 2f;   // the wall faces +X
        Vector3 wallPoint = new Vector3(wallX, hp.y, hp.z);

        // ---- the hook: wall plate, arm, upturned tip ----
        var hk = new PropMesh(1);
        hk.Cylinder(Vector3.zero, new Vector3(0.008f, 0f, 0f), 0.018f, 0);
        hk.Cylinder(new Vector3(0.006f, 0f, 0f), new Vector3(0.055f, 0.01f, 0f), 0.0065f, 0, 12);
        hk.Cylinder(new Vector3(0.053f, 0.008f, 0f), new Vector3(0.06f, 0.03f, 0f), 0.0065f, 0, 12);
        Use(hook, hk.Build("Prop_CoatHook"), new[] { Chrome }, wallPoint, null);

        // ---- the jacket, in flat coordinates: u along the wall (world Z), v down from the hook ----
        Vector3 pivot = wallPoint;
        const float loopX = 0.04f, loopY = -0.014f, loopR = 0.022f;     // the hanging loop, round the arm
        const float collarTop = loopY - loopR + 0.004f;
        float CollarD(Vector2 g)    => CapsuleSdf(g, new Vector2(0f, collarTop - 0.01f), new Vector2(0f, -0.13f), 0.035f);
        // shoulders: a curve bulging up and out from the neck to the shoulder (two joined segments),
        // so they round off like fabric draped over a shoulder instead of a straight, sharp slope
        float ShoulderD(Vector2 g, float s) => Mathf.Min(
            CapsuleSdf(g, new Vector2(s * 0.03f, collarTop - 0.025f), new Vector2(s * 0.12f, -0.085f), 0.055f),
            CapsuleSdf(g, new Vector2(s * 0.12f, -0.085f), new Vector2(s * 0.185f, -0.2f), 0.06f));
        float ChestD(Vector2 g)     => RoundBoxSdf(g, new Vector2(0f, -0.21f), new Vector2(0.14f, 0.1f), 0.08f);
        float BodyD(Vector2 g)      => RoundBoxSdf(g, new Vector2(0f, -0.54f), new Vector2(0.2f, 0.31f), 0.04f);
        float SleeveD(Vector2 g, float s) => CapsuleSdf(g, new Vector2(s * 0.2f, -0.26f), new Vector2(s * 0.215f, -0.78f), 0.055f);
        float Main(Vector2 g) => SmoothMin(SmoothMin(SmoothMin(CollarD(g), ChestD(g), 0.07f),
                                                     Mathf.Min(ShoulderD(g, -1f), ShoulderD(g, 1f)), 0.08f), BodyD(g), 0.08f);
        // sleeves blend into the shoulders smoothly too (no corner where they meet)
        float Outline(Vector2 g) => SmoothMin(Main(g), Mathf.Min(SleeveD(g, -1f), SleeveD(g, 1f)), 0.05f);
        float Puff(float d, float h) => h * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(-d / 0.05f));   // wide, soft roll at every edge

        // How far each point stands out from the wall.
        float Depth(Vector2 g)
        {
            float hang = Mathf.Clamp01(-g.y / 0.4f);
            float held = 0.035f * Mathf.Clamp01(1f - (collarTop - g.y) / 0.25f);   // the top is held off the wall by the hook
            float d = held + Puff(Main(g), 0.045f) * Mathf.Lerp(0.35f, 1f, hang)
                    + Puff(SleeveD(g, -1f), 0.035f) + Puff(SleeveD(g, 1f), 0.035f);
            // folds fanning down from the loop, deeper further down
            Vector2 fromLoop = g - new Vector2(0f, collarTop);
            float ang = Mathf.Atan2(fromLoop.x, -fromLoop.y), r = fromLoop.magnitude;
            float folds = 0.014f * Mathf.Clamp01(r / 0.35f) * (0.5f + 0.5f * Mathf.Sin(ang * 16f + 2.5f * Mathf.PerlinNoise(r * 4f, 1.3f)))
                        + Ridges(g.x * 2f + 7f, g.y * 2f) * 0.3f;
            return d + folds * Mathf.Clamp01(-Outline(g) / 0.03f);
        }

        var m = new PropMesh(2);   // 0 = jacket fabric, 1 = zips
        m.Grid(-0.32f, 0.32f, -0.9f, 0.02f, 0.006f, 0, (u, v) =>
        {
            Vector2 g = new Vector2(u, v);
            float edge = Outline(g);
            if (edge > 0.007f) return null;
            if (edge > 0f)
            {
                // pull the edge points onto the outline: a smooth edge, not grid steps
                const float e = 0.001f;
                Vector2 grad = new Vector2(Outline(g + new Vector2(e, 0f)) - Outline(g - new Vector2(e, 0f)),
                                           Outline(g + new Vector2(0f, e)) - Outline(g - new Vector2(0f, e)));
                g -= grad.normalized * edge;
            }
            return new Vector3(Depth(g) + 0.002f, g.y, g.x);          // out from the wall, down, along
        });

        // The hanging loop: a fabric ring round the hook's arm, facing the room.
        var loop = new List<Vector3>();
        for (int i = 0; i <= 28; i++)
        {
            float t = i / 28f * Mathf.PI * 2f;
            loop.Add(new Vector3(loopX, loopY + loopR * Mathf.Sin(t), loopR * Mathf.Cos(t)));
        }
        m.Ribbon(loop, Vector3.right, 0.009f, 0);

        // Front zip, and the two slanted pocket zips.
        Vector3 OnFront(Vector2 g, float lift) => new Vector3(Depth(g) + 0.002f + lift, g.y, g.x);
        m.Ribbon(Line(new Vector2(0f, -0.15f), new Vector2(0f, -0.84f), 50, g => OnFront(g, 0.002f)), Vector3.right, 0.012f, 1);
        foreach (float s in new[] { -1f, 1f })
            m.Ribbon(Line(new Vector2(s * 0.09f, -0.5f), new Vector2(s * 0.13f, -0.66f), 12, g => OnFront(g, 0.002f)), Vector3.right, 0.008f, 1);

        Texture2D twill = GenTexture("Twill", 256, (u, v) => 0.88f + 0.12f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (u + v) * 40f)), false);
        Texture2D twillN = GenTexture("Twill_Normal", 256, (u, v) => 0.6f * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (u + v) * 40f)) + 0.4f * TileNoise(u, v, 64, 4), true, 2.5f);
        Material fabric = TexturedMat("Jacket", new Color(0.10f, 0.10f, 0.14f), 0.15f, twill, twillN, 0.08f, 0.5f);
        Use(jacket, m.Build("Prop_Jacket"), new[] { fabric, ZipMetal }, pivot, null);
    }

    // ======================================================================
    // Bathroom: toilet and sink
    // ======================================================================
    static Material Ceramic => Mat("Ceramic", new Color(0.95f, 0.95f, 0.94f), 0.88f);
    static Material Chrome  => Mat("Chrome",  new Color(0.86f, 0.87f, 0.89f), 0.93f, 1f);
    static Material ZipMetal => Mat("Zip_Metal", new Color(0.2f, 0.2f, 0.22f), 0.55f, 0.6f);

    static void Toilet(Transform bowl, Transform tank)
    {
        // Bowl: pivot at the old box's centre (0.4 m tall), the front of the bowl toward +Z.
        // Rings from the floor up: a narrow foot, swelling into the egg-shaped bowl, over the rim and down inside.
        const float n = 2.4f, tp = 0.22f;   // slightly squarish egg, narrower at the front
        var m = new PropMesh(2);   // 0 = ceramic + seat, 1 = chrome hinges
        m.Loft(new[] {
            R(-0.2f, 0f, 0f, n, 0f, -0.02f, tp), R(-0.2f, 0.11f, 0.15f, n, 0f, -0.02f, tp), R(-0.19f, 0.115f, 0.155f, n, 0f, -0.02f, tp),
            R(-0.06f, 0.12f, 0.165f, n, 0f, -0.01f, tp), R(0.04f, 0.15f, 0.2f, n, 0f, 0.02f, tp), R(0.12f, 0.172f, 0.228f, n, 0f, 0.03f, tp),
            R(0.165f, 0.178f, 0.235f, n, 0f, 0.03f, tp), R(0.176f, 0.176f, 0.233f, n, 0f, 0.03f, tp),
            R(0.176f, 0.15f, 0.205f, n, 0f, 0.03f, tp), R(0.12f, 0.125f, 0.17f, n, 0f, 0.035f, tp), R(0.02f, 0.08f, 0.11f, n, 0f, 0.05f, tp),
            R(-0.02f, 0.05f, 0.07f, n, 0f, 0.05f, tp), R(-0.02f, 0f, 0f, n, 0f, 0.05f, tp) }, 64, 0, Matrix4x4.identity);
        // Seat, with the lid closed on top of it.
        m.Loft(new[] {
            R(0.176f, 0f, 0f, n, 0f, 0.03f, tp), R(0.176f, 0.17f, 0.228f, n, 0f, 0.03f, tp), R(0.18f, 0.18f, 0.238f, n, 0f, 0.03f, tp),
            R(0.19f, 0.18f, 0.238f, n, 0f, 0.03f, tp), R(0.192f, 0.172f, 0.23f, n, 0f, 0.03f, tp), R(0.196f, 0.176f, 0.234f, n, 0f, 0.03f, tp),
            R(0.206f, 0.174f, 0.232f, n, 0f, 0.03f, tp), R(0.214f, 0.15f, 0.205f, n, 0f, 0.03f, tp), R(0.217f, 0.08f, 0.11f, n, 0f, 0.03f, tp),
            R(0.218f, 0f, 0f, n, 0f, 0.03f, tp) }, 64, 0, Matrix4x4.identity);
        foreach (float s in new[] { -1f, 1f })
            m.Cylinder(new Vector3(s * 0.1f, 0.2f, -0.19f), new Vector3(s * 0.06f, 0.2f, -0.19f), 0.011f, 1);
        Use(bowl, m.Build("Prop_ToiletBowl"), new[] { Ceramic, Chrome }, bowl.position, new Vector3(0.36f, 0.4f, 0.5f));

        // Cistern: a rounded box with a slightly bigger lid, and a round dual-flush button on top.
        var c = new PropMesh(2);
        const float tn = 6f;
        c.Loft(new[] {
            R(-0.2f, 0f, 0f, tn), R(-0.2f, 0.17f, 0.082f, tn), R(-0.195f, 0.18f, 0.09f, tn), R(0.18f, 0.18f, 0.09f, tn),
            R(0.186f, 0.176f, 0.086f, tn), R(0.188f, 0.186f, 0.095f, tn), R(0.2f, 0.187f, 0.096f, tn), R(0.212f, 0.185f, 0.094f, tn),
            R(0.216f, 0.172f, 0.082f, tn), R(0.216f, 0f, 0f, tn) }, 64, 0, Matrix4x4.identity);
        c.Cylinder(new Vector3(0f, 0.214f, 0.005f), new Vector3(0f, 0.222f, 0.005f), 0.03f, 1);
        c.RoundBox(new Vector3(0f, 0.2225f, 0.005f), new Vector3(0.003f, 0.002f, 0.058f), 4f, 0, Quaternion.identity);   // the split between the two buttons
        Use(tank, c.Build("Prop_ToiletTank"), new[] { Ceramic, Chrome }, tank.position, new Vector3(0.36f, 0.4f, 0.18f));
    }

    static void BathroomSink(Transform sink, Transform pipe, Transform tap)
    {
        // Basin: pivot at the old box's centre; its back (+X) is flat against the tiled wall.
        // Rings from underneath up: rounded underside, the outside, over the rim, down into the bowl.
        Vector3 s = sink.position;
        var m = new PropMesh(1);
        const float outer = 4f, inner = 3f, ic = -0.02f;   // the bowl sits a bit toward the room, leaving room for the tap
        m.Loft(new[] {
            R(-0.095f, 0f, 0f, outer), R(-0.095f, 0.11f, 0.13f, outer), R(-0.085f, 0.15f, 0.16f, outer), R(-0.055f, 0.185f, 0.19f, outer),
            R(-0.01f, 0.2f, 0.2f, outer), R(0.07f, 0.2f, 0.2f, outer), R(0.078f, 0.196f, 0.196f, outer), R(0.08f, 0.186f, 0.186f, outer),
            R(0.078f, 0.172f, 0.17f, inner, ic), R(0.07f, 0.162f, 0.16f, inner, ic), R(0.03f, 0.148f, 0.148f, inner, ic),
            R(-0.02f, 0.122f, 0.122f, inner, ic), R(-0.05f, 0.08f, 0.08f, inner, ic), R(-0.062f, 0.03f, 0.03f, inner, ic),
            R(-0.064f, 0f, 0f, inner, ic) }, 72, 0, Matrix4x4.identity);
        Use(sink, m.Build("Prop_BathSink"), new[] { Ceramic }, s, new Vector3(0.4f, 0.17f, 0.4f));

        // Plug, tailpiece, chrome bottle trap and the pipe back into the wall.
        if (pipe != null)
        {
            Vector3 p = pipe.position;
            Vector3 L(float x, float y) => new Vector3(s.x + x, s.y + y, s.z) - p;
            var t = new PropMesh(1);
            t.Cylinder(L(ic, -0.065f), L(ic, -0.06f), 0.022f, 0);                   // plug
            t.Cylinder(L(ic, -0.065f), L(ic, -0.21f), 0.016f, 0);                   // tailpiece
            t.Loft(new[] { R(0f, 0f, 0f), R(0f, 0.022f, 0.022f), R(0.006f, 0.03f, 0.03f), R(0.1f, 0.03f, 0.03f), R(0.11f, 0.024f, 0.024f), R(0.11f, 0f, 0f) },
                   24, 0, Matrix4x4.Translate(L(ic, -0.33f)));                      // the bottle
            t.Cylinder(L(ic, -0.26f), L(0.2f, -0.26f), 0.016f, 0);                  // arm to the wall
            t.Cylinder(L(0.185f, -0.26f), L(0.2f, -0.26f), 0.035f, 0);              // cover plate on the wall
            Use(pipe, t.Build("Prop_SinkTrap"), new[] { Chrome }, p, null);
        }

        // Single-lever mixer tap on the rim behind the bowl.
        if (tap != null)
        {
            Vector3 p = tap.position;
            Vector3 L(float x, float y) => new Vector3(s.x + x, s.y + y, s.z) - p;
            const float tx = 0.176f, rim = 0.08f;                                  // on the rim, just in front of the tiles
            var t = new PropMesh(1);
            t.Cylinder(L(tx, rim), L(tx, rim + 0.008f), 0.024f, 0);                 // collar
            t.Cylinder(L(tx, rim), L(tx, rim + 0.075f), 0.021f, 0);                 // body
            t.Cylinder(L(tx, rim + 0.055f), L(0.05f, rim + 0.05f), 0.01f, 0);       // spout
            t.Cylinder(L(0.048f, rim + 0.056f), L(0.048f, rim + 0.035f), 0.012f, 0); // aerator, pointing down
            t.RoundBox(L(tx + 0.02f, rim + 0.082f), new Vector3(0.07f, 0.008f, 0.014f), 4f, 0, Quaternion.Euler(0f, 0f, -12f)); // lever
            Use(tap, t.Build("Prop_BathTap"), new[] { Chrome }, p, null);
        }
    }

    // ======================================================================
    // Shared helpers
    // ======================================================================

    // Puts a new mesh on an existing object (which keeps its name, collider and any scripts):
    // moved to 'position', unrotated and unscaled (the mesh has the real size). A box collider keeps 'colliderSize'.
    static void Use(Transform t, Mesh mesh, Material[] mats, Vector3 position, Vector3? colliderSize)
    {
        Undo.RecordObject(t, "Detail Props");
        t.position = position;
        t.rotation = Quaternion.identity;
        t.localScale = Vector3.one;
        MeshFilter mf = t.GetComponent<MeshFilter>();
        MeshRenderer mr = t.GetComponent<MeshRenderer>();
        Undo.RecordObject(mf, "Detail Props"); Undo.RecordObject(mr, "Detail Props");
        mf.sharedMesh = mesh;
        mr.sharedMaterials = mats;
        Collider col = t.GetComponent<Collider>();
        if (col is BoxCollider box && colliderSize.HasValue)
        {
            Undo.RecordObject(box, "Detail Props");
            box.center = Vector3.zero;
            box.size = colliderSize.Value;
        }
        else if (col != null && !colliderSize.HasValue) Undo.DestroyObjectImmediate(col);
    }

    static PropMesh.Ring R(float y, float hx, float hz, float n = 2f, float cx = 0f, float cz = 0f, float taper = 0f)
        => new PropMesh.Ring { y = y, hx = hx, hz = hz, n = n, cx = cx, cz = cz, taper = taper };

    // 'count' points evenly along a straight line in garment coordinates, placed in 3D by 'place'.
    static List<Vector3> Line(Vector2 a, Vector2 b, int count, Func<Vector2, Vector3> place)
    {
        var pts = new List<Vector3>(count);
        for (int i = 0; i < count; i++) pts.Add(place(Vector2.Lerp(a, b, i / (count - 1f))));
        return pts;
    }

    // ---- 2D shapes: distance to the edge (negative inside) ----
    static float RoundBoxSdf(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + Vector2.one * r;
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }
    static float EllipseSdf(Vector2 p, Vector2 c, Vector2 radii)
    {
        Vector2 d = new Vector2((p.x - c.x) / radii.x, (p.y - c.y) / radii.y);
        return (d.magnitude - 1f) * Mathf.Min(radii.x, radii.y);
    }
    static float CapsuleSdf(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
        return (pa - ba * h).magnitude - r;
    }
    static float SmoothMin(float a, float b, float k)
    {
        float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
        return Mathf.Lerp(b, a, h) - k * h * (1f - h);
    }

    // Long thin creases running in a few directions (0 .. ~0.03 m).
    static float Ridges(float a, float b)
    {
        float sum = 0f;
        float[] angles = { 15f, 80f, 135f };
        for (int k = 0; k < angles.Length; k++)
        {
            float rad = angles[k] * Mathf.Deg2Rad;
            float u = a * Mathf.Cos(rad) + b * Mathf.Sin(rad), v = -a * Mathf.Sin(rad) + b * Mathf.Cos(rad);
            float noise = Mathf.PerlinNoise(u * 1.3f + k * 13f + 40f, v * 6.5f + k * 7f + 40f);
            float ridge = 1f - Mathf.Abs(2f * noise - 1f);
            sum += Mathf.Pow(ridge, 5f) * Mathf.PerlinNoise(a * 1.4f + k * 3f + 40f, b * 1.4f + 40f);
        }
        return 0.012f * sum;
    }

    // ---- Textures drawn in code ----

    // Smooth random-looking values (0..1) that repeat seamlessly across the texture's edges.
    static float TileNoise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float Hash(int a, int b)
        {
            a = ((a % period) + period) % period; b = ((b % period) + period) % period;
            uint h = (uint)(a * 374761393 + b * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xffffff) / 16777215f;
        }
        return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0), Hash(x0 + 1, y0), fx), Mathf.Lerp(Hash(x0, y0 + 1), Hash(x0 + 1, y0 + 1), fx), fy);
    }

    // Draws a repeating texture from 'value' (0..1) and saves it as Assets/Textures/Room/Gen_<name>.png
    // (only the first time). As a normal map, 'value' is a height and 'strength' how bumpy it looks.
    static Texture2D GenTexture(string name, int size, Func<float, float, float> value, bool normalMap, float strength = 2f)
    {
        string path = $"{GenTextureFolder}/Gen_{name}.png";
        if (!File.Exists(path))
        {
            var h = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    h[y * size + x] = value(x / (float)size, y / (float)size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (normalMap)
                    {
                        float dx = h[y * size + (x + 1) % size] - h[y * size + (x - 1 + size) % size];
                        float dy = h[((y + 1) % size) * size + x] - h[((y - 1 + size) % size) * size + x];
                        Vector3 nrm = new Vector3(-dx * strength, -dy * strength, 1f).normalized * 0.5f + Vector3.one * 0.5f;
                        px[y * size + x] = new Color(nrm.x, nrm.y, nrm.z, 1f);
                    }
                    else
                    {
                        float g = Mathf.Clamp01(h[y * size + x]);
                        px[y * size + x] = new Color(g, g, g, 1f);
                    }
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, normalMap);
            tex.SetPixels32(px);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.maxTextureSize = 512;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // A material with a (greyscale) pattern texture and/or a bump texture, repeating every 'metres'.
    // The colour stays the material's own, so you can still change it in the Inspector.
    static Material TexturedMat(string name, Color color, float smoothness, Texture2D pattern, Texture2D bumps, float metres, float bumpiness)
    {
        Material mat = Mat(name, color, smoothness);
        if (pattern != null) mat.SetTexture("_BaseMap", pattern);
        if (bumps != null)
        {
            mat.SetTexture("_BumpMap", bumps);
            mat.SetFloat("_BumpScale", bumpiness);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetTextureScale("_BaseMap", Vector2.one / metres);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ======================================================================
    // A small mesh builder: lofts (rings stacked up), grids (cloth), ribbons (zips, strings)
    // ======================================================================
    class PropMesh
    {
        public struct Ring { public float y, hx, hz, n, cx, cz, taper; }

        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int>[] subs;

        public PropMesh(int submeshes)
        {
            subs = new List<int>[submeshes];
            for (int i = 0; i < submeshes; i++) subs[i] = new List<int>();
        }

        // Rings stacked along Y (each a rounded rectangle: n = 2 is an ellipse, higher is boxier;
        // taper > 0 narrows the +Z end), joined into a skin, then placed by 'place'. A ring of size 0 closes it.
        public void Loft(IList<Ring> rings, int seg, int sub, Matrix4x4 place, Func<Vector3, Vector3> warp = null)
        {
            int start = verts.Count, w = seg + 1;
            float along = 0f;
            for (int i = 0; i < rings.Count; i++)
            {
                Ring r = rings[i];
                if (i > 0) along += Mathf.Abs(r.y - rings[i - 1].y) + Mathf.Abs(r.hx - rings[i - 1].hx);
                float perimeter = 2f * Mathf.PI * Mathf.Sqrt((r.hx * r.hx + r.hz * r.hz) / 2f);
                for (int k = 0; k <= seg; k++)
                {
                    float a = 2f * Mathf.PI * k / seg, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    float px = r.hx * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / r.n);
                    float pz = r.hz * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / r.n);
                    if (r.hz > 0f) px *= 1f - r.taper * pz / r.hz;
                    Vector3 p = new Vector3(r.cx + px, r.y, r.cz + pz);
                    if (warp != null) p = warp(p);
                    verts.Add(place.MultiplyPoint3x4(p));
                    uvs.Add(new Vector2(perimeter * k / seg, along));
                }
            }
            for (int i = 0; i < rings.Count - 1; i++)
                for (int k = 0; k < seg; k++)
                {
                    int a = start + i * w + k, b = a + 1, c = a + w, d = c + 1;
                    subs[sub].AddRange(new[] { a, c, b, b, c, d });
                }
        }

        // A round rod from a to b, with flat ends.
        public void Cylinder(Vector3 a, Vector3 b, float radius, int sub, int seg = 20)
        {
            float len = Vector3.Distance(a, b);
            Matrix4x4 place = Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, b - a), Vector3.one);
            Loft(new[] { R(0f, 0f, 0f), R(0f, radius, radius), R(len, radius, radius), R(len, 0f, 0f) }, seg, sub, place);
        }

        // A box with softened corners ('n' as in Loft), centred on 'centre'.
        public void RoundBox(Vector3 centre, Vector3 size, float n, int sub, Quaternion rot)
        {
            float hx = size.x / 2f, hy = size.y / 2f, hz = size.z / 2f, e = Mathf.Min(0.004f, hy * 0.5f);
            Matrix4x4 place = Matrix4x4.TRS(centre, rot, Vector3.one);
            Loft(new[] { R(-hy, 0f, 0f, n), R(-hy, hx - e, hz - e, n), R(-hy + e, hx, hz, n),
                         R(hy - e, hx, hz, n), R(hy, hx - e, hz - e, n), R(hy, 0f, 0f, n) }, 24, sub, place);
        }

        // A sheet over a grid of (a, b) points 'step' apart; 'place' returns null where there's nothing.
        // Its front faces +Y when a = X and b = Z, and +X when a = Z and b = Y.
        public void Grid(float a0, float a1, float b0, float b1, float step, int sub, Func<float, float, Vector3?> place)
        {
            int na = Mathf.CeilToInt((a1 - a0) / step) + 1, nb = Mathf.CeilToInt((b1 - b0) / step) + 1;
            int start = verts.Count;
            var ok = new bool[na * nb];
            for (int j = 0; j < nb; j++)
                for (int i = 0; i < na; i++)
                {
                    float a = Mathf.Lerp(a0, a1, i / (na - 1f)), b = Mathf.Lerp(b0, b1, j / (nb - 1f));
                    Vector3? p = place(a, b);
                    ok[j * na + i] = p.HasValue;
                    verts.Add(p ?? Vector3.zero);
                    uvs.Add(new Vector2(a, b));
                }
            for (int j = 0; j < nb - 1; j++)
                for (int i = 0; i < na - 1; i++)
                {
                    int p = j * na + i, q = p + 1, rr = p + na + 1, t = p + na;
                    if (ok[p] && ok[t] && ok[rr]) subs[sub].AddRange(new[] { start + p, start + t, start + rr });
                    if (ok[p] && ok[rr] && ok[q]) subs[sub].AddRange(new[] { start + p, start + rr, start + q });
                }
        }

        // A flat strip 'width' wide following the points, facing 'up'.
        public void Ribbon(List<Vector3> pts, Vector3 up, float width, int sub)
        {
            int start = verts.Count;
            float along = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 dir = (pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(dir, up).normalized * (width / 2f);
                if (i > 0) along += Vector3.Distance(pts[i], pts[i - 1]);
                verts.Add(pts[i] - side); uvs.Add(new Vector2(0f, along));
                verts.Add(pts[i] + side); uvs.Add(new Vector2(width, along));
            }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                int l = start + i * 2, r = l + 1, ln = l + 2, rn = l + 3;
                subs[sub].AddRange(new[] { l, r, ln, r, rn, ln });
            }
        }

        // Makes the mesh (with lightmap UVs) and saves it in Assets/Models/Generated, replacing an older one.
        public Mesh Build(string name)
        {
            // Keep only the points some triangle uses (the cloth grids leave the rest behind).
            var remap = new Dictionary<int, int>();
            var usedVerts = new List<Vector3>(); var usedUvs = new List<Vector2>();
            var newSubs = new List<int>[subs.Length];
            for (int i = 0; i < subs.Length; i++)
            {
                newSubs[i] = new List<int>(subs[i].Count);
                foreach (int old in subs[i])
                {
                    if (!remap.TryGetValue(old, out int idx))
                    {
                        idx = usedVerts.Count; remap[old] = idx;
                        usedVerts.Add(verts[old]); usedUvs.Add(uvs[old]);
                    }
                    newSubs[i].Add(idx);
                }
            }
            var mesh = new Mesh { name = name };
            if (usedVerts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(usedVerts);
            mesh.SetUVs(0, usedUvs);
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(newSubs[i], i);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(mesh);
            string path = $"{PropMeshFolder}/{name}.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
    }
}
