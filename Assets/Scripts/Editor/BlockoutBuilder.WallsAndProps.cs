// BlockoutBuilder.WallsAndProps.cs
// Part of BlockoutBuilder (a "partial" class: same class, split over two files to keep each one readable).
//
// From the 3 Dec 2026 photos (kitchen sink, bathroom sink, toilet shelves):
//   - the short wall that sticks out between the entry nook and the kitchen (oak panel on its kitchen side),
//   - the tiled pipe box in the bathroom corner between the sink and the toilet
//     (the toilet and its two shelves sit beside it, in the gap up to the door),
//   - a real recessed steel sink with a gooseneck tap + water filter,
//   - the two-tier white wire dish rack on the blue hex-pattern mat,
//   - the black jug kettle (handle, spout, lid, water window),
//   - the bed frame + headboard widened to line up with the bathroom wall's corner,
//   - the cardboard box moved from the floor onto the top of the wardrobe,
//   - the desk chair pushed in under the desk.
//
// Bilbao > Add Walls + Kitchen Props  swaps these into the room that's open now WITHOUT rebuilding it,
// so hand edits are kept. Running it again replaces them (no duplicates).

using UnityEngine;
using UnityEditor;
using System.IO;

public static partial class BlockoutBuilder
{
    // Bed across the room: from the bathroom wall's corridor face (X 1.5) to the oak wall panel (X 2.68).
    const float BedLeft = 1.5f, BedRight = 2.68f;
    const float BedCentre = (BedLeft + BedRight) / 2f;
    const float MattressWidth = BedRight - BedLeft - 0.05f;     // 2.5 cm of frame showing each side
    // Cardboard box on the wardrobe top (Y 2.25); only 25 cm to the ceiling there.
    static readonly Vector3 CardboardBoxPos  = new Vector3(0.3f, 2.36f, 3.35f);
    static readonly Vector3 CardboardBoxSize = new Vector3(0.4f, 0.22f, 0.3f);
    // Desk chair pushed in: its back ends up at X 0.58, just past the desktop's edge (X 0.5).
    const float ChairPushIn = 0.42f;

    [MenuItem("Bilbao/Add Walls + Kitchen Props")]   // also fits the bed + moves the box
    public static void AddWallsAndPropsToOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        materialCache.Clear();
        Undo.SetCurrentGroupName("Add Walls + Kitchen Props");
        BuildWallsAndProps(room.transform);
        KeepWide(room.transform, "WallsAndProps");
        FitBedAndBox(room.transform);
        SoftFurnishings.Apply(room);   // re-drape the duvet + pillow over the wider mattress
        PhotoTextures.Apply();   // wood grain / granite / tiles on the new pieces, rounded edges (also saves the scene)
        Debug.Log("Added the wall corners, sink, dish rack and kettle; widened the bed; box on the wardrobe.");
    }

    static void BuildWallsAndProps(Transform room)
    {
        // ---- Remove an earlier run, and the simpler versions these replace ----
        RemoveByName(room, "WallsAndProps");
        Transform kitchenGroup = FindIn(room, "Kitchen");   // Room/Kitchen ("Sink" and "Tap" also exist in the bathroom)
        if (kitchenGroup != null)
            foreach (string name in new[] { "Sink", "Tap" }) RemoveByName(kitchenGroup, name);
        foreach (string name in new[] {
                     "Countertop", "TapSpout", "BlueCloth", "DishRack", "Kettle", "WaterFilter",
                     "Rack_Base", "Rack_Back", "Rack_Front", "Rack_Pan", "Rack_Plate1", "Rack_Plate2",
                     "SinkTrap", "SinkUnit_Top",
                     "ToiletTank", "ToiletBowl", "TowelShelf", "Towels", "UpperShelf", "ToiletRolls", "ToiletBrush",
                     "Mop_Stick", "Mop_Head", "CoatHook", "Jacket", "Trim_Left" })
            RemoveByName(room, name);

        Transform g = Group(room, "WallsAndProps");
        Undo.RegisterCreatedObjectUndo(g.gameObject, "Add Walls + Kitchen Props");

        BuildExtraWalls(Group(g, "ExtraWalls"));
        BuildKitchenSink(Group(g, "KitchenSink"));
        Transform rack = Group(g, "DishRack");
        BuildDishRack(rack);
        rack.localPosition += Vector3.forward * RackShift;   // right next to the sink
        BuildKettle(g);
        FitHobEnd(room);
    }

    // Kitchen layout along the counter (Z 1.0-2.8), from the entry end: sink, dish rack, empty granite, hob.
    const float SinkStart = 1.06f, SinkEnd = 1.46f;   // basin hole, 6 cm from the end wall
    const float RackShift = -0.14f;                  // dish rack (built at Z 1.62-2.0) slid up against the sink
    const float HobCentre = 2.52f;                   // hob 3 cm from the wardrobe end (Z 2.27-2.77)

    // The hob and the pots on it, at the wardrobe end (they're made by Build Block-out, so move them here).
    static void FitHobEnd(Transform room)
    {
        SetZ("Hob", HobCentre);
        SetZ("SteelPot", HobCentre - 0.12f);
        SetZ("RedPot", HobCentre + 0.13f);
        SetZ("RedPotLid", HobCentre + 0.13f);

        void SetZ(string name, float z)
        {
            Transform t = FindIn(room, name);
            if (t == null) return;
            Undo.RecordObject(t, "Add Walls + Kitchen Props");
            t.position = new Vector3(t.position.x, t.position.y, KitchenZ(room, z));
        }
    }

    // ======================================================================
    // The two bits of wall from the photos
    // ======================================================================
    static void BuildExtraWalls(Transform p)
    {
        // 1. Kitchen: the corner between the front door and the kitchen is solid wall - one block from the
        //    entry wall up to the kitchen (Z 0-1.0), flush with the cabinet fronts (X 0.6), floor to lowered ceiling.
        //    White on the corridor side; the oak backsplash wraps onto its kitchen side.
        //    (Names start with "Wall" so RoundedEdges leaves them square where they meet the real walls.)
        Box(p, "Wall_KitchenPier", 0.3f, 1.125f, 0.5f,   0.6f, 2.25f, 1.0f,  WallWhite);
        Box(p, "Pier_OakPanel",    0.3f, 1.21f,  1.004f, 0.6f, 0.58f, 0.008f, Oak, solid: false);

        // Coat hook + jacket on the block's corridor side, just inside the front door.
        Box(p, "CoatHook", 0.625f, 1.7f,  0.45f,  0.05f, 0.03f, 0.03f, Steel, solid: false);
        Box(p, "Jacket",   0.65f,  1.35f, 0.45f,  0.1f,  0.65f, 0.4f,  Navy,  solid: false);

        // The mop leans against it, next to the kitchen (photo 3).
        Material mopBlue = Mat("Mop_Blue", new Color(0.35f, 0.7f, 0.8f), 0.4f);
        GameObject stick = Cyl(p, "Mop_Stick", 0.7f, 0.7f, 0.85f, 0.025f, 1.35f, mopBlue);
        stick.transform.localRotation = Quaternion.Euler(0f, 0f, 8f);   // top resting on the wall
        Box(p, "Mop_Head", 0.79f, 0.03f, 0.85f, 0.12f, 0.05f, 0.28f, Grey, solid: false);

        // 2. Bathroom: the tiled pipe box in the corner of the entry wall and the outer wall.
        //    Its side faces the sink (photo 1); the toilet sits beside it, in the gap up to the door (photo 2).
        //    Everything here stands against the solid wall behind the toilet (Z = BathInnerStart).
        float w0 = BathInnerStart;
        Box(p, "Wall_BathShaft", 2.525f, 1.125f, w0 + 0.325f,  0.35f, 2.25f, 0.65f, Tile);

        // Toilet, now between the pipe box (X 2.35) and the door-side wall (X 1.6).
        Box(p, "ToiletTank", 2.0f, 0.6f, w0 + 0.1f,   0.36f, 0.4f, 0.18f, WhiteGloss);
        Box(p, "ToiletBowl", 2.0f, 0.2f, w0 + 0.4f,   0.36f, 0.4f, 0.5f,  WhiteGloss);
        Cyl(p, "ToiletBrush", 2.27f, 0.2f, w0 + 0.12f, 0.09f, 0.38f, Mat("Plastic_Blue", new Color(0.22f, 0.33f, 0.82f), 0.5f));

        // Two white shelves across the niche above it: towels below, toilet rolls on top (photo 2).
        Material loo = Mat("ToiletPaper", new Color(0.86f, 0.91f, 0.98f), 0.3f);
        Box(p, "TowelShelf",  1.99f, 1.65f, w0 + 0.13f,  0.66f, 0.02f, 0.25f, WhiteGloss, solid: false);
        Box(p, "Towels",      1.99f, 1.71f, w0 + 0.13f,  0.35f, 0.1f,  0.2f,  Bedding, solid: false);
        Box(p, "UpperShelf",  1.99f, 2.0f,  w0 + 0.13f,  0.66f, 0.02f, 0.25f, WhiteGloss, solid: false);
        Box(p, "ToiletRolls", 1.99f, 2.1f,  w0 + 0.13f,  0.35f, 0.18f, 0.2f,  loo, solid: false);
    }

    // ======================================================================
    // Kitchen sink: the granite top now has a hole, with a brushed-steel basin dropped into it.
    // Counter: X 0-0.62, Z 1.0-2.8, Y 0.88-0.92. Basin hole: X 0.13-0.51, Z 1.06-1.46, 16 cm deep:
    // right at the entry end, like the video, so there's a long empty stretch of granite before the hob.
    // ======================================================================
    static void BuildKitchenSink(Transform p)
    {
        const float x0 = 0.13f, x1 = 0.51f, z0 = SinkStart, z1 = SinkEnd;
        const float top = 0.92f, bottom = 0.75f;
        float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;

        // Granite top in four pieces around the hole.
        Box(p, "Countertop_Left",  0.31f, 0.9f, (1.0f + z0) / 2f,  0.62f, 0.04f, z0 - 1.0f, Granite);
        Box(p, "Countertop_Right", 0.31f, 0.9f, (z1 + 2.8f) / 2f,  0.62f, 0.04f, 2.8f - z1, Granite);
        Box(p, "Countertop_Back",  x0 / 2f, 0.9f, cz,              x0,    0.04f, z1 - z0,   Granite);
        Box(p, "Countertop_Front", (x1 + 0.62f) / 2f, 0.9f, cz,    0.62f - x1, 0.04f, z1 - z0, Granite);

        // Basin: bottom + four walls, with a flat rim lying on the counter around the hole.
        Material steel = BrushedSteel();
        float h = top - bottom;
        Box(p, "Sink_Bottom", cx, bottom + 0.005f, cz,   x1 - x0, 0.01f, z1 - z0, steel, solid: false);
        Box(p, "Sink_WallBack",  x0 + 0.005f, bottom + h / 2f, cz,  0.01f, h, z1 - z0, steel, solid: false);
        Box(p, "Sink_WallFront", x1 - 0.005f, bottom + h / 2f, cz,  0.01f, h, z1 - z0, steel, solid: false);
        Box(p, "Sink_WallLeft",  cx, bottom + h / 2f, z0 + 0.005f,  x1 - x0, h, 0.01f, steel, solid: false);
        Box(p, "Sink_WallRight", cx, bottom + h / 2f, z1 - 0.005f,  x1 - x0, h, 0.01f, steel, solid: false);
        const float rim = 0.02f, rimY = top + 0.0015f;
        Box(p, "Sink_RimBack",  x0 - rim / 2f, rimY, cz,  rim, 0.003f, z1 - z0 + 2f * rim, steel, solid: false);
        Box(p, "Sink_RimFront", x1 + rim / 2f, rimY, cz,  rim, 0.003f, z1 - z0 + 2f * rim, steel, solid: false);
        Box(p, "Sink_RimLeft",  cx, rimY, z0 - rim / 2f,  x1 - x0, 0.003f, rim, steel, solid: false);
        Box(p, "Sink_RimRight", cx, rimY, z1 + rim / 2f,  x1 - x0, 0.003f, rim, steel, solid: false);
        Cyl(p, "Sink_Drain",     cx, bottom + 0.011f,  cz, 0.075f, 0.002f, Steel);
        Cyl(p, "Sink_DrainHole", cx, bottom + 0.0125f, cz, 0.035f, 0.002f, Black);

        // Gooseneck tap at the back, curving over the basin, with the white water filter on its tip.
        const float tapX = 0.07f, riseTop = 1.18f, bend = 0.06f;
        float tapZ = cz;
        Cyl(p, "Tap_Base",  tapX, top + 0.015f, tapZ, 0.05f, 0.03f, Steel);
        Pipe(p, "Tap_Riser", new Vector3(tapX, top + 0.03f, tapZ), new Vector3(tapX, riseTop, tapZ), 0.024f, Steel);
        Vector3 bendCentre = new Vector3(tapX + bend, riseTop, tapZ);
        Vector3 prev = new Vector3(tapX, riseTop, tapZ);
        for (int i = 1; i <= 6; i++)   // half circle, in 6 short straight bits
        {
            float a = Mathf.PI * (1f - i / 6f);
            Vector3 next = bendCentre + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * bend;
            Pipe(p, "Tap_Bend_" + i, prev, next, 0.024f, Steel);
            prev = next;
        }
        Vector3 spoutEnd = prev + Vector3.down * 0.04f;
        Pipe(p, "Tap_Spout", prev, spoutEnd, 0.022f, Steel);
        Box(p, "Tap_Lever", tapX, top + 0.05f, tapZ + 0.04f,  0.012f, 0.012f, 0.06f, Steel, solid: false);
        Cyl(p, "WaterFilter",   spoutEnd.x, spoutEnd.y - 0.04f, tapZ - 0.035f, 0.05f, 0.08f, WhiteGloss);
        Box(p, "WaterFilter_Arm", spoutEnd.x, spoutEnd.y - 0.01f, tapZ - 0.017f, 0.015f, 0.015f, 0.03f, WhiteGloss, solid: false);

        // Under the sink, inside the cupboard: the cupboard roof with a hole for the basin, and the waste pipe.
        Material carcass = Mat("CarcassWhite", new Color(0.93f, 0.93f, 0.91f), 0.3f);
        const float roofY = 0.871f, roofT = 0.018f, roofD = 0.58f;
        Box(p, "SinkUnitRoof_Back",  x0 / 2f, roofY, 1.3f,  x0, roofT, 0.6f, carcass, solid: false);
        Box(p, "SinkUnitRoof_Front", (x1 + roofD) / 2f, roofY, 1.3f,  roofD - x1, roofT, 0.6f, carcass, solid: false);
        Box(p, "SinkUnitRoof_Left",  cx, roofY, (1.0f + z0) / 2f,  x1 - x0, roofT, z0 - 1.0f, carcass, solid: false);
        Box(p, "SinkUnitRoof_Right", cx, roofY, (z1 + 1.6f) / 2f,  x1 - x0, roofT, 1.6f - z1, carcass, solid: false);
        Cyl(p, "SinkTrap",      cx, 0.62f, cz,  0.05f, 0.26f, Grey);
        Cyl(p, "SinkTrap_Pipe", (cx + 0.02f) / 2f, 0.5f, cz,  0.04f, cx - 0.02f, Grey, axis: 'x');
    }

    // ======================================================================
    // Dish rack: white wire, two tiers, on the blue hex mat right of the sink (photo 3).
    // Lower basket X 0.22-0.56, Z 1.66-1.96 (plates + the black pan stand in it),
    // upper shelf at the front, X 0.42-0.58, for cups.
    // ======================================================================
    static void BuildDishRack(Transform p)
    {
        // The mat: light blue with darker hexagon outlines, drawn in code.
        Material mat = Mat("BlueCloth", new Color(0.45f, 0.65f, 0.85f), 0.05f);
        Texture2D hex = HexMatTexture();
        if (hex != null && mat.GetTexture("_BaseMap") != hex)
        {
            mat.SetTexture("_BaseMap", hex);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
        }
        Box(p, "BlueCloth", 0.39f, 0.9215f, 1.81f,  0.42f, 0.003f, 0.38f, mat, solid: false);

        Material wire = WhiteGloss;
        const float w = 0.006f;                       // wire thickness
        const float x0 = 0.22f, x1 = 0.56f, z0 = 1.66f, z1 = 1.96f;
        const float yLow = 0.935f, yRim = 1.0f;
        float cz = (z0 + z1) / 2f, len = z1 - z0;

        // Lower basket: rails at the bottom and along the rim, cross wires along the bottom.
        foreach (float y in new[] { yLow, yRim })
        {
            Box(p, "Rack_RailBack",  x0, y, cz, w, w, len, wire, solid: false);
            Box(p, "Rack_RailFront", x1, y, cz, w, w, len, wire, solid: false);
            Box(p, "Rack_RailLeft",  (x0 + x1) / 2f, y, z0, x1 - x0, w, w, wire, solid: false);
            Box(p, "Rack_RailRight", (x0 + x1) / 2f, y, z1, x1 - x0, w, w, wire, solid: false);
        }
        for (float z = z0 + 0.05f; z < z1 - 0.01f; z += 0.05f)
            Box(p, "Rack_Cross", (x0 + x1) / 2f, yLow, z, x1 - x0, w, w, wire, solid: false);
        // Plate prongs: two rows of short upright wires.
        foreach (float px in new[] { 0.25f, 0.38f })
            for (float z = z0 + 0.04f; z < z1 - 0.01f; z += 0.05f)
                Box(p, "Rack_Prong", px, yLow + 0.035f, z, w, 0.07f, w, wire, solid: false);
        // Back corner posts (rim height), front posts carry the upper shelf.
        foreach (float z in new[] { z0, z1 })
        {
            Box(p, "Rack_PostBack",  x0, (0.925f + yRim) / 2f, z, w, yRim - 0.925f, w, wire, solid: false);
            Box(p, "Rack_PostFront", x1 + 0.02f, (0.925f + 1.17f) / 2f, z, w, 1.17f - 0.925f, w, wire, solid: false);
            Box(p, "Rack_PostMid",   0.42f, (yRim + 1.17f) / 2f, z, w, 1.17f - yRim, w, wire, solid: false);
        }
        // Upper shelf.
        const float ux0 = 0.42f, ux1 = 0.58f, yUp = 1.17f;
        Box(p, "Rack_UpperBack",  ux0, yUp, cz, w, w, len, wire, solid: false);
        Box(p, "Rack_UpperFront", ux1, yUp, cz, w, w, len, wire, solid: false);
        for (float z = z0; z <= z1 + 0.001f; z += 0.05f)
            Box(p, "Rack_UpperCross", (ux0 + ux1) / 2f, yUp, z, ux1 - ux0, w, w, wire, solid: false);

        // What's drying: the black pan (handle up), two white plates, a pink sponge bowl on top.
        Quaternion standing = Quaternion.Euler(90f, 0f, 0f);   // flat face toward the sink / the kettle
        Cyl(p, "Rack_Pan",    0.30f, 1.07f, 1.70f, 0.24f, 0.012f, Black).transform.localRotation = standing;
        Box(p, "Rack_PanHandle", 0.30f, 1.26f, 1.70f, 0.025f, 0.15f, 0.012f, Black, solid: false);
        Cyl(p, "Rack_Plate1", 0.31f, 1.06f, 1.80f, 0.22f, 0.01f, WhiteGloss).transform.localRotation = standing;
        Cyl(p, "Rack_Plate2", 0.31f, 1.05f, 1.88f, 0.20f, 0.01f, WhiteGloss).transform.localRotation = standing;
        Cyl(p, "Rack_SpongeBowl", 0.5f, 1.2f, 1.85f, 0.1f, 0.05f, Pink);
    }

    // ======================================================================
    // Kettle: black jug kettle on its base, between the dish rack and the paper towels,
    // turned so the handle points out toward the room and the spout toward the rack.
    // ======================================================================
    static void BuildKettle(Transform parent)
    {
        Material body   = Mat("Kettle_Black",  new Color(0.03f, 0.03f, 0.035f), 0.8f);
        Material window = Mat("Kettle_Window", new Color(0.22f, 0.28f, 0.33f), 0.9f);

        Transform k = Group(parent, "Kettle");
        k.localPosition = new Vector3(0.11f, 0.92f, 1.99f);    // standing on the counter
        k.localRotation = Quaternion.Euler(0f, 45f, 0f);       // its +Z (handle side) faces the room

        // Everything below is relative to the kettle's own centre on the counter.
        Cyl(k, "Kettle_Base",   0f, 0.01f,  0f,  0.17f, 0.02f, Black);
        Cyl(k, "Kettle_Body",   0f, 0.12f,  0f,  0.15f, 0.2f,  body, solid: true);
        Cyl(k, "Kettle_Top",    0f, 0.23f,  0f,  0.13f, 0.02f, body);
        Cyl(k, "Kettle_Lid",    0f, 0.245f, 0f,  0.1f,  0.012f, body);
        Box(k, "Kettle_LidKnob", 0f, 0.256f, 0.02f,  0.015f, 0.012f, 0.04f, Black, solid: false);
        // Handle: a bar standing off the side, joined at the top and bottom.
        Box(k, "Kettle_Handle",       0f, 0.135f, 0.105f,  0.03f, 0.17f, 0.025f, body, solid: false);
        Box(k, "Kettle_HandleTop",    0f, 0.21f,  0.085f,  0.03f, 0.025f, 0.04f, body, solid: false);
        Box(k, "Kettle_HandleBottom", 0f, 0.06f,  0.085f,  0.03f, 0.025f, 0.04f, body, solid: false);
        Box(k, "Kettle_Switch",       0f, 0.035f, 0.1f,    0.02f, 0.015f, 0.02f, Grey, solid: false);
        // Spout, tilted up, on the opposite side.
        GameObject spout = Box(k, "Kettle_Spout", 0f, 0.2f, -0.085f,  0.04f, 0.03f, 0.05f, body, solid: false);
        spout.transform.localRotation = Quaternion.Euler(25f, 0f, 0f);
        // Water-level window down the side.
        Box(k, "Kettle_Window", 0.074f, 0.12f, 0f,  0.006f, 0.13f, 0.025f, window, solid: false);
    }

    // ======================================================================
    // Bed + box: moves/resizes the pieces already in the open room to the numbers above
    // (a fresh Build Block-out uses the same numbers in BuildBed / BuildPhotoDetails / BuildEntry).
    // ======================================================================
    static void FitBedAndBox(Transform room)
    {
        float mid = BedStart + BedLength / 2f;
        float frameW = BedRight - BedLeft;
        bool wide = IsWidened(room);   // if so, the bed side sits ExtraWidth further over (BlockoutBuilder.Widen.cs)
        Move("BedBase",        new Vector3(BedCentre, 0.175f, mid),  new Vector3(frameW, 0.35f, BedLength));
        Move("DrawerGap",      new Vector3(BedLeft - 0.001f, 0.175f, mid), null);
        Move("DrawerHandle_1", new Vector3(BedLeft - 0.005f, 0.25f, BedStart + 0.55f), null);
        Move("DrawerHandle_2", new Vector3(BedLeft - 0.005f, 0.25f, BedStart + 1.5f), null);
        Move("Mattress",       new Vector3(BedCentre, 0.45f, mid),   new Vector3(MattressWidth, 0.2f, BedLength - 0.05f));
        Transform pillow = FindIn(room, "Pillow");
        if (pillow != null) Move("Pillow", new Vector3(BedCentre, pillow.localPosition.y, pillow.localPosition.z), null);
        Move("Headboard",      new Vector3(BedCentre, 0.65f,  BathLength + 0.015f), new Vector3(frameW, 0.6f, 0.03f));
        Move("Headboard_Edge", new Vector3(BedCentre, 0.955f, BathLength + 0.015f), new Vector3(frameW, 0.02f, 0.035f));
        // Things that were on the floor where the wider bed now is.
        Move("FlipFlop_L", new Vector3(1.3f,  0.01f, BedStart + 0.5f), null);
        Move("FlipFlop_R", new Vector3(1.41f, 0.01f, BedStart + 0.53f), null);

        // The chair (seat, back, 4 legs, blanket): slide it in under the desk, once.
        Transform chairBack = FindIn(room, "ChairBack");
        if (chairBack != null && chairBack.position.x > 1.0f - ChairPushIn / 2f)
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                if (t.name == "ChairSeat" || t.name == "ChairBack" || t.name == "ChairLeg" || t.name == "PinkBlanket")
                {
                    Undo.RecordObject(t, "Fit Bed And Box");
                    t.position += Vector3.left * ChairPushIn;
                }

        // The box: up on the wardrobe, no longer something to bump into.
        Transform box = FindIn(room, "CardboardBox");
        if (box != null)
        {
            Move("CardboardBox", CardboardBoxPos, CardboardBoxSize);
            Collider c = box.GetComponent<Collider>();
            if (c != null) Undo.DestroyObjectImmediate(c);
        }

        void Move(string name, Vector3 position, Vector3? size)
        {
            Transform t = FindIn(room, name);
            if (t == null) return;
            Undo.RecordObject(t, "Fit Bed And Box");
            if (position.x < SideSplit) position.z = KitchenZ(room, position.z);   // kitchen side: shorter room
            if (wide) position.x += MoveHalf.Contains(name) ? ExtraWidth / 2f : position.x >= SideSplit ? ExtraWidth : 0f;
            t.localPosition = position;
            if (size.HasValue) t.localScale = size.Value;
        }
    }

    // ======================================================================
    // Small helpers
    // ======================================================================

    // A cylinder running from a to b (for bent pipes like the tap). A little longer, so the joints overlap.
    static GameObject Pipe(Transform p, string name, Vector3 a, Vector3 b, float diameter, Material mat)
    {
        Vector3 mid = (a + b) / 2f;
        GameObject go = Cyl(p, name, mid.x, mid.y, mid.z, diameter, Vector3.Distance(a, b) + diameter * 0.5f, mat);
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
        return go;
    }

    // Brushed stainless steel for the sink: fine streaks, drawn in code.
    static Material BrushedSteel()
    {
        Material mat = Mat("Steel_Brushed", new Color(0.78f, 0.79f, 0.8f), 0.55f, 0.85f);
        Texture2D tex = MakeTexture("BrushedSteel", 256, 256, (x, y) =>
        {
            // Each row gets its own brightness (long streaks), plus a little speckle.
            float streak = Mathf.PerlinNoise(y * 0.9f, 3.7f) * 0.6f + Mathf.PerlinNoise(y * 0.15f, x * 0.004f) * 0.4f;
            float v = 0.68f + streak * 0.18f + (Hash(x, y) - 0.5f) * 0.04f;
            return new Color(v, v, v * 1.02f);
        });
        if (tex != null && mat.GetTexture("_BaseMap") != tex)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    // The dish mat: pale blue hexagons (~3 cm) with darker blue outlines, like the real one.
    static Texture2D HexMatTexture()
    {
        const int size = 512;
        const float a = size / 14f;                      // distance between hexagon centres (14 across the mat)
        float rowH = a * Mathf.Sqrt(3f) / 2f;
        Color cell = new Color(0.55f, 0.80f, 0.92f), line = new Color(0.20f, 0.45f, 0.65f);
        return MakeTexture("HexMat", size, size, (x, y) =>
        {
            // Find the nearest and second-nearest hexagon centres; near the middle of those two = on an outline.
            int row = Mathf.RoundToInt(y / rowH);
            float d1 = float.MaxValue, d2 = float.MaxValue;
            for (int j = row - 1; j <= row + 1; j++)
            {
                float offset = (j & 1) == 0 ? 0f : a / 2f;
                int col = Mathf.RoundToInt((x - offset) / a);
                for (int i = col - 1; i <= col + 1; i++)
                {
                    float dx = x - (i * a + offset), dy = y - j * rowH;
                    float d = dx * dx + dy * dy;
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
            }
            float edge = (d2 - d1) / (2f * a);           // pixels from the outline
            float t = Mathf.Clamp01((edge - 1.2f) / 1.2f);
            Color c = Color.Lerp(line, cell, t);
            float n = (Hash(x, y) - 0.5f) * 0.03f;       // a touch of fabric grain
            return new Color(c.r + n, c.g + n, c.b + n);
        });
    }

    // Draws a texture pixel by pixel and saves it as Assets/Textures/Room/<name>.png (only the first time).
    static Texture2D MakeTexture(string name, int width, int height, System.Func<int, int, Color> pixel)
    {
        string path = "Assets/Textures/Room/" + name + ".png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                tex.SetPixel(x, y, pixel(x, y));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        if (AssetImporter.GetAtPath(path) is TextureImporter importer)
        {
            importer.maxTextureSize = 512;               // small, for phones
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Repeatable pseudo-random number 0..1 for a pixel (so the textures come out the same every time).
    static float Hash(int x, int y)
    {
        uint h = (uint)(x * 374761393 + y * 668265263);
        h = (h ^ (h >> 13)) * 1274126177u;
        return (h ^ (h >> 16)) / (float)uint.MaxValue;
    }
}
