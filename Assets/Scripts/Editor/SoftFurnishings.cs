// SoftFurnishings.cs
// Editor-only helper: adds the menu item  Bilbao > Make Bedding Soft
// (it also runs automatically at the end of Bilbao > Apply Photo Textures, so every "Add ..." menu keeps it).
//
// The block-out builds everything from boxes, which is fine for furniture but makes fabric look like bricks.
// This swaps the soft things for real shapes with lots of faces, so the ripples catch the light for real
// (not just painted on with a picture):
//   - Duvet:  a new sheet over the mattress. It lies on top, rolls over the edges and hangs down the open
//             side and the foot, with soft lumps, long creases, a bunched-up fold near the pillow and
//             hanging folds along the edges (photo: first frame of the desk video).
//   - Pillow: a puffy pillow (thin at the seams, fat in the middle, with a dent where my head goes).
//   - Pink blanket: draped over the chair back, hanging down both sides in folds.
// The shapes come from smooth "noise", so they look random but are the same every time you run it.
// Meshes are saved in Assets/Models/Generated (Soft_...). Running it again rebuilds them.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class SoftFurnishings
{
    const string MeshFolder     = "Assets/Models/Generated";
    const string MaterialFolder = "Assets/Materials/Room";

    [MenuItem("Bilbao/Make Bedding Soft")]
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
        Debug.Log($"Made {n} soft things.");
    }

    // Returns how many things were made soft. Doesn't save the scene (the caller does).
    public static int Apply(GameObject room)
    {
        if (!AssetDatabase.IsValidFolder(MeshFolder)) Directory.CreateDirectory(MeshFolder);
        int n = 0;
        Transform mattress = FindByName(room.transform, "Mattress");
        if (mattress != null) { MakeDuvet(mattress); n++; }
        Transform pillow = FindByName(room.transform, "Pillow");
        if (pillow != null && mattress != null) { MakePillow(pillow, mattress); n++; }
        Transform blanket = FindByName(room.transform, "PinkBlanket");
        Transform chairBack = FindByName(room.transform, "ChairBack");
        if (blanket != null && chairBack != null) { MakeChairBlanket(blanket, chairBack); n++; }
        AssetDatabase.SaveAssets();
        return n;
    }

    // ======================================================================
    // Duvet
    // ======================================================================
    static void MakeDuvet(Transform mattress)
    {
        // The mattress box (no rotation), in its parent's space. x0 = open corridor side, x1 = wall side.
        Vector3 c = mattress.localPosition, s = mattress.localScale;
        float top = c.y + s.y / 2f;
        float x0 = c.x - s.x / 2f, x1 = c.x + s.x / 2f;
        float zHead = c.z - s.z / 2f, zFoot = c.z + s.z / 2f;

        const float edgeRadius = 0.035f;            // how round it rolls over the mattress edge
        const float hangTo     = 0.36f;             // bottom of the hanging part (just above the drawers)
        float arc   = Mathf.PI / 2f * edgeRadius;
        float hang  = arc + (top - edgeRadius - hangTo);   // flat-sheet distance from the edge to the bottom
        float aMin  = x0 - hang, aMax = x1 + 0.02f;        // across: hangs on the open side, tucked at the wall
        float bMin  = zHead + 0.45f, bMax = zFoot + hang;  // along: starts below the pillow, hangs at the foot
        float rollAt = bMin + 0.07f;                       // the bunched-up fold near the pillow

        Vector3 origin = new Vector3(c.x, top, c.z);
        Mesh mesh = Grid("Soft_Duvet", aMin, aMax, bMin, bMax, 0.015f, (a, b) =>
        {
            // 1. Drape the flat sheet over the mattress top (a rounded-edge box).
            Vector3 pos, normal;
            float d = Drape(a, b, x0, x1, zHead, zFoot, top, edgeRadius, out pos, out normal);
            float hanging = Mathf.Clamp01((d - arc) / 0.12f);   // 0 on top, 1 once it hangs straight down

            // 2. Ripples, pushed out along the surface (never in, so it never sinks into the mattress).
            float lift = 0.016f;                                // the duvet's own puffiness
            lift += 0.03f * Noise(a * 2.2f, b * 2.2f);          // big soft lumps
            lift += Creases(a, b) * (1f - 0.6f * hanging);      // long creases across the top
            float roll = (b - rollAt) / 0.05f;
            lift += 0.05f * Mathf.Exp(-roll * roll);            // fold pushed up toward the pillow
            float along = d > 0f && Mathf.Abs(a - Mathf.Clamp(a, x0, x1)) > 1e-4f ? b : a;  // edge it hangs from
            lift += 0.025f * hanging * (0.5f + 0.5f * Mathf.Sin(along * 26f + 4f * Noise(along * 3f, 1.7f)));
            Vector3 p = pos + normal * lift;
            p.x = Mathf.Min(p.x, x1 + 0.025f);                  // don't poke into the wall panel
            return p - origin;
        });
        Transform duvet = Child(mattress.parent, "Duvet", mattress.gameObject);
        duvet.localPosition = origin;
        Use(duvet, mesh, TwoSided("Duvet", new Color(0.93f, 0.94f, 0.97f)));
    }

    // Lays the flat-sheet point (a, b) over a box top [x0,x1] x [z0,z1] at height 'top' whose edges are
    // rounded by 'r': on top it stays flat, past an edge it rolls over the curve and then hangs straight
    // down. Returns how far past the edge it is (0 on top).
    static float Drape(float a, float b, float x0, float x1, float z0, float z1, float top, float r,
                       out Vector3 pos, out Vector3 normal)
    {
        float cx = Mathf.Clamp(a, x0, x1), cz = Mathf.Clamp(b, z0, z1);
        Vector2 o = new Vector2(a - cx, b - cz);
        float d = o.magnitude;
        if (d < 1e-6f) { pos = new Vector3(a, top, b); normal = Vector3.up; return 0f; }
        Vector3 dir = new Vector3(o.x / d, 0f, o.y / d);
        Vector3 edge = new Vector3(cx, 0f, cz);
        float arc = Mathf.PI / 2f * r;
        if (d < arc)
        {
            float t = d / r;
            pos = edge + dir * (r * Mathf.Sin(t)) + Vector3.up * (top - r + r * Mathf.Cos(t));
            normal = (dir * Mathf.Sin(t) + Vector3.up * Mathf.Cos(t)).normalized;
        }
        else
        {
            pos = edge + dir * r + Vector3.up * (top - r - (d - arc));
            normal = dir;
        }
        return d;
    }

    // ======================================================================
    // Pillow
    // ======================================================================
    static void MakePillow(Transform pillow, Transform mattress)
    {
        // Fixed size (not read from the object, which this tool rescales to 1): a bit bigger than the
        // block-out box (0.6 x 0.35), because a real pillow squashes out.
        Vector3 c = pillow.localPosition;
        float bottom = mattress.localPosition.y + mattress.localScale.y / 2f;
        const float w = 0.64f, d = 0.4f;
        const float topPuff = 0.12f, bottomPuff = 0.02f, seam = 0.02f;

        // Thickness: 1 in the middle, falling to 0 at the seams (a rounded-rectangle shape).
        float Shape(float x, float z)
        {
            float fx = 1f - Mathf.Pow(Mathf.Abs(2f * x / w), 6f), fz = 1f - Mathf.Pow(Mathf.Abs(2f * z / d), 6f);
            return Mathf.Sqrt(Mathf.Max(0f, fx)) * Mathf.Sqrt(Mathf.Max(0f, fz));
        }

        Mesh top = GridMesh(-w / 2f, w / 2f, -d / 2f, d / 2f, 0.012f, false, (x, z) =>
        {
            float f = Shape(x, z);
            float dent = 0.03f * Mathf.Exp(-((x - 0.03f) * (x - 0.03f) / 0.025f + z * z / 0.012f));
            float wrinkles = 0.3f * Creases(x * 1.5f + 3f, z * 1.5f) * f;
            return new Vector3(x, seam + topPuff * f - dent * f + wrinkles, z);
        });
        Mesh under = GridMesh(-w / 2f, w / 2f, -d / 2f, d / 2f, 0.012f, true, (x, z) =>
            new Vector3(x, seam - bottomPuff * Shape(x, z), z));
        Mesh mesh = Combine("Soft_Pillow", top, under);

        Undo.RecordObject(pillow, "Make Bedding Soft");
        pillow.localPosition = new Vector3(c.x, bottom, c.z);
        pillow.localRotation = Quaternion.Euler(0f, 4f, 0f);   // not perfectly straight
        pillow.localScale = Vector3.one;
        Use(pillow, mesh, null);
    }

    // ======================================================================
    // Pink blanket over the chair back
    // ======================================================================
    static void MakeChairBlanket(Transform blanket, Transform chairBack)
    {
        Vector3 c = chairBack.localPosition, s = chairBack.localScale;
        float topY = c.y + s.y / 2f;
        const float r = 0.03f;                     // rolls over the top of the chair back
        float arcHalf = Mathf.PI / 2f * r;
        float sFront = -(arcHalf + (topY - r - 0.56f));   // front (desk side): stops above the seat
        float sBack  =   arcHalf + (topY - r - 0.44f);    // back (bed side): hangs a bit lower
        float halfW = 0.27f, supported = s.z / 2f;          // wider than the chair back, so the sides droop

        Vector3 origin = new Vector3(c.x, topY, c.z);
        Mesh mesh = Grid("Soft_PinkBlanket", sFront, sBack, c.z - halfW, c.z + halfW, 0.01f, (u, z) =>
        {
            // 1. Over the rounded top, then straight down each side.
            Vector3 pos, normal;
            float side = Mathf.Sign(u), along = Mathf.Abs(u);
            if (along < arcHalf)
            {
                float t = u / r;
                pos = new Vector3(c.x + r * Mathf.Sin(t), topY - r + r * Mathf.Cos(t), z);
                normal = new Vector3(Mathf.Sin(t), Mathf.Cos(t), 0f);
            }
            else
            {
                pos = new Vector3(c.x + side * r, topY - r - (along - arcHalf), z);
                normal = new Vector3(side, 0f, 0f);
            }
            float hanging = Mathf.Clamp01((along - arcHalf) / 0.15f);

            // 2. Past the chair back's edges nothing holds it up, so it droops and curls in.
            float off = Mathf.Max(0f, Mathf.Abs(z - c.z) - supported);
            pos.y -= 1.4f * Mathf.Pow(off, 1.5f);
            pos.x -= side * 0.4f * off * hanging;

            // 3. Folds hanging down, plus small wrinkles.
            float lift = 0.012f;                                 // folded blanket thickness
            lift += 0.022f * hanging * (0.5f + 0.5f * Mathf.Sin(z * 30f + side + 3f * Noise(z * 4f, u * 2f)));
            lift += 0.6f * Creases(u * 2f + 5f, z * 2f);
            return pos + normal * lift - origin;
        });

        Undo.RecordObject(blanket, "Make Bedding Soft");
        blanket.localPosition = origin;
        blanket.localRotation = Quaternion.identity;
        blanket.localScale = Vector3.one;
        MeshRenderer mr = blanket.GetComponent<MeshRenderer>();
        Material pink = mr != null ? mr.sharedMaterial : null;
        if (pink != null) MakeTwoSided(pink);
        Use(blanket, mesh, pink);
    }

    // ======================================================================
    // Noise: smooth random-looking values, the same every run
    // ======================================================================
    static float Noise(float x, float y) => Mathf.PerlinNoise(x + 31.7f, y + 57.3f);

    // Long thin creases running in three directions, stronger in some places than others (0 .. ~0.02).
    static float Creases(float a, float b)
    {
        float sum = 0f;
        float[] angles = { 20f, 75f, 140f };
        for (int k = 0; k < angles.Length; k++)
        {
            float rad = angles[k] * Mathf.Deg2Rad;
            float u = a * Mathf.Cos(rad) + b * Mathf.Sin(rad), v = -a * Mathf.Sin(rad) + b * Mathf.Cos(rad);
            float n = Noise(u * 1.3f + k * 13f, v * 6.5f + k * 7f);
            float ridge = 1f - Mathf.Abs(2f * n - 1f);          // peaks along a line: a crease
            sum += Mathf.Pow(ridge, 5f) * Noise(a * 1.4f + k * 3f, b * 1.4f);
        }
        return 0.012f * sum;
    }

    // ======================================================================
    // Mesh helpers
    // ======================================================================

    // A grid of points from (a0,b0) to (a1,b1), 'step' metres apart, placed by 'place'. Saved as an asset.
    static Mesh Grid(string name, float a0, float a1, float b0, float b1, float step, Func<float, float, Vector3> place)
    {
        Mesh mesh = GridMesh(a0, a1, b0, b1, step, false, place);
        return Save(name, mesh);
    }

    static Mesh GridMesh(float a0, float a1, float b0, float b1, float step, bool flip, Func<float, float, Vector3> place)
    {
        int na = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / step) + 1);
        int nb = Mathf.Max(2, Mathf.CeilToInt((b1 - b0) / step) + 1);
        var verts = new List<Vector3>(na * nb); var uvs = new List<Vector2>(na * nb); var tris = new List<int>();
        for (int j = 0; j < nb; j++)
            for (int i = 0; i < na; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (na - 1f)), b = Mathf.Lerp(b0, b1, j / (nb - 1f));
                verts.Add(place(a, b));
                uvs.Add(new Vector2(a, b));   // metres, in case a fabric texture goes on later
            }
        for (int j = 0; j < nb - 1; j++)
            for (int i = 0; i < na - 1; i++)
            {
                int p = j * na + i, q = p + 1, rr = p + na + 1, t = p + na;
                if (!flip) tris.AddRange(new[] { p, t, rr, p, rr, q });   // faces up when a = X, b = Z
                else       tris.AddRange(new[] { p, rr, t, p, q, rr });
            }
        var mesh = new Mesh();
        mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh Combine(string name, params Mesh[] parts)
    {
        var combine = new CombineInstance[parts.Length];
        for (int i = 0; i < parts.Length; i++) combine[i] = new CombineInstance { mesh = parts[i], transform = Matrix4x4.identity };
        var mesh = new Mesh();
        mesh.CombineMeshes(combine, true, true);
        return Save(name, mesh);
    }

    // Saves the mesh in Assets/Models/Generated (replacing an older version), with lightmap UVs.
    static Mesh Save(string name, Mesh mesh)
    {
        mesh.name = name;
        Unwrapping.GenerateSecondaryUVSet(mesh);   // so baked lighting works on it
        string path = $"{MeshFolder}/{name}.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Finds (or makes) a child for the new shape; copies 'likeThis' object's static flags (for baking).
    static Transform Child(Transform parent, string name, GameObject likeThis)
    {
        Transform existing = parent.Find(name);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(go, "Make Bedding Soft");
        go.transform.SetParent(parent, false);
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(likeThis));
        return go.transform;
    }

    // Puts the mesh (and material, if given) on the object. Soft things don't need a collider.
    static void Use(Transform t, Mesh mesh, Material mat)
    {
        MeshFilter mf = t.GetComponent<MeshFilter>();
        MeshRenderer mr = t.GetComponent<MeshRenderer>();
        Undo.RecordObject(mf, "Make Bedding Soft");
        mf.sharedMesh = mesh;
        if (mat != null) { Undo.RecordObject(mr, "Make Bedding Soft"); mr.sharedMaterial = mat; }
        Collider col = t.GetComponent<Collider>();
        if (col != null) Undo.DestroyObjectImmediate(col);
    }

    // A thin sheet has no back, so the material draws both sides of each face.
    static Material TwoSided(string name, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(mat, path);
        }
        MakeTwoSided(mat);
        return mat;
    }

    static void MakeTwoSided(Material mat)
    {
        if (mat.HasProperty("_Cull") && mat.GetFloat("_Cull") == 0f && mat.doubleSidedGI) return;
        mat.SetFloat("_Cull", 0f);       // Render Face: Both
        mat.doubleSidedGI = true;        // baked light hits both sides too
        EditorUtility.SetDirty(mat);
    }

    static Transform FindByName(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
