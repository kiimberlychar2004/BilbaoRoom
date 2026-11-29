// PortfolioPreview.cs
// Editor-only helper: adds the menu item  Bilbao > Export Web Preview
//
// Saves the room as a small 3D file the portfolio website draws itself (with three.js), so the
// Bilbao Room card shows a live, slowly spinning 3D room that visitors can drag to look around -
// before (and without) loading the full 13 MB game.
//
// Writes into the portfolio repo:
//   bilbao-preview/room.json   every visible surface in the room, merged into one shape per material,
//                              plus the materials and lights
//   bilbao-preview/tex/*.jpg   the photo textures those materials use
//
// Everything under "Room" plus the scene's lights is exported. The player (and its avatar) is left out.
// Bilbao > Build and Publish to Portfolio runs this too, so the preview always matches the room.
//
// Unity uses a left-handed coordinate system and the web (three.js) a right-handed one,
// so every Z is flipped and every triangle's corner order reversed on the way out.

using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class PortfolioPreview
{
    const string ScenePath = "Assets/Scenes/BilbaoRoom.unity";

    static string PortfolioFolder =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "kiimberlychar2004.github.io"));
    public static string OutputFolder => Path.Combine(PortfolioFolder, "bilbao-preview");

    [MenuItem("Bilbao/Export Web Preview")]
    public static void ExportMenu()
    {
        string result = Export();
        if (result != null) EditorUtility.DisplayDialog("Web preview exported", result +
            "\n\nPublish the portfolio to put it on the website.", "OK");
    }

    // Returns a short summary, or null if nothing was exported.
    public static string Export()
    {
        if (!Directory.Exists(PortfolioFolder))
        {
            EditorUtility.DisplayDialog("Portfolio folder not found", "Expected:\n" + PortfolioFolder, "OK");
            return null;
        }
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;
            EditorSceneManager.OpenScene(ScenePath);
        }
        GameObject room = GameObject.Find("Room");
        if (room == null) { EditorUtility.DisplayDialog("No room found", "Couldn't find 'Room' in the scene.", "OK"); return null; }

        string texFolder = Path.Combine(OutputFolder, "tex");
        if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);
        Directory.CreateDirectory(texFolder);

        // ---- Geometry: one merged shape per material ----
        var groups = new Dictionary<Material, Geo>();
        int objects = 0;
        foreach (MeshRenderer r in room.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (!r.enabled) continue;
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Mesh mesh = mf.sharedMesh;
            Matrix4x4 toWorld = r.transform.localToWorldMatrix;
            Matrix4x4 normalToWorld = toWorld.inverse.transpose;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            Vector2[] uv = mesh.uv;
            bool mirrored = toWorld.determinant < 0; // a negative scale flips which way triangles face

            for (int sub = 0; sub < mesh.subMeshCount && sub < r.sharedMaterials.Length; sub++)
            {
                Material mat = r.sharedMaterials[sub];
                if (mat == null) continue;
                if (!groups.TryGetValue(mat, out Geo g)) groups[mat] = g = new Geo();

                int[] tris = mesh.GetTriangles(sub);
                var remap = new Dictionary<int, int>();
                foreach (int i in tris)
                {
                    if (remap.ContainsKey(i)) continue;
                    remap[i] = g.count++;
                    Vector3 p = toWorld.MultiplyPoint3x4(v[i]);
                    Vector3 nn = n.Length > i ? normalToWorld.MultiplyVector(n[i]).normalized : Vector3.up;
                    Vector2 t = uv.Length > i ? uv[i] : Vector2.zero;
                    g.pos.Add(p.x); g.pos.Add(p.y); g.pos.Add(-p.z);   // flip Z for the web
                    g.nrm.Add(nn.x); g.nrm.Add(nn.y); g.nrm.Add(-nn.z);
                    g.uv.Add(t.x); g.uv.Add(t.y);
                }
                for (int k = 0; k < tris.Length; k += 3)
                {
                    int a = remap[tris[k]], b = remap[tris[k + 1]], c = remap[tris[k + 2]];
                    // Flipping Z reverses which side a triangle faces; swap two corners to undo that
                    // (unless a mirrored scale had already reversed it).
                    if (mirrored) { g.idx.Add(a); g.idx.Add(b); g.idx.Add(c); }
                    else          { g.idx.Add(a); g.idx.Add(c); g.idx.Add(b); }
                }
            }
            objects++;
        }

        // ---- Write room.json ----
        var json = new StringBuilder();
        json.Append("{\"version\":1,\"materials\":[");
        bool first = true;
        int textures = 0;
        var copied = new HashSet<string>();
        foreach (var pair in groups)
        {
            Material m = pair.Key; Geo g = pair.Value;
            if (!first) json.Append(','); first = false;

            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
            float smooth = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.3f;
            float metal  = m.HasProperty("_Metallic")   ? m.GetFloat("_Metallic")   : 0f;
            bool transparent = m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f;
            bool emissive = m.IsKeywordEnabled("_EMISSION");
            Color e = emissive && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;

            json.Append("{\"name\":").Append(Str(m.name));
            json.Append(",\"color\":[").Append(F(c.r)).Append(',').Append(F(c.g)).Append(',').Append(F(c.b)).Append(']');
            json.Append(",\"opacity\":").Append(F(transparent ? c.a : 1f));
            json.Append(",\"roughness\":").Append(F(1f - smooth));
            json.Append(",\"metalness\":").Append(F(metal));
            if (emissive)
                json.Append(",\"emissive\":[").Append(F(e.r)).Append(',').Append(F(e.g)).Append(',').Append(F(e.b)).Append(']');

            string tex = CopyTexture(m, "_BaseMap", texFolder, copied, ref textures);
            if (tex != null)
            {
                Vector2 tile = m.GetTextureScale("_BaseMap"), off = m.GetTextureOffset("_BaseMap");
                json.Append(",\"map\":").Append(Str(tex));
                json.Append(",\"repeat\":[").Append(F(tile.x)).Append(',').Append(F(tile.y)).Append(']');
                json.Append(",\"offset\":[").Append(F(off.x)).Append(',').Append(F(off.y)).Append(']');
            }
            if (emissive && CopyTexture(m, "_EmissionMap", texFolder, copied, ref textures) is string emap)
                json.Append(",\"emissiveMap\":").Append(Str(emap));

            json.Append(",\"position\":["); Join(json, g.pos); json.Append(']');
            json.Append(",\"normal\":[");   Join(json, g.nrm); json.Append(']');
            json.Append(",\"uv\":[");       Join(json, g.uv);  json.Append(']');
            json.Append(",\"index\":[");    json.Append(string.Join(",", g.idx)); json.Append("]}");
        }

        // ---- Lights (the whole scene's, except anything on the player) ----
        json.Append("],\"lights\":[");
        first = true;
        foreach (Light l in Object.FindObjectsOfType<Light>())
        {
            if (!l.enabled || !l.gameObject.activeInHierarchy || OnPlayer(l.transform)) continue;
            if (!first) json.Append(','); first = false;
            Vector3 p = l.transform.position, f = l.transform.forward;
            Color col = l.color;
            json.Append("{\"type\":").Append(Str(l.type.ToString().ToLowerInvariant()));
            json.Append(",\"color\":[").Append(F(col.r)).Append(',').Append(F(col.g)).Append(',').Append(F(col.b)).Append(']');
            json.Append(",\"intensity\":").Append(F(l.intensity));
            json.Append(",\"range\":").Append(F(l.range));
            json.Append(",\"angle\":").Append(F(l.spotAngle));
            json.Append(",\"position\":[").Append(F(p.x)).Append(',').Append(F(p.y)).Append(',').Append(F(-p.z)).Append(']');
            json.Append(",\"direction\":[").Append(F(f.x)).Append(',').Append(F(f.y)).Append(',').Append(F(-f.z)).Append(']');
            json.Append(",\"shadows\":").Append(l.shadows != LightShadows.None ? "true" : "false").Append('}');
        }
        Color amb = RenderSettings.ambientLight;
        json.Append("],\"ambient\":[").Append(F(amb.r)).Append(',').Append(F(amb.g)).Append(',').Append(F(amb.b)).Append("]}");

        string path = Path.Combine(OutputFolder, "room.json");
        File.WriteAllText(path, json.ToString());
        float kb = new FileInfo(path).Length / 1024f;
        string summary = $"{objects} objects, {groups.Count} materials, {textures} textures, room.json {kb:0} KB";
        Debug.Log("Web preview exported: " + summary);
        return summary;
    }

    class Geo { public List<float> pos = new List<float>(), nrm = new List<float>(), uv = new List<float>(); public List<int> idx = new List<int>(); public int count; }

    static bool OnPlayer(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name == "NestedParent_Unpack" || t.GetComponent<CharacterController>() != null) return true;
        return false;
    }

    // Copies a material's texture (jpg/png only) into tex/ and returns its file name, or null.
    static string CopyTexture(Material m, string property, string folder, HashSet<string> copied, ref int count)
    {
        if (!m.HasProperty(property)) return null;
        Texture t = m.GetTexture(property);
        if (t == null) return null;
        string src = AssetDatabase.GetAssetPath(t);
        string ext = Path.GetExtension(src).ToLowerInvariant();
        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png") return null;
        string name = Path.GetFileName(src);
        if (copied.Add(name))
        {
            File.Copy(Path.GetFullPath(src), Path.Combine(folder, name), true);
            count++;
        }
        return name;
    }

    static string F(float f) => f.ToString("0.####", CultureInfo.InvariantCulture);
    static string Str(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    static void Join(StringBuilder sb, List<float> list)
    {
        for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(','); sb.Append(F(list[i])); }
    }
}
