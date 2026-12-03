// RoundedEdges.cs
// Editor-only helper: adds the menu item  Bilbao > Round Furniture Edges
// (it also runs automatically at the end of Bilbao > Apply Photo Textures, so every "Add ..." menu keeps it).
//
// Real furniture never has razor-sharp edges: they're rounded off by a few millimetres, and that thin
// curve catches the light. It's a big part of why a room built from plain cubes looks "boxy".
// This swaps each furniture box's cube for one with rounded edges (about 1 cm, less on thin panels),
// keeping the real-size texture mapping from PhotoTextures.cs, plus lightmap UVs for baked lighting.
//
// Left alone: walls, floor and ceiling (they meet other walls, so a rounded edge would show a groove),
// glass and mirrors, paper-thin pieces, and boxes whose photo texture is stretched over the whole face.
// Same-sized boxes share one mesh, saved in Assets/Models/Generated (RoundCube_...).

using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class RoundedEdges
{
    const string MeshFolder = "Assets/Models/Generated";
    const float MaxRadius   = 0.012f;   // metres
    const int   Steps       = 2;        // segments in each half of the curve (the neighbouring face does the other half)

    [MenuItem("Bilbao/Round Furniture Edges")]
    public static void RunFromMenu()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        int n = Apply(room);
        EditorSceneManager.MarkSceneDirty(room.scene);
        EditorSceneManager.SaveScene(room.scene);
        Debug.Log($"Rounded the edges of {n} boxes.");
    }

    // Returns how many boxes were changed. Doesn't save the scene (the caller does).
    public static int Apply(GameObject room)
    {
        if (!AssetDatabase.IsValidFolder(MeshFolder)) Directory.CreateDirectory(MeshFolder);
        var cache = new Dictionary<string, Mesh>();
        int changed = 0;
        foreach (MeshRenderer r in room.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            string meshName = mf.sharedMesh.name;
            bool builtInCube = meshName == "Cube";
            if (!builtInCube && !meshName.StartsWith("MetreCube_") && !meshName.StartsWith("RoundCube_")) continue;
            if (Skip(r, builtInCube)) continue;

            Vector3 s = r.transform.lossyScale;
            s = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            float minSide = Mathf.Min(s.x, Mathf.Min(s.y, s.z));
            if (minSide < 0.01f) continue;                       // paper-thin: nothing to round
            float radius = Mathf.Min(MaxRadius, minSide * 0.3f);

            Mesh mesh = RoundCube(s, radius, cache);
            if (mf.sharedMesh == mesh) continue;
            Undo.RecordObject(mf, "Round Furniture Edges");
            mf.sharedMesh = mesh;
            changed++;
        }
        AssetDatabase.SaveAssets();
        return changed;
    }

    static bool Skip(MeshRenderer r, bool builtInCube)
    {
        for (Transform t = r.transform; t != null; t = t.parent)
            if (t.name == "Structure") return true;
        string n = r.name;
        if (n.StartsWith("Wall") || n.StartsWith("Tiles") || n.StartsWith("Floor") || n.StartsWith("Ceiling") ||
            n.StartsWith("Entry_AboveDoor") || n.StartsWith("Countertop_") || n == "View_Placeholder" || n == "Glass" || n.Contains("Mirror"))
            return true;
        Material m = r.sharedMaterial;
        if (m == null) return true;
        if (m.name == "Glass" || m.name == "Mirror" || m.name.StartsWith("Plastic_Clear")) return true;
        // A built-in cube with a picture on it shows the whole picture on each face (clothes prints, photos):
        // changing its texture coordinates would change the picture, so leave those.
        if (builtInCube && m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) return true;
        return false;
    }

    static Mesh RoundCube(Vector3 s, float radius, Dictionary<string, Mesh> cache)
    {
        string key = $"RoundCube_{s.x:0.###}x{s.y:0.###}x{s.z:0.###}_r{radius * 1000f:0.#}mm";
        if (cache.TryGetValue(key, out Mesh cached)) return cached;
        string path = $"{MeshFolder}/{key}.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = Build(s, radius);
            mesh.name = key;
            Unwrapping.GenerateSecondaryUVSet(mesh);   // lightmap UVs
            AssetDatabase.CreateAsset(mesh, path);
        }
        cache[key] = mesh;
        return mesh;
    }

    // A 1x1x1 cube (the object's scale still sets its size) with rounded edges of 'radius' metres
    // once scaled to size s. Works in metres, then divides by s at the end.
    // Each face is a grid; points near its border are pushed onto a curve around the inner box
    // (the box shrunk by the radius), so neighbouring faces meet smoothly at the 45-degree line.
    static Mesh Build(Vector3 s, float radius)
    {
        var verts = new List<Vector3>(); var normals = new List<Vector3>();
        var uvs = new List<Vector2>(); var tris = new List<int>();
        Vector3 half = s * 0.5f;
        Vector3 inner = half - Vector3.one * radius;

        float[] Samples(float h, float inn)
        {
            var list = new List<float>();
            for (int k = Steps; k >= 0; k--) list.Add(-inn - radius * Mathf.Tan(Mathf.Deg2Rad * 45f * k / Steps));
            for (int k = 0; k <= Steps; k++) list.Add( inn + radius * Mathf.Tan(Mathf.Deg2Rad * 45f * k / Steps));
            return list.ToArray();
        }

        // Same faces and texture directions as PhotoTextures.BuildMetreCube, so the wood grain matches.
        void Face(Vector3 n, Vector3 u, Vector3 v)
        {
            float[] su = Samples(Along(half, u), Along(inner, u));
            float[] sv = Samples(Along(half, v), Along(inner, v));
            int start = verts.Count, cols = su.Length;
            for (int j = 0; j < sv.Length; j++)
                for (int i = 0; i < cols; i++)
                {
                    Vector3 p = n * Along(half, n) + u * su[i] + v * sv[j];            // on the flat face, metres
                    Vector3 c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x),
                                            Mathf.Clamp(p.y, -inner.y, inner.y),
                                            Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 dir = (p - c).normalized;
                    Vector3 q = c + dir * radius;                                     // pushed onto the curve
                    verts.Add(new Vector3(q.x / s.x, q.y / s.y, q.z / s.z));
                    normals.Add(new Vector3(dir.x * s.x, dir.y * s.y, dir.z * s.z).normalized); // undoes the object's stretch
                    uvs.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)));       // metres, like MetreCube
                }
            bool outward = Vector3.Dot(Vector3.Cross(u, v), n) > 0;
            for (int j = 0; j < sv.Length - 1; j++)
                for (int i = 0; i < cols - 1; i++)
                {
                    int a = start + j * cols + i, b = a + 1, c2 = a + cols + 1, d = a + cols;
                    if (outward) tris.AddRange(new[] { a, b, c2, a, c2, d });
                    else         tris.AddRange(new[] { a, c2, b, a, d, c2 });
                }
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

    // Size of v along an axis direction (ignores the direction's sign).
    static float Along(Vector3 v, Vector3 axis) =>
        Mathf.Abs(axis.x) * v.x + Mathf.Abs(axis.y) * v.y + Mathf.Abs(axis.z) * v.z;
}
