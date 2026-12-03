// BlockoutBuilder.BathDoor.cs
// Editor-only: adds the menu item  Bilbao > Fit Bathroom + Bed
//
// Makes the room you already have match the bathroom + bed numbers at the top of BlockoutBuilder.cs
// (BathLength, BedLength, BathDoorStart/End/Leaf), without rebuilding anything:
//   - the bathroom's back wall (with the shower, its bottles, the AC grille, thermostat, socket, headboard,
//     cubby, pillow and the clothes hanging by the corner) moves to the new BathLength,
//   - walls, tiles, lowered ceiling, door rail and the oak wall panel by the bed are stretched to fit,
//   - the doorway, sliding door and its pulls match the door numbers,
//   - the bed (frame, mattress, drawers, duvet) is resized to BedLength, then the soft bedding,
//     hoodie and suitcases are rebuilt around it (Apply Photo Textures).
// Safe to run again any time: it measures where things are now and only moves the difference.

using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static partial class BlockoutBuilder
{
    // Things fixed to the bathroom's back wall (or the bed head right against it): they move with it.
    static readonly string[] OnBackWall =
    {
        "Wall_Back", "Tiles_Back", "AC_Vent", "Thermostat", "BedSocket", "Headboard", "Headboard_Edge", "Pillow",
        "Shower_Bottle1", "Shower_Bottle2", "Shower_Bottle3",
        "Cubby_Back", "Cubby_Top", "Cubby_Bottom", "Cubby_Side1", "Cubby_Side2",
        "Tee_Black", "Top_Gingham", "Tee_Brown", "Dress_Floral",
    };

    [MenuItem("Bilbao/Fit Bathroom + Bed")]
    public static void FitBathroomAndBed()
    {
        GameObject roomGo = GameObject.Find("Room");
        Transform back = roomGo != null ? FindIn(roomGo.transform, "Wall_Back") : null;
        if (back == null)
        {
            EditorUtility.DisplayDialog("No bathroom found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        Transform room = roomGo.transform;
        Undo.SetCurrentGroupName("Fit Bathroom + Bed");

        // 1. Move everything on the back wall by the difference between the old and new bathroom length.
        float dz = BathLength - (back.position.z + 0.05f);   // the wall box is 10 cm thick, its outside at BathLength
        if (Mathf.Abs(dz) > 0.001f)
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
            {
                bool hanger = t.name.EndsWith("_Hanger") || t.name.EndsWith("_Hook");
                string baseName = hanger ? t.name.Substring(0, t.name.LastIndexOf('_')) : t.name;
                if (System.Array.IndexOf(OnBackWall, baseName) < 0) continue;
                Undo.RecordObject(t, "Fit Bathroom + Bed");
                t.position += Vector3.forward * dz;
            }

        // 2. Stretch the long pieces to the new length.
        SpanZ(room, "Bulkhead_Bath",  0f, BathLength);
        SpanZ(room, "DoorRail_Oak",   0f, BathLength);
        SpanZ(room, "Tiles_Outer",    0f, BathLength - 0.1f);
        Transform lamp = FindIn(room, "Bathroom_Light");
        if (lamp != null) { Undo.RecordObject(lamp, "Fit Bathroom + Bed"); lamp.position = new Vector3(lamp.position.x, lamp.position.y, BathLightZ); }
        FitToiletEnd(room);
        // Towel hook: on the pipe box's side face, next to the mirror.
        Transform hook = FindIn(room, "TowelHook"), shaft = FindIn(room, "Wall_BathShaft");
        if (hook != null && shaft != null)
        {
            Undo.RecordObject(hook, "Fit Bathroom + Bed");
            hook.position = new Vector3(shaft.position.x, 1.62f, TowelHookZ);
            hook.localScale = new Vector3(0.02f, 0.02f, 0.03f);
        }

        // 3. The doorway, and the sink wall facing it.
        foreach (var (name, z) in SinkWall)
        {
            Transform t = FindIn(room, name);
            if (t == null) continue;
            Undo.RecordObject(t, "Fit Bathroom + Bed");
            t.position = new Vector3(t.position.x, t.position.y, z);
        }
        SpanZ(room, "Wall_Front_A",   0f, BathDoorStart);
        SpanZ(room, "Tiles_Front_A",  BathInnerStart, BathDoorStart);
        SpanZ(room, "Wall_AboveDoor", BathDoorStart, BathDoorEnd);
        SpanZ(room, "Wall_Front_B",   BathDoorEnd, BathLength);
        SpanZ(room, "Tiles_Front_B",  BathDoorEnd, BathLength - 0.1f);   // stops at the inside of the back wall
        FitSlidingDoor(room);
        FitShower(room);

        // 4. The bed itself (frame, mattress, drawers, flip-flops) - the same tool Add Walls uses.
        FitBedAndBox(room);
        FitBedWall(room);   // oak panel + shelf length, wall piece by the window, no sill, shower doors

        // 5. Rebuild the soft bedding, hoodie and suitcases around the new bed, re-texture the resized boxes.
        PhotoTextures.Apply();

        EditorSceneManager.MarkSceneDirty(roomGo.scene);
        EditorSceneManager.SaveScene(roomGo.scene);
        Debug.Log($"Bathroom is now {BathLength} m long, bed {BedLength} m. Re-bake the lighting (Lighting Test: Golden Hour).");
    }

    // Things on the sink wall, and where their middles belong along Z.
    static readonly (string name, float z)[] SinkWall =
    {
        ("Sink", BathSinkZ), ("SinkPipe", BathSinkZ), ("SinkTap", BathSinkZ), ("Mirror", BathSinkZ), ("BathMat", BathMatZ),
        ("Sink_PinkBottle", BathSinkZ - 0.15f), ("Sink_ToothbrushCup", BathSinkZ - 0.07f), ("Sink_Toothbrush", BathSinkZ - 0.07f),
        ("Sink_YellowBottle", BathSinkZ + 0.12f), ("Sink_BlackBottle", BathSinkZ + 0.19f),
    };

    // The sliding door: its width, where it parks open, its pulls near the leading edge, how far E slides it.
    static void FitSlidingDoor(Transform room)
    {
        Transform pivot = FindIn(room, "BathroomDoor");
        Transform leaf = FindIn(room, "SlidingDoor");
        if (pivot == null || leaf == null) return;
        Undo.RecordObject(pivot, "Fit Bathroom + Bed");
        pivot.position = new Vector3(pivot.position.x, pivot.position.y, BathDoorParked);
        Undo.RecordObject(leaf, "Fit Bathroom + Bed");
        leaf.localScale = new Vector3(leaf.localScale.x, leaf.localScale.y, BathDoorLeaf);
        foreach (string pullName in new[] { "DoorPull", "DoorPull_Inside" })
        {
            Transform pull = FindIn(pivot, pullName);
            if (pull == null) continue;
            Undo.RecordObject(pull, "Fit Bathroom + Bed");
            Vector3 lp = pull.localPosition;
            pull.localPosition = new Vector3(lp.x, lp.y, -BathDoorLeaf / 2f + 0.08f);   // 8 cm from the leading edge
        }
        OpenableDoor door = pivot.GetComponent<OpenableDoor>();
        if (door != null)
        {
            Undo.RecordObject(door, "Fit Bathroom + Bed");
            door.slideBy = new Vector3(0f, 0f, pivot.localPosition.z - (BathDoorStart + BathDoorEnd) / 2f);
        }
    }

    // The toilet end: everything against the bathroom's entry-side wall moves to BathInnerStart, and the
    // solid wall behind the toilet fills the space up to the room's entry wall.
    static readonly string[] AtToiletWall =
        { "Tiles_Entry", "Wall_BathShaft", "ToiletTank", "ToiletBowl", "ToiletBrush", "TowelShelf", "Towels", "UpperShelf", "ToiletRolls" };

    static void FitToiletEnd(Transform room)
    {
        Transform tiles = FindIn(room, "Tiles_Entry");
        Transform back = FindIn(room, "Wall_Back");
        if (tiles == null || back == null) return;
        float dz = BathInnerStart - (tiles.position.z - 0.005f);   // the tiles sit 5 mm in front of that wall
        if (Mathf.Abs(dz) > 0.001f)
        {
            foreach (string name in AtToiletWall)
                foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) { Undo.RecordObject(t, "Fit Bathroom + Bed"); t.position += Vector3.forward * dz; }
            // The bathroom's ceiling vent (the corridor has one too, at X < 1.5).
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                if (t.name == "CeilingVent" && t.position.x > 1.6f) { Undo.RecordObject(t, "Fit Bathroom + Bed"); t.position += Vector3.forward * dz; }
        }

        // The solid wall behind the toilet, next to the bathroom's other walls.
        Transform block = FindIn(room, "Wall_BehindToilet");
        if (block == null && BathInnerStart > 0.001f)
        {
            block = Box(back.parent, "Wall_BehindToilet", 0f, 0f, 0f, 1f, 1f, 1f, WallWhite).transform;
            Undo.RegisterCreatedObjectUndo(block.gameObject, "Fit Bathroom + Bed");
        }
        if (block != null)
        {
            Undo.RecordObject(block, "Fit Bathroom + Bed");
            block.position = new Vector3(back.position.x, back.position.y, BathInnerStart / 2f);
            block.localScale = new Vector3(back.localScale.x, back.localScale.y, BathInnerStart);
        }
    }

    // The shower: a square from ShowerFront to the inside of the back wall.
    static void FitShower(Transform room)
    {
        float front = ShowerFront, backInner = BathLength - 0.1f, mid = (front + backInner) / 2f;
        SpanZ(room, "ShowerTray",        front, backInner);
        SpanZ(room, "ShowerGlass_Side",  front, backInner);
        SpanZ(room, "ShowerFrame_Side",  front, backInner);
        foreach (string n in new[] { "ShowerGlass_Front", "ShowerFrame_Front", "ShowerFrame_Post" }) SetZ(n, front);
        foreach (string n in new[] { "ShowerRail", "ShowerHead" }) SetZ(n, mid);

        void SetZ(string name, float z)
        {
            Transform t = FindIn(room, name);
            if (t == null) return;
            Undo.RecordObject(t, "Fit Bathroom + Bed");
            t.position = new Vector3(t.position.x, t.position.y, z);
        }
    }

    // Makes a box run from z0 to z1 along Z (keeps its X, Y, height and thickness).
    static void SpanZ(Transform room, string name, float z0, float z1)
    {
        Transform t = FindIn(room, name);
        if (t == null) return;
        Undo.RecordObject(t, "Fit Bathroom + Bed");
        Vector3 p = t.position;
        t.position = new Vector3(p.x, p.y, (z0 + z1) / 2f);
        Vector3 s = t.localScale;
        t.localScale = new Vector3(s.x, s.y, z1 - z0);
    }
}
