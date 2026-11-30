// Mirrors.cs
// Editor-only helper: adds the menu item  Bilbao > Add Mirrors
// (it also runs automatically at the end of Bilbao > Apply Photo Textures, so every "Add ..." menu keeps it).
//
//   - The bathroom mirror above the sink gets a real reflection (PlanarMirror.cs + PlanarMirror.shader).
//   - A long body mirror goes on the inside of the right wardrobe door, in a thin aluminium frame.
//     It swings out with the door, so you see the room in it when the wardrobe is open.
// Running it again replaces the wardrobe mirror (no duplicates).

using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class Mirrors
{
    const string MaterialPath = "Assets/Materials/Room/PlanarMirror.mat";

    [MenuItem("Bilbao/Add Mirrors")]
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
        Debug.Log($"Set up {n} mirrors.");
    }

    // Returns how many mirrors were set up. Doesn't save the scene (the caller does).
    public static int Apply(GameObject room)
    {
        Material mirror = MirrorMaterial();
        if (mirror == null) return 0;
        int n = 0;

        // 1. Bathroom mirror (made by the block-out, on the wall facing the door).
        Transform bath = FindByName(room.transform, "Mirror");
        if (bath != null) { MakeReflective(bath.gameObject, mirror); n++; }

        // 2. Body mirror on the inside of the right wardrobe door. The door's hinge pivot sits at the
        //    door's front-right edge (Z 3.8); the panel's inside face is 2 cm behind it, and the door
        //    reaches 0.5 m toward -Z. Mirror: 1.4 m tall, 34 cm wide, centred on the door.
        Transform door = FindByName(room.transform, "WardrobeDoor_Right");
        if (door != null)
        {
            Transform old = door.Find("WardrobeMirror_Frame");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            old = door.Find("WardrobeMirror");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            Material frame = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Room/Steel.mat");
            Piece(door, "WardrobeMirror_Frame", new Vector3(-0.022f, 0.05f, -0.25f), new Vector3(0.004f, 1.43f, 0.37f), frame);
            GameObject glass = Piece(door, "WardrobeMirror", new Vector3(-0.0245f, 0.05f, -0.25f), new Vector3(0.004f, 1.4f, 0.34f), mirror);
            MakeReflective(glass, mirror);
            n++;
        }
        else Debug.LogWarning("No WardrobeDoor_Right found: run Bilbao > Make Doors Openable first.");
        return n;
    }

    static void MakeReflective(GameObject go, Material mirror)
    {
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        Undo.RecordObject(r, "Add Mirrors");
        r.sharedMaterial = mirror;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (go.GetComponent<PlanarMirror>() == null) Undo.AddComponent<PlanarMirror>(go);
    }

    // A thin box on the door (not static: the door moves). No collider.
    static GameObject Piece(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Add Mirrors");
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = size;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = false;
        return go;
    }

    static Material MirrorMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;
        Shader shader = Shader.Find("Bilbao/PlanarMirror");
        if (shader == null) { Debug.LogWarning("Couldn't find the Bilbao/PlanarMirror shader."); return null; }
        mat = new Material(shader);
        AssetDatabase.CreateAsset(mat, MaterialPath);
        return mat;
    }

    static Transform FindByName(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
