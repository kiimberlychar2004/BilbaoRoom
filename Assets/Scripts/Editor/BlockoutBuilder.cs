// BlockoutBuilder.cs
// Editor-only helper: adds the menu item  Bilbao > Build Block-out
// It creates the grey-box room from CLAUDE.md (1 Unity unit = 1 metre).
//
// Every box is a normal Unity cube: Position = its CENTRE, Scale = its SIZE.
// Origin (0,0,0) = entry corner on the kitchen side.
// X goes across the room (0 -> 2.7), Z goes toward the window (0 -> 5.5).
//
// This file lives in an "Editor" folder, so Unity leaves it out of game builds.

using UnityEngine;
using UnityEditor;

public static class BlockoutBuilder
{
    [MenuItem("Bilbao/Build Block-out")]
    public static void Build()
    {
        // If a block-out already exists, ask before replacing it.
        GameObject existing = GameObject.Find("Room");
        if (existing != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Room already exists",
                "Delete the existing 'Room' object and build a fresh block-out?",
                "Replace", "Cancel");
            if (!replace) return;
            Undo.DestroyObjectImmediate(existing);
        }

        // Empty parent object that holds every box.
        GameObject room = new GameObject("Room");
        Undo.RegisterCreatedObjectUndo(room, "Build Block-out");

        // ---------- Furniture (table in CLAUDE.md) ----------
        //        name              position (centre)          size
        Box(room, "Floor",          1.35f, -0.05f, 2.75f,      2.7f, 0.1f, 5.5f);
        Box(room, "KitchenBase",    0.3f,   0.45f, 1.9f,       0.6f, 0.9f, 1.8f);
        Box(room, "UpperCabinets",  0.175f, 1.85f, 1.9f,       0.35f, 0.7f, 1.8f);
        Box(room, "Wardrobe",       0.3f,   1.1f,  3.3f,       0.6f, 2.2f, 1.0f);
        Box(room, "Desk",           0.25f,  0.375f, 4.5f,      0.5f, 0.75f, 1.4f);
        Box(room, "Shelf1",         0.15f,  1.55f, 4.5f,       0.3f, 0.03f, 1.4f);
        Box(room, "Shelf2",         0.15f,  1.9f,  4.5f,       0.3f, 0.03f, 1.4f);
        Box(room, "Bathroom",       2.1f,   1.25f, 1.0f,       1.2f, 2.5f, 2.0f); // door cut later with ProBuilder
        Box(room, "Bed",            2.225f, 0.25f, 3.125f,     0.95f, 0.5f, 2.05f);

        // ---------- Walls & ceiling ----------
        // Walls are 0.1 thick and sit just OUTSIDE the room, so the inside stays 2.7 x 5.5.
        // The door and window walls are made of several pieces, which leaves the openings.
        Box(room, "Wall_Kitchen",    -0.05f, 1.25f, 2.75f,     0.1f, 2.5f, 5.7f);
        Box(room, "Wall_Bed",         2.75f, 1.25f, 2.75f,     0.1f, 2.5f, 5.7f);

        // Entry wall (Z = 0): door opening X 0.6-1.5, 2.1 tall.
        Box(room, "Entry_Left",       0.3f,  1.25f, -0.05f,    0.6f, 2.5f, 0.1f);
        Box(room, "Entry_Right",      2.1f,  1.25f, -0.05f,    1.2f, 2.5f, 0.1f);
        Box(room, "Entry_AboveDoor",  1.05f, 2.3f,  -0.05f,    0.9f, 0.4f, 0.1f);

        // Window wall (Z = 5.5): opening X 0.3-2.4, Y 0.9-2.2.
        Box(room, "Window_Below",     1.35f, 0.45f, 5.55f,     2.7f, 0.9f, 0.1f);
        Box(room, "Window_Above",     1.35f, 2.35f, 5.55f,     2.7f, 0.3f, 0.1f);
        Box(room, "Window_Left",      0.15f, 1.55f, 5.55f,     0.3f, 1.3f, 0.1f);
        Box(room, "Window_Right",     2.55f, 1.55f, 5.55f,     0.3f, 1.3f, 0.1f);

        Box(room, "Ceiling",          1.35f, 2.55f, 2.75f,     2.9f, 0.1f, 5.7f);

        Selection.activeGameObject = room;
        Debug.Log("Bilbao block-out built: 19 boxes under 'Room'.");
    }

    // Makes one cube inside the parent at the given centre and size.
    static void Box(GameObject parent, string name,
                    float x, float y, float z,
                    float sizeX, float sizeY, float sizeZ)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube); // comes with a collider, so you can't walk through it
        cube.name = name;
        cube.transform.SetParent(parent.transform, false);
        cube.transform.localPosition = new Vector3(x, y, z);
        cube.transform.localScale = new Vector3(sizeX, sizeY, sizeZ);
        cube.isStatic = true; // it never moves, which lets Unity bake lighting onto it later
        Undo.RegisterCreatedObjectUndo(cube, "Build Block-out");
    }
}
