// BlockoutBuilder.BedWall.cs
// Part of BlockoutBuilder. Details from the photos of the bed wall, the window corner and the shower.
// Run by Bilbao > Fit Bathroom + Bed (and at the end of Build Block-out), on the room as it is now
// (widened + shortened), so it reads real positions from the scene:
//
//   - The oak panel on the wall along the bed doesn't run the bed's whole length: it starts at the
//     bed head and stops BedPanelLength along (photo of the bed). The open oak shelf above the bed hugs
//     the bed-head corner and is exactly as long as that panel.
//   - In the corner beside the window, by the suitcases, a piece of wall sticks out from the bed wall
//     (Wall_WindowPier), filling the suitcase gap between the bed's foot and the window wall.
//   - No window sill ("arm rest") - the real window didn't have one.
//   - The shower's front: two framed glass panels on tracks (aluminium frame, like the bathroom video).
//     The one by the doorway slides along in front of the fixed one: E opens and closes it.

using UnityEngine;
using UnityEditor;

public static partial class BlockoutBuilder
{
    const float BedPanelLength  = 1.6f;    // oak panel along the bed, from the bed head
    const float WindowPierDepth = 0.15f;   // how far the wall piece by the window sticks out from the bed wall

    static void FitBedWall(Transform room)
    {
        Transform floor = FindIn(room, "Floor");
        if (floor == null) return;
        Bounds f = floor.GetComponent<Renderer>().bounds;
        float wallX = f.max.x, wallZ = f.max.z;   // the bed-side wall and the window wall

        // 1. The oak panel along the bed: from the bed head, BedPanelLength long.
        SpanZ(room, "WallPanel", BedStart, BedStart + BedPanelLength);

        // 2. The open shelf above the bed: hugging the bed-head corner, the same length as the panel.
        float sz = BedStart + BedPanelLength / 2f, sw = BedPanelLength;
        foreach (string n in new[] { "Shelf_Back", "Shelf_Top", "Shelf_Bottom" }) SpanZ(room, n, BedStart, BedStart + sw);
        SetZ(room, "Shelf_Left",  sz - sw / 2f + 0.01f);
        SetZ(room, "Shelf_Right", sz + sw / 2f - 0.01f);

        // 3. The wall piece sticking out beside the window, from the bed's foot to the window wall.
        Transform panel = FindIn(room, "WallPanel");
        Transform pier = FindIn(room, "Wall_WindowPier");
        if (pier == null && panel != null)
        {
            pier = Box(panel.parent, "Wall_WindowPier", 0f, 0f, 0f, 1f, 1f, 1f, WallWhite).transform;
            Undo.RegisterCreatedObjectUndo(pier.gameObject, "Fit Bathroom + Bed");
        }
        if (pier != null)
        {
            Undo.RecordObject(pier, "Fit Bathroom + Bed");
            float z0 = wallZ - SuitcaseGap;
            pier.position = new Vector3(wallX - WindowPierDepth / 2f, 1.25f, (z0 + wallZ) / 2f);
            pier.localScale = new Vector3(WindowPierDepth, 2.5f, wallZ - z0);
        }

        // 4. No window sill.
        RemoveByName(room, "Sill");

        // 5. Sliding glass doors on the shower.
        BuildShowerDoors(room);
    }

    static void SetZ(Transform room, string name, float z)
    {
        Transform t = FindIn(room, name);
        if (t == null) return;
        Undo.RecordObject(t, "Fit Bathroom + Bed");
        t.position = new Vector3(t.position.x, t.position.y, z);
    }

    // The shower's front, across the tray's front edge: a fixed panel by the outer wall, and a sliding panel
    // by the doorway on the track just in front of it. Each has an aluminium frame; rails top and bottom.
    static void BuildShowerDoors(Transform room)
    {
        Transform tray = FindIn(room, "ShowerTray");
        if (tray == null) return;
        foreach (string old in new[] { "ShowerGlass_Front", "ShowerFrame_Front", "ShowerDoors" }) RemoveByName(room, old);

        Bounds b = tray.GetComponent<Renderer>().bounds;
        float x0 = b.min.x, x1 = b.max.x, front = b.min.z, w = x1 - x0;
        float pw = w / 2f + 0.02f;                       // each panel: half the width + overlap
        const float yMid = 1.04f, h = 1.9f, bar = 0.025f;
        Material alu = Steel, glass = GlassMat;

        Transform g = Group(tray.parent, "ShowerDoors");
        Undo.RegisterCreatedObjectUndo(g.gameObject, "Fit Bathroom + Bed");

        // Rails across the whole front, holding both tracks.
        Box(g, "ShowerRail_Top",    (x0 + x1) / 2f, yMid + h / 2f + 0.015f, front - 0.0125f, w, 0.03f, 0.05f, alu, solid: false);
        Box(g, "ShowerRail_Bottom", (x0 + x1) / 2f, 0.095f,                front - 0.0125f, w, 0.015f, 0.05f, alu, solid: false);

        // Fixed panel, by the outer wall, on the back track.
        float fc = x1 - pw / 2f;
        Glass(Box(g, "ShowerGlass_Fixed", fc, yMid, front, pw - 0.02f, h - 0.04f, 0.006f, glass));
        Box(g, "ShowerStile_Fixed_A", x1 - bar / 2f,      yMid, front, bar, h, 0.02f, alu, solid: false);
        Box(g, "ShowerStile_Fixed_B", x1 - pw + bar / 2f, yMid, front, bar, h, 0.02f, alu, solid: false);

        // Sliding panel, by the doorway, on the front track. Its pivot is its middle, so it slides as one.
        float sc = x0 + pw / 2f, sz = front - 0.025f;
        GameObject pivotGo = new GameObject("ShowerDoor_Sliding");
        Transform pivot = pivotGo.transform;
        pivot.SetParent(g, false);
        pivot.position = new Vector3(sc, yMid, sz);
        Glass(Box(pivot, "ShowerGlass_Sliding", 0f, 0f, 0f, pw - 0.02f, h - 0.04f, 0.006f, glass));   // solid: blocks the way when shut
        Box(pivot, "ShowerStile_Sliding_A", -pw / 2f + bar / 2f, 0f, 0f, bar, h, 0.02f, alu, solid: false);
        Box(pivot, "ShowerStile_Sliding_B",  pw / 2f - bar / 2f, 0f, 0f, bar, h, 0.02f, alu, solid: false);
        GameObject handle = Box(pivot, "ShowerHandle", -pw / 2f + 0.06f, 0f, -0.02f, 0.015f, 0.25f, 0.015f, alu, solid: false);

        foreach (Transform t in pivot.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        OpenableDoor door = Undo.AddComponent<OpenableDoor>(pivotGo);
        door.thing = "shower door";
        door.slideBy = new Vector3(pw - 0.08f, 0f, 0f);   // slides along in front of the fixed panel
        door.swingTime = 0.6f;
        door.promptAnchor = handle.transform;
        door.promptOffset = new Vector3(0f, 0f, -0.06f);   // on the room side of the handle
    }
}
