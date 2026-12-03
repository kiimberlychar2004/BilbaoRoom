// PhotoTextures.cs
// Editor-only helper: adds the menu item  Bilbao > Apply Photo Textures
//
// The textures in Assets/Textures/Room were cropped from my real photos of the room
// (oak from the bathroom door, granite from the kitchen counter, the window view, ...),
// or drawn in code using colours sampled from those photos (floor planks, wall tiles, cork).
//
// One click:
//   1. Puts each texture on its material in Assets/Materials/Room.
//   2. Gives every textured box in the room "real-size" texture mapping.
//      The room is built from stretched cubes, and a normal cube squeezes its texture onto each face,
//      so a 5.5 m floor and a 0.5 m drawer would show the same number of planks.
//      Here each box gets its own cube mesh whose texture coordinates are in METRES, and each
//      material says how many metres one copy of its texture covers - so planks, grain and tiles
//      are the same real size everywhere.
//
// Rebuilding the block-out (Bilbao > Build Block-out) puts plain cubes back: just run this again.

using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class PhotoTextures
{
    const string TextureFolder  = "Assets/Textures/Room";
    const string MaterialFolder = "Assets/Materials/Room";
    const string MeshFolder     = "Assets/Models/Generated";

    // Material name -> texture file, and how many metres one copy of the texture covers (across, up).
    struct Look { public string texture; public Vector2 metres; }
    static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
    {
        { "Oak",       new Look { texture = "Oak",       metres = new Vector2(0.6f, 1.2f) } },  // grain runs up
        { "FloorWood", new Look { texture = "FloorWood", metres = new Vector2(1.2f, 0.8f) } },  // 4 planks, 20 cm wide
        { "Granite",   new Look { texture = "Granite",   metres = new Vector2(0.5f, 0.25f) } },
        { "Cork",      new Look { texture = "Cork",      metres = new Vector2(0.4f, 0.4f) } },
        { "Tile",      new Look { texture = "Tile",      metres = new Vector2(1.0f, 0.5f) } },  // 50 x 25 cm tiles
    };

    [MenuItem("Bilbao/Apply Photo Textures")]
    public static void Apply()
    {
        // ---- 1. Textures onto materials ----
        var tiled = new HashSet<Material>();
        foreach (var pair in Looks)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/{pair.Key}.mat");
            Texture2D tex = LoadTexture(pair.Value.texture, TextureWrapMode.Repeat);
            if (mat == null || tex == null) continue;

            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white); // the texture carries the colour now
            mat.SetTextureScale("_BaseMap", new Vector2(1f / pair.Value.metres.x, 1f / pair.Value.metres.y));
            EditorUtility.SetDirty(mat);
            tiled.Add(mat);
        }

        // The view outside the window: one photo, not repeated. It glows a little so it reads as daylight.
        Material sky = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/SkyView.mat");
        Texture2D view = LoadTexture("WindowView", TextureWrapMode.Clamp);
        if (sky != null && view != null)
        {
            sky.SetTexture("_BaseMap", view);
            sky.SetColor("_BaseColor", Color.white);
            sky.SetTexture("_EmissionMap", view);
            sky.SetColor("_EmissionColor", Color.white * 0.9f);
            sky.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(sky);
        }
        AssetDatabase.SaveAssets();

        // ---- 2. Real-size texture mapping on every textured box ----
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        if (!AssetDatabase.IsValidFolder(MeshFolder)) Directory.CreateDirectory(MeshFolder);

        // Make the view panel outside the window the same shape as the photo, so it isn't stretched.
        Transform viewPanel = FindByName(room.transform, "View_Placeholder");
        if (viewPanel != null && view != null)
        {
            Undo.RecordObject(viewPanel, "Apply Photo Textures");
            Vector3 scale = viewPanel.localScale;
            scale.x = scale.y * view.width / view.height;
            viewPanel.localScale = scale;
        }

        int changed = 0;
        var meshCache = new Dictionary<string, Mesh>();
        foreach (MeshRenderer r in room.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!tiled.Contains(r.sharedMaterial)) continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            // Only cubes: the built-in one, or one this tool made earlier.
            bool cube = mf.sharedMesh.name == "Cube" || mf.sharedMesh.name.StartsWith("MetreCube_");
            if (!cube) continue;

            Vector3 size = r.transform.lossyScale;
            Undo.RecordObject(mf, "Apply Photo Textures");
            mf.sharedMesh = MetreCube(size, meshCache);
            changed++;
        }
        AssetDatabase.SaveAssets();

        // Rounded edges on the furniture (RoundedEdges.cs), so every "Add ..." menu keeps them.
        int rounded = RoundedEdges.Apply(room);
        // Real cloth shapes for the duvet, pillow and pink blanket (SoftFurnishings.cs).
        SoftFurnishings.Apply(room);
        // Real reflections in the bathroom mirror and the wardrobe door mirror (Mirrors.cs).
        Mirrors.Apply(room);
        // Real shapes + fabric textures for the jacket, hoodie, suitcases, toilet and sink (BlockoutBuilder.Props.cs).
        BlockoutBuilder.DetailProps(room);

        EditorSceneManager.MarkSceneDirty(room.scene);
        EditorSceneManager.SaveScene(room.scene);
        Debug.Log($"Photo textures applied: {tiled.Count} materials, {changed} boxes given real-size mapping, {rounded} rounded.");
    }

    static Texture2D LoadTexture(string name, TextureWrapMode wrap)
    {
        string path = $"{TextureFolder}/{name}.jpg";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogWarning("Missing texture: " + path); return null; }

        // Small, repeating, with mipmaps: light enough for phones.
        if (importer.wrapMode != wrap || importer.maxTextureSize != 1024 || !importer.mipmapEnabled)
        {
            importer.wrapMode = wrap;
            importer.maxTextureSize = 1024;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4; // keeps the floor sharp at low angles
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // A 1x1x1 cube (so the object's scale still sets its size) whose texture coordinates are in metres
    // for a box of the given size. Same-sized boxes share one mesh. Saved as an asset so it stays in the scene.
    static Mesh MetreCube(Vector3 size, Dictionary<string, Mesh> cache)
    {
        string key = $"MetreCube_{size.x:0.###}x{size.y:0.###}x{size.z:0.###}";
        if (cache.TryGetValue(key, out Mesh cached)) return cached;

        string path = $"{MeshFolder}/{key}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = BuildMetreCube(size);
            mesh.name = key;
            // Second set of coordinates for baked lighting, so the lightmapper doesn't use the repeating ones.
            Unwrapping.GenerateSecondaryUVSet(mesh);
            AssetDatabase.CreateAsset(mesh, path);
        }
        cache[key] = mesh;
        return mesh;
    }

    static Mesh BuildMetreCube(Vector3 s)
    {
        var verts = new List<Vector3>(); var normals = new List<Vector3>();
        var uvs = new List<Vector2>(); var tris = new List<int>();

        // Each face: its outward direction, and the two directions the texture runs along it.
        // Walls and fronts: texture "up" = world up (wood grain runs vertically, tiles stay level).
        // Tops and bottoms: texture "across" runs along Z, so floor planks point toward the window as in the photos.
        void Face(Vector3 n, Vector3 u, Vector3 v)
        {
            int start = verts.Count;
            Vector3 c = n * 0.5f;
            Vector3[] corners = { c - u * 0.5f - v * 0.5f, c + u * 0.5f - v * 0.5f, c + u * 0.5f + v * 0.5f, c - u * 0.5f + v * 0.5f };
            foreach (Vector3 p in corners)
            {
                verts.Add(p);
                normals.Add(n);
                // Position along u and v, converted to metres using the box's size.
                uvs.Add(new Vector2(Vector3.Dot(p, u) * Vector3.Dot(Abs(u), s), Vector3.Dot(p, v) * Vector3.Dot(Abs(v), s)));
            }
            // Wind the triangles so they face outward.
            // (Unity draws a triangle's front where cross(b - a, c - a) points.)
            if (Vector3.Dot(Vector3.Cross(u, v), n) > 0) tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            else                                         tris.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
        }

        Face(Vector3.right,   Vector3.back,    Vector3.up);
        Face(Vector3.left,    Vector3.forward, Vector3.up);
        Face(Vector3.forward, Vector3.right,   Vector3.up);
        Face(Vector3.back,    Vector3.left,    Vector3.up);
        Face(Vector3.up,      Vector3.forward, Vector3.right);
        Face(Vector3.down,    Vector3.forward, Vector3.left);

        var mesh = new Mesh();
        mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        return mesh;
    }

    static Transform FindByName(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
