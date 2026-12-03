// BlockoutBuilder.Widen.cs
// Part of BlockoutBuilder. Makes the room a little wider than real life, so the corridor feels less cramped.
//
// The real room is 2.7 m wide, and all the numbers in the other builder files are the REAL ones.
// After the room is built, this step pulls the whole bathroom / bed side ExtraWidth further from the
// kitchen side:
//   - everything on that side (centre at X >= 1.4: bathroom, its door + rail + my clothes, bed, wall panel,
//     the window's right side, ...) moves over by ExtraWidth,
//   - the pieces that span the room (floor, ceiling, entry wall, lowered ceiling, window wall, window frame,
//     glass, sill, blind) stretch by ExtraWidth, keeping their kitchen-side edge where it was,
//   - things that sit in the middle (room + corridor ceiling lights, the window's middle bar + handles,
//     the flip-flops beside the bed) move by half, so they stay in the middle.
// The kitchen, wardrobe and desk don't move. So the corridor gets ExtraWidth wider.
// The front door then moves over by half, so it stays centred in the corridor (as it is in real life):
// opening X 0.7-1.6 instead of 0.6-1.5, with the wall beside it on both sides adjusted to match.
//
// Bilbao > Widen Room  does this to the room that's open now (it only ever happens once:
// if the floor is already wider than 2.7 m it does nothing). A fresh Build Block-out does it automatically.

using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static partial class BlockoutBuilder
{
    public const float RealWidth  = 2.7f;                    // the real room, as measured
    public const float ExtraWidth = 0.2f;                    // added to the corridor for comfort
    public const float RoomWidth  = RealWidth + ExtraWidth;  // the room as built: 2.9 m
    const float SideSplit = 1.4f;                            // centre X at or beyond this = bathroom / bed side

    static readonly HashSet<string> StretchAcross = new HashSet<string> {
        "Floor", "Ceiling", "Entry_Right", "Bulkhead_Kitchen",
        "Window_Below", "Window_Above", "Frame_Bottom", "Frame_Top", "Glass", "Sill", "BlindBox" };
    static readonly HashSet<string> MoveHalf = new HashSet<string> {
        "Downlight_1", "Downlight_2", "Ceiling_Light_1", "Ceiling_Light_2",
        "Corridor_Light", "Downlight_Hall", "SmokeDetector",
        "Frame_Middle", "Handle_1", "Handle_2", "FlipFlop_L", "FlipFlop_R" };
    static readonly HashSet<string> LeaveAlone = new HashSet<string> { "View_Placeholder" };
    // The front door and everything on it / around its opening (centred in the corridor).
    static readonly string[] DoorParts = {
        "EntryDoor", "Entry_AboveDoor", "Trim_Top", "DoorHandle_Rose", "DoorHandle_Lever", "DoorLock" };
    const float RealDoorCentre = 1.05f;    // middle of the real opening, X 0.6-1.5

    [MenuItem("Bilbao/Widen Room")]
    public static void WidenOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        if (!WidenRoom(room.transform))
        {
            // Widened by an earlier version of this tool, before the door was centred: just centre the door.
            if (CentreDoor(room.transform))
            {
                PhotoTextures.Apply();   // also saves the scene
                EditorUtility.DisplayDialog("Door centred", "The front door is now centred in the corridor.\n\n" +
                    "Run Bilbao > Lighting Test: Golden Hour again to re-bake the lighting.", "OK");
            }
            else EditorUtility.DisplayDialog("Already wide", "The room is already " + RoomWidth + " m wide.", "OK");
            return;
        }
        // The player starts in the middle of the (now wider) corridor.
        GameObject player = GameObject.Find("PlayerCapsule");
        if (player != null)
        {
            Undo.RecordObject(player.transform, "Widen Room");
            player.transform.position += Vector3.right * (ExtraWidth / 2f);
        }
        PhotoTextures.Apply();   // real-size planks on the wider floor etc. (also saves the scene)
        EditorUtility.DisplayDialog("Room widened",
            "The room is now " + RoomWidth + " m wide (corridor +" + ExtraWidth * 100f + " cm).\n\n" +
            "The baked lighting is from the old shape: run Bilbao > Lighting Test: Golden Hour again to re-bake it.", "OK");
    }

    static bool IsWidened(Transform room)
    {
        Transform floor = FindIn(room, "Floor");
        return floor != null && floor.localScale.x > RealWidth + 0.01f;
    }

    // For the "Add ..." menus: they rebuild their group at the real (narrow) positions,
    // so if the room has been widened, move that group's bathroom / bed side pieces over again.
    static void KeepWide(Transform room, string group)
    {
        Transform g = FindIn(room, group);
        if (g == null) return;
        if (IsShortened(room)) Shorten(g);   // (BlockoutBuilder.Shorten.cs) - Z only, so the order doesn't matter
        if (!IsWidened(room)) return;
        Widen(g);
        // Door handles made at the real door position follow the centred door.
        if (DoorIsCentred(room))
            foreach (string name in DoorParts)
            {
                Transform t = FindIn(g, name);
                if (t != null) Shift(t, ExtraWidth / 2f);
            }
    }

    static bool DoorIsCentred(Transform room)
    {
        Transform door = FindIn(room, "EntryDoor");
        return door != null && door.position.x > RealDoorCentre + 0.01f;
    }

    // Moves the front door (and its opening) over by half the extra width. Returns false if already done.
    static bool CentreDoor(Transform room)
    {
        if (DoorIsCentred(room)) return false;
        float half = ExtraWidth / 2f;
        foreach (string name in DoorParts)
        {
            Transform t = FindIn(room, name);
            if (t != null) Shift(t, half);
        }
        // The wall left of the door gets longer, the wall right of it shorter.
        MoveEdges(FindIn(room, "Entry_Left"),  0f,   half);
        MoveEdges(FindIn(room, "Entry_Right"), half, 0f);
        return true;
    }

    // Moves the left (-X) and right (+X) ends of a box by these amounts.
    static void MoveEdges(Transform t, float left, float right)
    {
        if (t == null) return;
        Undo.RecordObject(t, "Widen Room");
        Vector3 s = t.localScale;
        t.localScale = new Vector3(s.x + right - left, s.y, s.z);
        t.position += Vector3.right * ((left + right) / 2f);
    }

    // Returns false if the room was already widened.
    static bool WidenRoom(Transform room)
    {
        if (IsWidened(room)) return false;
        Undo.SetCurrentGroupName("Widen Room");
        foreach (Transform child in Children(room)) Widen(child);
        CentreDoor(room);
        return true;
    }

    static void Widen(Transform t)
    {
        if (LeaveAlone.Contains(t.name)) return;

        if (StretchAcross.Contains(t.name))
        {
            // Box centred on its position: grow it, and move the centre half as far, so the left edge stays.
            Undo.RecordObject(t, "Widen Room");
            Vector3 s = t.localScale;
            t.localScale = new Vector3(s.x + ExtraWidth, s.y, s.z);
            t.position += Vector3.right * (ExtraWidth / 2f);
            return;
        }
        if (MoveHalf.Contains(t.name)) { Shift(t, ExtraWidth / 2f); return; }

        // A plain folder (nothing on it but its Transform): look at what's inside instead.
        if (t.GetComponents<Component>().Length == 1)
        {
            foreach (Transform child in Children(t)) Widen(child);
            return;
        }

        // A thing (or a moving door with things on it): which side of the room is it on?
        if (Centre(t).x >= SideSplit) Shift(t, ExtraWidth);
    }

    static void Shift(Transform t, float dx)
    {
        Undo.RecordObject(t, "Widen Room");
        t.position += Vector3.right * dx;
    }

    // The middle of everything visible on t (and its children), or its position if nothing is visible.
    static Vector3 Centre(Transform t)
    {
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0 || t.GetComponent<ParticleSystem>() != null) return t.position;
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
        return b.center;
    }

    // A copy of the child list, so moving things around doesn't upset the loop.
    static List<Transform> Children(Transform t)
    {
        var list = new List<Transform>();
        foreach (Transform c in t) list.Add(c);
        return list;
    }
}
