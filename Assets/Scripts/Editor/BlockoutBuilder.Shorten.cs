// BlockoutBuilder.Shorten.cs
// Part of BlockoutBuilder. Makes the room shorter (along Z, entry -> window) to match the photos.
//
// The other builder files still place the kitchen side with the old sketch numbers (room 5.5 m long).
// After the room is built, this step squeezes it:
//   - the solid wall beside the kitchenette (entry corner, Z 0-1.0) gets PierCut shorter, so the
//     kitchenette, wardrobe, desk and everything on/around them move PierCut toward the entry;
//   - the gap between the desk's end and the window wall shrinks from 30 cm to 3 cm (DeskGapCut),
//     so the window wall (window, sill, blind, view, suitcases) moves PierCut + DeskGapCut toward the entry;
//   - the bathroom / bed side doesn't move (its numbers in BlockoutBuilder.cs are already the real ones:
//     the bed's length is worked out so its foot keeps the 35 cm suitcase gap to the window);
//   - pieces that span a squeezed stretch (floor, ceiling, long side walls, the lowered ceiling over the
//     kitchen, the wall block itself, the oak panel along the bed) get shorter instead of moving.
// The bin that stood in the old desk gap goes under the desk, at the wardrobe end.
//
// Bilbao > Shorten Room  does this to the room that's open now (once: if the floor is already shorter
// than 5.5 m it does nothing). A fresh Build Block-out does it automatically, and every "Add ..." menu keeps it.

using UnityEngine;
using UnityEditor;

public static partial class BlockoutBuilder
{
    public const float SketchLength = 5.5f;   // the room in the sketch, which the kitchen-side numbers use
    const float PierEnd    = 1.0f;            // the wall block beside the kitchenette ran Z 0-1.0
    const float PierCut    = 0.2f;            // ...now 0.8 m
    const float DeskEnd    = 5.2f;            // the desk's far end (sketch numbers)
    // Where the jump happens on the kitchen side: in the middle of the old 30 cm gap, where nothing stands,
    // so the desk / shelf end panels (which end right at 5.2) can never straddle it.
    const float KitchenSplit = 5.3f;
    const float DeskGapCut = 0.27f;           // desk-to-window gap 0.30 -> 0.03 m
    public const float RoomLength = SketchLength - PierCut - DeskGapCut;   // 5.03 m
    const float SuitcaseGap = 0.35f;          // bed foot to window wall, just enough for the suitcase

    [MenuItem("Bilbao/Shorten Room")]
    public static void ShortenOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        if (!ShortenRoom(room.transform))
        {
            if (RepairDeskEnd(room.transform) > 0)
            {
                PhotoTextures.Apply();   // also saves the scene
                EditorUtility.DisplayDialog("Desk + shelf fixed",
                    "Fixed the desk and shelf box ends.\n\nRun Bilbao > Lighting Test: Golden Hour to re-bake the lighting.", "OK");
            }
            else EditorUtility.DisplayDialog("Already shorter", "The room is already " + RoomLength + " m long.", "OK");
            return;
        }
        FitBathroomAndBed();   // bed to its new length, bedding/hoodie/suitcases rebuilt (also saves the scene)
        EditorUtility.DisplayDialog("Room shortened",
            "The room is now " + RoomLength + " m long.\n\n" +
            "Run Bilbao > Lighting Test: Golden Hour to re-bake the lighting.", "OK");
    }

    static bool IsShortened(Transform room)
    {
        Transform floor = FindIn(room, "Floor");
        return floor != null && floor.localScale.z < SketchLength - 0.01f;
    }

    // Returns false if the room was already shortened.
    static bool ShortenRoom(Transform room)
    {
        if (IsShortened(room)) return false;
        Undo.SetCurrentGroupName("Shorten Room");
        foreach (Transform child in Children(room)) Shorten(child);
        BinUnderDesk(room);
        return true;
    }

    // Where a Z (sketch numbers) ends up in the shorter room.
    static float ShortZ(float z, bool bedSide)
    {
        if (z > (bedSide ? DeskEnd : KitchenSplit)) return z - PierCut - DeskGapCut;   // the window wall
        if (bedSide || z <= 0f) return z;                             // bathroom / bed side, entry wall
        if (z <= PierEnd) return z * (PierEnd - PierCut) / PierEnd;   // along the shorter wall block
        return z - PierCut;                                           // kitchenette, wardrobe, desk
    }

    // For tools that place kitchen-side things at sketch numbers into a room that may already be shorter.
    static float KitchenZ(Transform room, float z) => IsShortened(room) ? ShortZ(z, false) : z;

    static void Shorten(Transform t)
    {
        // A plain folder (nothing on it but its Transform): look at what's inside instead.
        // (An empty one with no children is a marker, e.g. where a prompt floats: it moves like a thing.)
        if (t.GetComponents<Component>().Length == 1 && t.childCount > 0)
        {
            foreach (Transform child in Children(t)) Shorten(child);
            return;
        }

        // A thing (or a moving door with things on it): which side, and where are its two ends along Z?
        // Measured from what you see; an invisible collider (cupboard bodies) from its box instead.
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        BoxCollider onlyCollider = renderers.Length == 0 ? t.GetComponent<BoxCollider>() : null;
        Bounds b = renderers.Length > 0 && t.GetComponent<ParticleSystem>() == null
            ? renderers[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (Renderer r in renderers) if (t.GetComponent<ParticleSystem>() == null) b.Encapsulate(r.bounds);
        if (onlyCollider != null)
        {
            b = new Bounds(t.TransformPoint(onlyCollider.center), Vector3.Scale(onlyCollider.size, t.lossyScale));
            Undo.RecordObject(onlyCollider, "Shorten Room");
            float cz = b.center.z;
            float n0c = ShortZ(b.min.z, b.center.x >= SideSplit), n1c = ShortZ(b.max.z, b.center.x >= SideSplit);
            // Move the collider's box (its object sits at the room's origin), and stretch it if needed.
            Vector3 c = onlyCollider.center, s = onlyCollider.size;
            onlyCollider.center = new Vector3(c.x, c.y, c.z + ((n0c + n1c) / 2f - cz) / Mathf.Max(1e-4f, t.lossyScale.z));
            onlyCollider.size = new Vector3(s.x, s.y, (n1c - n0c) / Mathf.Max(1e-4f, t.lossyScale.z));
            return;
        }
        bool bedSide = b.center.x >= SideSplit;
        float z0 = b.min.z, z1 = b.max.z;
        float n0 = ShortZ(z0, bedSide), n1 = ShortZ(z1, bedSide);

        Undo.RecordObject(t, "Shorten Room");
        bool stretchy = t.childCount == 0 && IsBox(t) && z1 - z0 > 0.01f && Mathf.Abs((n1 - n0) - (z1 - z0)) > 0.002f;
        if (stretchy)
        {
            // Spans a squeezed stretch: keep both ends where they belong, so it gets shorter.
            t.position += Vector3.forward * ((n0 + n1) / 2f - (z0 + z1) / 2f);
            Vector3 s = t.localScale;
            t.localScale = new Vector3(s.x, s.y, s.z * (n1 - n0) / (z1 - z0));
        }
        else
        {
            float c = (z0 + z1) / 2f;
            t.position += Vector3.forward * (ShortZ(c, bedSide) - c);
        }
    }

    // A plain box (cube mesh, lined up with the room), so stretching its Z scale stretches it along Z.
    static bool IsBox(Transform t)
    {
        MeshFilter mf = t.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return false;
        string n = mf.sharedMesh.name;
        bool cube = n == "Cube" || n.StartsWith("MetreCube_") || n.StartsWith("RoundCube_");
        return cube && Quaternion.Angle(t.rotation, Quaternion.identity) < 0.5f;
    }

    // An earlier version of this tool split the room exactly at the desk's end (Z 5.2), so the boxes that end
    // right there got squashed: shelf box and desk end panels turned into thick blocks, the desk top, shelf top,
    // cork board and socket strip came out 27 cm short. This puts them back (moved 20 cm like the rest of the
    // desk, real size again). Returns how many it fixed.
    static readonly (string name, float length)[] DeskEndBoxes =
    {
        ("DeskTop", 1.4f), ("ShelfTop", 1.4f), ("SocketStrip", 1.4f), ("CorkBoard", 1.4f),
        ("EndPanel", 0.04f), ("ShelfSide_R", 0.02f),
    };

    static int RepairDeskEnd(Transform room)
    {
        int fixedCount = 0;
        foreach (var (name, length) in DeskEndBoxes)
        {
            Transform t = FindIn(room, name);
            if (t == null) continue;
            float squashed = length - DeskGapCut;                      // what the old split turned its length into
            if (Mathf.Abs(t.localScale.z - squashed) > 0.01f) continue; // fine already
            Undo.RecordObject(t, "Fix Desk + Shelf");
            // The old split moved its middle by -(PierCut + DeskGapCut / 2); it should have moved -PierCut.
            t.position += Vector3.forward * (DeskGapCut / 2f);
            t.localScale = new Vector3(t.localScale.x, t.localScale.y, length);
            fixedCount++;
        }
        return fixedCount;
    }

    // The bin used to stand in the 30 cm gap at the desk's end: now it goes under the desk, wardrobe end.
    static void BinUnderDesk(Transform room)
    {
        foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != "Bin" || t.position.z < 4.5f) continue;   // (the kitchen has a bin under the sink too)
            Undo.RecordObject(t, "Shorten Room");
            t.position = new Vector3(0.25f, t.position.y, ShortZ(BinUnderDeskZ, false));
        }
    }
    const float BinUnderDeskZ = 3.98f;   // sketch numbers: desk runs Z 3.8-5.2
}
