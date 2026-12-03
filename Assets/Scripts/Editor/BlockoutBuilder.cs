// BlockoutBuilder.cs
// Editor-only helper: adds the menu item  Bilbao > Build Block-out
// Builds the room from simple boxes and cylinders, based on CLAUDE.md + the reference photos.
//
// Units: 1 Unity unit = 1 metre.
// Origin (0,0,0) = entry corner on the kitchen side.
// X goes across the room (0 -> 2.7), Z goes toward the window (0 -> 5.5), Y is up.
// For every box: the three numbers after the name are its CENTRE, the next three its SIZE.
//
// Colours are saved as material files in Assets/Materials/Room. If a material already exists
// it is reused, NOT overwritten - so later you can put photo textures on those materials
// and rebuilding the room keeps them.
//
// This file lives in an "Editor" folder, so Unity leaves it out of game builds.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using Object = UnityEngine.Object;

public static partial class BlockoutBuilder   // "partial": more of it is in BlockoutBuilder.WallsAndProps.cs
{
    // ---------- Key layout numbers (change one, then rebuild) ----------
    // Bathroom length along Z, from the entry wall to the OUTSIDE of its back wall.
    // The bed's headboard (against the bathroom's back wall) lines up with where the kitchenette ends and
    // the wardrobe starts: Z 2.6 in the shortened room (BlockoutBuilder.Shorten.cs). The bed fills the rest
    // up to the snug suitcase gap at the window wall: 5.03 - 2.6 - 0.35 = 2.08 m.
    const float BathLength = 2.6f;
    const float BedLength  = RoomLength - SuitcaseGap - BathLength;
    const float BedStart   = BathLength;              // bed head Z
    const float BedEnd     = BathLength + BedLength;  // bed foot Z
    // Inside the bathroom, from the entry end: a short solid wall behind the toilet (pipes), then the
    // toilet beside the tiled pipe box, the wall sink + mirror hugging the pipe box's side, open floor,
    // and the square 1.0 x 1.0 shower in the far corner against the back wall (inside face BathLength - 0.1).
    const float BathInnerStart = 0.15f;               // depth of the solid wall behind the toilet
    // Bathroom door opening in the corridor-side wall: the wall from the entry corner ends at Z 0.575.
    const float BathDoorStart = 0.575f;               // Z where the opening starts
    const float BathDoorEnd   = 1.425f;               // 0.85 m wide
    const float BathDoorLeaf  = BathDoorEnd - BathDoorStart + 0.05f;   // 0.9 m: overlaps the opening 2.5 cm each side
    const float BathDoorParked = BathDoorEnd - 0.025f + BathDoorLeaf / 2f;   // door's middle Z when open
    // The shower: a square 1.0 x 1.0 with opening glass doors, in the far corner.
    const float ShowerFront = BathLength - 0.1f - 1.0f;   // 1.95
    // The wall sink (40 cm wide) and the 50 cm mirror above it, centred together, right beside the pipe box
    // (which ends at BathInnerStart + 0.65), so the mirror just clears it. The shower is in the far corner.
    const float BathSinkZ  = 1.05f;
    const float TowelHookZ = BathInnerStart + 0.665f;                 // on the pipe box's side, by the mirror
    const float BathMatZ   = (BathDoorStart + BathDoorEnd) / 2f;      // just inside the doorway
    const float BathLightZ = (BathInnerStart + BathLength - 0.1f) / 2f;

    [MenuItem("Bilbao/Build Block-out")]
    public static void Build()
    {
        // If a block-out already exists, ask before replacing it.
        GameObject existing = GameObject.Find("Room");
        if (existing != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Room already exists",
                "Delete the existing 'Room' object and build a fresh one?\n(The player and your materials are kept.)",
                "Replace", "Cancel");
            if (!replace) return;
            Undo.DestroyObjectImmediate(existing);
        }

        materialCache.Clear();

        // Empty parent that holds everything, with one sub-group per area.
        GameObject room = new GameObject("Room");
        Undo.RegisterCreatedObjectUndo(room, "Build Block-out"); // Ctrl+Z removes the whole room
        Transform r = room.transform;

        BuildStructure(Group(r, "Structure"));
        BuildEntry(Group(r, "Entry"));
        BuildBathroom(Group(r, "Bathroom"));
        BuildKitchen(Group(r, "Kitchen"));
        BuildWardrobe(Group(r, "Wardrobe"));
        BuildDesk(Group(r, "Desk"));
        BuildBed(Group(r, "Bed"));
        BuildWindow(Group(r, "Window"));
        BuildLights(Group(r, "Lights"));
        BuildPhotoDetails(r);
        BuildLaptop(r);
        BuildVlogDetails(r);
        BuildOpenables(r);
        BuildWallsAndProps(r);     // extra wall bits, sink, dish rack, kettle (BlockoutBuilder.WallsAndProps.cs)
        BuildMemoryCameras(r);
        WidenRoom(r);              // a bit wider than real life, for a comfier corridor (BlockoutBuilder.Widen.cs)
        ShortenRoom(r);            // shorter wall block by the kitchen + no gap at the desk end (BlockoutBuilder.Shorten.cs)
        FitBedWall(r);             // wall piece by the window, oak panel + shelf length, shower doors (BlockoutBuilder.BedWall.cs)
        AimSunThroughWindow();
        OutsideView.Build();       // the street, park and buildings outside the window (OutsideView.cs)

        Selection.activeGameObject = room;
        Debug.Log("Bilbao room built.");
    }

    // ======================================================================
    // Floor, walls, ceiling
    // ======================================================================
    static void BuildStructure(Transform p)
    {
        Box(p, "Floor",   1.35f, -0.05f, 2.75f,   2.7f, 0.1f, 5.5f,  FloorWood);
        Box(p, "Ceiling", 1.35f,  2.55f, 2.75f,   2.9f, 0.1f, 5.7f,  CeilingWhite);

        // Walls are 0.1 thick and sit just OUTSIDE the room, so the inside stays 2.7 x 5.5.
        // The door and window walls are made of several pieces, which leaves the openings.
        Box(p, "Wall_Kitchen",   -0.05f, 1.25f, 2.75f,   0.1f, 2.5f, 5.7f,  WallWhite);
        Box(p, "Wall_Bed",        2.75f, 1.25f, 2.75f,   0.1f, 2.5f, 5.7f,  WallWhite);

        // Entry wall (Z = 0): door opening X 0.6-1.5, 2.1 tall.
        Box(p, "Entry_Left",      0.3f,  1.25f, -0.05f,  0.6f, 2.5f, 0.1f,  WallWhite);
        Box(p, "Entry_Right",     2.1f,  1.25f, -0.05f,  1.2f, 2.5f, 0.1f,  WallWhite);
        Box(p, "Entry_AboveDoor", 1.05f, 2.3f,  -0.05f,  0.9f, 0.4f, 0.1f,  WallWhite);

        // Window wall (Z = 5.5): opening X 0.3-2.4, Y 0.9-2.2.
        Box(p, "Window_Below",    1.35f, 0.45f, 5.55f,   2.7f, 0.9f, 0.1f,  WallWhite);
        Box(p, "Window_Above",    1.35f, 2.35f, 5.55f,   2.7f, 0.3f, 0.1f,  WallWhite);
        Box(p, "Window_Left",     0.15f, 1.55f, 5.55f,   0.3f, 1.3f, 0.1f,  WallWhite);
        Box(p, "Window_Right",    2.55f, 1.55f, 5.55f,   0.3f, 1.3f, 0.1f,  WallWhite);

        // Lowered ceiling (bulkhead) over the entry, kitchen and bathroom - bottom at 2.25 m.
        // The upper cabinets and wardrobe run up to meet it.
        Box(p, "Bulkhead_Kitchen", 0.75f, 2.375f, 1.4f,  1.5f, 0.25f, 2.8f, CeilingWhite);
        Box(p, "Bulkhead_Bath",    2.1f,  2.375f, BathLength / 2f,  1.2f, 0.25f, BathLength, CeilingWhite);

        // AC grille on the bulkhead face (seen above the bed-head wall in photo 1).
        Box(p, "AC_Vent", 2.1f, 2.375f, BathLength + 0.006f,  0.6f, 0.12f, 0.012f, Grey, solid: false);

        // Two round downlights in the main room ceiling (photo 4).
        Cyl(p, "Downlight_1", 1.35f, 2.495f, 3.6f,  0.1f, 0.01f, WhiteGloss);
        Cyl(p, "Downlight_2", 1.35f, 2.495f, 4.6f,  0.1f, 0.01f, WhiteGloss);
    }

    // ======================================================================
    // Entry door, coat hook, thermostat
    // ======================================================================
    static void BuildEntry(Transform p)
    {
        Box(p, "EntryDoor",   1.05f, 1.05f, -0.05f,  0.9f, 2.1f, 0.045f, Oak);
        // (Door handle: see BuildPhotoDetails - it's on the bathroom side.)

        // Oak trim over the door. (Both sides meet walls: the bathroom on the right, the solid block
        // beside the kitchen on the left - see BuildExtraWalls, which also has the coat hook + jacket.)
        Box(p, "Trim_Top",    1.015f, 2.135f, 0.005f, 0.97f, 0.07f, 0.01f, Oak, solid: false);

        // Thermostat and socket on the bathroom's outer wall, facing the bed (photo 1).
        Box(p, "Thermostat",  1.62f, 1.5f, BathLength + 0.005f,  0.08f, 0.08f, 0.01f, WhiteGloss, solid: false);
        Box(p, "BedSocket",   2.45f, 1.07f, BathLength + 0.005f,  0.15f, 0.08f, 0.01f, WhiteGloss, solid: false);

        // Cardboard box on top of the wardrobe (top at 2.25, ceiling at 2.5, so it's 22 cm tall to fit).
        Box(p, "CardboardBox", CardboardBoxPos.x, CardboardBoxPos.y, CardboardBoxPos.z,
            CardboardBoxSize.x, CardboardBoxSize.y, CardboardBoxSize.z, Cardboard, solid: false);
    }

    // ======================================================================
    // Bathroom: hollow room X 1.5-2.7, Z 0-BathLength, with a door in its corridor-side wall.
    // Layout from photos 2+3: standing in the doorway, the sink + mirror are straight ahead
    // (the mirror reflects the door), the toilet is to the right against the entry wall,
    // and the shower is to the left, toward the bed end.
    // ======================================================================
    static void BuildBathroom(Transform p)
    {
        float backInner = BathLength - 0.1f;      // inside face of the back wall
        float frontBLen = BathLength - BathDoorEnd;

        // Corridor-side wall (X 1.5-1.6), with the door opening between BathDoorStart and BathDoorEnd.
        Box(p, "Wall_Front_A",   1.55f, 1.125f, BathDoorStart / 2f,               0.1f, 2.25f, BathDoorStart, WallWhite);
        Box(p, "Wall_Front_B",   1.55f, 1.125f, BathDoorEnd + frontBLen / 2f,     0.1f, 2.25f, frontBLen,     WallWhite);
        Box(p, "Wall_AboveDoor", 1.55f, 2.175f, (BathDoorStart + BathDoorEnd) / 2f, 0.1f, 0.15f, BathDoorEnd - BathDoorStart, WallWhite);
        // Back wall (the bed's head is against its outside).
        Box(p, "Wall_Back",      2.15f, 1.125f, BathLength - 0.05f,  1.1f, 2.25f, 0.1f, WallWhite);

        // Cream tiles on the inside faces (thin panels so the outside stays white).
        Box(p, "Tiles_Outer",   2.695f, 1.125f, backInner / 2f,     0.01f, 2.25f, backInner, Tile, solid: false);
        Box(p, "Tiles_Entry",   2.15f,  1.125f, BathInnerStart + 0.005f, 1.1f, 2.25f, 0.01f, Tile, solid: false);
        // The solid wall behind the toilet (pipes), from the entry wall to where the bathroom starts.
        Box(p, "Wall_BehindToilet", 2.15f, 1.125f, BathInnerStart / 2f,  1.1f, 2.25f, BathInnerStart, WallWhite);
        Box(p, "Tiles_Back",    2.15f,  1.125f, backInner - 0.005f, 1.1f,  2.25f, 0.01f,     Tile, solid: false);
        Box(p, "Tiles_Front_A", 1.605f, 1.125f, (BathInnerStart + BathDoorStart) / 2f, 0.01f, 2.25f, BathDoorStart - BathInnerStart, Tile, solid: false);
        Box(p, "Tiles_Front_B", 1.605f, 1.125f, (BathDoorEnd + backInner) / 2f, 0.01f, 2.25f, backInner - BathDoorEnd, Tile, solid: false);

        // Sliding oak door, parked open beside the opening, toward the bed (photo 5).
        Box(p, "SlidingDoor", 1.475f, 1.05f, BathDoorParked,  0.04f, 2.1f, BathDoorLeaf, Oak);
        // (The oak box rail the door slides on: see BuildPhotoDetails.)
        Cyl(p, "DoorPull",    1.452f, 1.0f,  BathDoorParked - BathDoorLeaf / 2f + 0.08f,  0.06f, 0.005f, Steel, axis: 'x');

        // Square shower (1.0 x 1.0) in the far corner against the back wall, glass on two sides (photo 2).
        float showerLen = backInner - ShowerFront;
        float showerZ = ShowerFront + showerLen / 2f; // centre of the tray
        Box(p, "ShowerTray",   2.2f,  0.04f, showerZ,  1.0f, 0.08f, showerLen, WhiteGloss);
        Glass(Box(p, "ShowerGlass_Side",  1.7f, 1.04f, showerZ,      0.01f, 1.9f, showerLen, GlassMat));
        Box(p, "ShowerFrame_Side",  1.7f, 1.99f, showerZ,      0.03f, 0.03f, showerLen, Steel, solid: false);
        Box(p, "ShowerFrame_Post",  1.7f, 1.04f, ShowerFront,  0.03f, 1.9f, 0.03f, Steel, solid: false);
        Box(p, "ShowerRail",   2.675f, 1.3f,  showerZ,  0.02f, 1.0f, 0.02f, Steel, solid: false);
        // (The sliding glass doors across the front: BuildShowerDoors, BlockoutBuilder.BedWall.cs.)
        Cyl(p, "ShowerHead",   2.62f,  1.85f, showerZ,  0.12f, 0.02f, Steel);

        // Wall-hung sink with mirror above, on the outer wall straight across from the door.
        Box(p, "Sink",         2.5f,  0.8f,  BathSinkZ,   0.4f,  0.15f, 0.4f,  WhiteGloss);
        Cyl(p, "SinkPipe",     2.62f, 0.55f, BathSinkZ,   0.05f, 0.35f, Steel);
        Box(p, "SinkTap",      2.66f, 0.92f, BathSinkZ,   0.06f, 0.08f, 0.03f, Steel, solid: false);
        Box(p, "Mirror",       2.688f, 1.45f, BathSinkZ,  0.01f, 0.65f, 0.5f,  MirrorMat, solid: false); // memory spot

        // (The toilet + its shelves, beside the tiled pipe box in the corner: BuildExtraWalls.)
    }

    // ======================================================================
    // Kitchen: X 0-0.6, Z 1.0-2.8. Sink at the entry end, hob under the hood.
    // ======================================================================
    static void BuildKitchen(Transform p)
    {
        // Base cabinets. (The black granite top, with the sink cut into it: BuildKitchenSink.)
        Box(p, "BaseCabinets", 0.3f,  0.44f, 1.9f,   0.6f,  0.88f, 1.8f, Oak);
        for (int i = 0; i < 3; i++) // drawer handles
            Box(p, "BaseHandle_" + (i + 1), 0.605f, 0.8f, 1.3f + i * 0.6f, 0.01f, 0.015f, 0.15f, Black, solid: false);

        // Oak backsplash between counter and upper cabinets.
        Box(p, "Backsplash",   0.01f, 1.21f, 1.9f,   0.02f, 0.58f, 1.8f, Oak, solid: false);

        // Induction hob (wardrobe end). (The sink + tap at the entry end: BuildKitchenSink.)
        Box(p, "Hob",          0.3f,  0.922f, HobCentre, 0.5f,  0.005f, 0.5f,  Black, solid: false);

        // Upper cabinets (Y 1.5-2.25): cabinet | Svan microwave with cabinet above | cabinet with Beko hood.
        Box(p, "Upper_Left",       0.175f, 1.875f, 1.3f,  0.35f, 0.75f, 0.6f, Oak);
        Box(p, "Microwave",        0.175f, 1.7f,   1.9f,  0.35f, 0.4f,  0.6f, Steel);
        Box(p, "MicrowaveWindow",  0.352f, 1.71f,  1.85f, 0.005f, 0.26f, 0.4f, Black, solid: false);
        Box(p, "Upper_AboveMicro", 0.175f, 2.075f, 1.9f,  0.35f, 0.35f, 0.6f, Oak);
        Box(p, "Upper_Right",      0.175f, 1.905f, 2.5f,  0.35f, 0.69f, 0.6f, Oak);
        Box(p, "Hood",             0.2f,   1.53f,  2.5f,  0.4f,  0.06f, 0.58f, Steel);
        Box(p, "UpperHandle_L",    0.355f, 1.58f,  1.45f, 0.01f, 0.015f, 0.12f, Black, solid: false);
        Box(p, "UpperHandle_R",    0.355f, 1.65f,  2.35f, 0.01f, 0.015f, 0.12f, Black, solid: false);

        // Warm LED strip under the cabinets (the real lights are added in BuildLights).
        Box(p, "UnderCabinetStrip", 0.28f, 1.495f, 1.9f, 0.03f, 0.005f, 1.7f, WarmGlow, solid: false);

        // Things on the counter (photo 6). The red pot is a planned memory object.
        // (The dish rack on its blue mat and the kettle: BuildDishRack / BuildKettle.)
        Cyl(p, "PaperTowel",   0.1f,  1.045f, 2.13f, 0.12f, 0.25f, WhiteGloss);
        Cyl(p, "SteelPot",     0.3f,  0.98f,  HobCentre - 0.12f, 0.18f, 0.12f, Steel);
        Cyl(p, "RedPot",       0.3f,  0.99f,  HobCentre + 0.13f, 0.2f,  0.13f, RedPaint, solid: true); // memory object
        Cyl(p, "RedPotLid",    0.3f,  1.06f,  HobCentre + 0.13f, 0.2f,  0.01f, Black);
    }

    // ======================================================================
    // Wardrobe: X 0-0.6, Z 2.8-3.8, two doors, black bar handles
    // ======================================================================
    static void BuildWardrobe(Transform p)
    {
        Box(p, "Wardrobe",     0.3f,   1.125f, 3.3f,   0.6f,  2.25f, 1.0f,  Oak);
        Box(p, "DoorGap",      0.601f, 1.125f, 3.3f,   0.002f, 2.2f, 0.006f, Black, solid: false);
        Box(p, "Handle_Left",  0.61f,  1.15f,  3.26f,  0.015f, 0.3f, 0.015f, Black, solid: false);
        Box(p, "Handle_Right", 0.61f,  1.15f,  3.34f,  0.015f, 0.3f, 0.015f, Black, solid: false);
    }

    // ======================================================================
    // Desk area: X 0-0.5, Z 3.8-5.2. Socket strip, cork board, shelf box above.
    // ======================================================================
    static void BuildDesk(Transform p)
    {
        // Desk: top, side panel at the wardrobe end, drawer + end panel at the window end.
        Box(p, "DeskTop",      0.25f,  0.735f, 4.5f,   0.5f, 0.03f, 1.4f,  Oak);
        Box(p, "SidePanel",    0.25f,  0.36f,  3.82f,  0.5f, 0.72f, 0.04f, Oak);
        Box(p, "EndPanel",     0.25f,  0.36f,  5.18f,  0.5f, 0.72f, 0.04f, Oak);
        Box(p, "Drawer",       0.25f,  0.635f, 4.95f,  0.5f, 0.17f, 0.42f, Oak);
        Box(p, "DrawerHandle", 0.505f, 0.635f, 4.95f,  0.01f, 0.015f, 0.15f, Black, solid: false);

        // On the wall: white socket strip, then cork board (a memory spot), then the shelf box.
        Box(p, "SocketStrip",  0.01f, 0.85f, 4.5f,   0.02f, 0.2f, 1.4f, WhiteGloss, solid: false);
        for (int i = 0; i < 3; i++)
            Box(p, "Socket_" + (i + 1), 0.025f, 0.85f, 4.7f + i * 0.13f, 0.01f, 0.08f, 0.08f, WhiteGloss, solid: false);
        Box(p, "CorkBoard",    0.01f, 1.25f, 4.5f,   0.02f, 0.6f, 1.4f, Cork); // memory object

        Box(p, "ShelfSide_L",  0.15f, 1.9f,   3.81f, 0.3f,  0.7f,  0.02f, Oak);
        Box(p, "ShelfSide_R",  0.15f, 1.9f,   5.19f, 0.3f,  0.7f,  0.02f, Oak);
        Box(p, "Shelf1",       0.15f, 1.565f, 4.5f,  0.3f,  0.03f, 1.36f, Oak);
        Box(p, "Shelf2",       0.15f, 1.9f,   4.5f,  0.3f,  0.03f, 1.36f, Oak);
        Box(p, "ShelfTop",     0.15f, 2.235f, 4.5f,  0.3f,  0.03f, 1.4f,  Oak);
        Box(p, "ShelfBack",    0.01f, 1.9f,   4.5f,  0.02f, 0.67f, 1.36f, Oak, solid: false);

        // On the desk: lamp, red water bottle. (The laptop: see BuildLaptop.)
        Cyl(p, "LampBase",     0.12f,  0.76f,  5.05f, 0.12f, 0.02f, Black);
        Cyl(p, "LampArm",      0.12f,  0.95f,  5.05f, 0.015f, 0.38f, Black);
        Cyl(p, "LampShade",    0.2f,   1.12f,  5.05f, 0.12f, 0.08f, Black);
        Cyl(p, "WaterBottle",  0.1f,   0.86f,  4.15f, 0.08f, 0.22f, RedPaint);

        // Bin in the gap between desk and window.
        Cyl(p, "Bin",          0.25f, 0.175f, BinUnderDeskZ, 0.25f, 0.35f, Grey, solid: true);   // under the desk, wardrobe end

        // Chair facing the desk, pushed in (seat under the desktop, back just clear of its edge),
        // pink blanket over the back (photo 4). ChairPushIn = how far it moved in from where it used to stand.
        float cx = -ChairPushIn;
        Box(p, "ChairSeat",    0.8f + cx, 0.45f, 4.5f,  0.42f, 0.03f, 0.42f, Oak);
        Box(p, "ChairBack",    1.0f + cx, 0.72f, 4.5f,  0.03f, 0.3f,  0.4f,  Oak);
        float[] legX = { 0.61f + cx, 0.99f + cx }, legZ = { 4.31f, 4.69f };
        foreach (float lx in legX)
            foreach (float lz in legZ)
                Box(p, "ChairLeg", lx, 0.22f, lz, 0.02f, 0.44f, 0.02f, Black, solid: false);
        Box(p, "PinkBlanket",  1.02f + cx, 0.68f, 4.5f,  0.07f, 0.5f, 0.46f, Pink, solid: false);
    }

    // ======================================================================
    // Bed: X BedLeft-BedRight (1.5-2.68: flush with the bathroom wall's corner, up to the wall panel),
    // head against the bathroom wall (Z = BedStart), foot near the window
    // ======================================================================
    static void BuildBed(Transform p)
    {
        float mid = BedStart + BedLength / 2f;
        Box(p, "BedBase",      BedCentre, 0.175f, mid,  BedRight - BedLeft, 0.35f, BedLength, Oak);   // with drawers
        Box(p, "DrawerGap",    BedLeft - 0.001f, 0.175f, mid, 0.002f, 0.3f, 0.006f, Black, solid: false);
        Box(p, "DrawerHandle_1", BedLeft - 0.005f, 0.25f, BedStart + 0.55f, 0.015f, 0.015f, 0.15f, Black, solid: false);
        Box(p, "DrawerHandle_2", BedLeft - 0.005f, 0.25f, BedStart + 1.5f,  0.015f, 0.015f, 0.15f, Black, solid: false);
        Box(p, "Mattress",     BedCentre, 0.45f, mid,               MattressWidth, 0.2f, BedLength - 0.05f,  Bedding); // memory object
        Box(p, "Pillow",       BedCentre, 0.6f,  BedStart + 0.25f,  0.6f, 0.1f, 0.35f, Bedding, solid: false);

        // Oak panel on the wall along the bed, up to the window wall (photo 1).
        float panelLen = BedPanelLength;   // from the bed head, not the whole bed (photo)
        Box(p, "WallPanel",    2.69f, 0.5f, BedStart + panelLen / 2f,  0.02f, 1.0f, panelLen, Oak, solid: false);

        // Small open oak cubby on the wall above the bed head (photo 5).
        float cz = BedStart + 0.2f;
        Box(p, "Cubby_Back",   2.69f, 1.75f, cz,          0.02f, 0.3f,  0.3f,  Oak, solid: false);
        Box(p, "Cubby_Top",    2.55f, 1.89f, cz,          0.3f,  0.02f, 0.3f,  Oak, solid: false);
        Box(p, "Cubby_Bottom", 2.55f, 1.61f, cz,          0.3f,  0.02f, 0.3f,  Oak, solid: false);
        Box(p, "Cubby_Side1",  2.55f, 1.75f, cz - 0.14f,  0.3f,  0.3f,  0.02f, Oak, solid: false);
        Box(p, "Cubby_Side2",  2.55f, 1.75f, cz + 0.14f,  0.3f,  0.3f,  0.02f, Oak, solid: false);

        // Both suitcases squeezed into the snug gap between the bed foot and the window wall, side by side,
        // so the walkway stays clear (shaped + textured by Detail Props: BlockoutBuilder.Props.cs).
        Box(p, "Suitcase",      BedRight - 0.24f, 0.325f, 5.5f - 0.137f,  0.42f, 0.65f, 0.25f, Black); // memory object
        Box(p, "CabinSuitcase", BedRight - 0.67f, 0.275f, 5.5f - 0.122f,  0.36f, 0.55f, 0.22f, Black);
        // Flip-flops by the bed.
        Box(p, "FlipFlop_L",   1.3f,  0.01f,  BedStart + 0.5f,   0.1f, 0.02f, 0.26f, Brown, solid: false);
        Box(p, "FlipFlop_R",   1.41f, 0.01f,  BedStart + 0.53f,  0.1f, 0.02f, 0.26f, Brown, solid: false);
    }

    // ======================================================================
    // Window: two panes in a white frame, sill, roller blind box, view outside
    // ======================================================================
    static void BuildWindow(Transform p)
    {
        Box(p, "Frame_Bottom", 1.35f, 0.94f, 5.53f,  2.1f,  0.08f, 0.06f, WhiteGloss);
        Box(p, "Frame_Top",    1.35f, 2.16f, 5.53f,  2.1f,  0.08f, 0.06f, WhiteGloss);
        Box(p, "Frame_Left",   0.34f, 1.55f, 5.53f,  0.08f, 1.3f,  0.06f, WhiteGloss);
        Box(p, "Frame_Right",  2.36f, 1.55f, 5.53f,  0.08f, 1.3f,  0.06f, WhiteGloss);
        Box(p, "Frame_Middle", 1.35f, 1.55f, 5.53f,  0.08f, 1.3f,  0.06f, WhiteGloss);
        Glass(Box(p, "Glass",  1.35f, 1.55f, 5.55f,  2.1f,  1.3f,  0.01f, GlassMat)); // memory spot
        Box(p, "Handle_1",     1.28f, 1.55f, 5.495f, 0.02f, 0.12f, 0.02f, WhiteGloss, solid: false);
        Box(p, "Handle_2",     1.42f, 1.55f, 5.495f, 0.02f, 0.12f, 0.02f, WhiteGloss, solid: false);
        Box(p, "BlindBox",     1.35f, 2.3f,  5.45f,  2.2f,  0.1f,  0.1f,  Grey);

        // Placeholder for the view: a bright sky-coloured wall outside.
        // Later: replace its material with your photo of the trees + orange tower.
        GameObject view = Box(p, "View_Placeholder", 1.35f, 2.0f, 9.0f, 16f, 10f, 0.01f, SkyView, solid: false);
        view.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ======================================================================
    // Lights: ceiling lights, bathroom, corridor, warm under-cabinet lights
    // (Real-time for now; we'll bake lighting later.)
    // ======================================================================
    static void BuildLights(Transform p)
    {
        Color warmWhite = new Color(1f, 0.93f, 0.85f);
        Color warm      = new Color(1f, 0.72f, 0.4f);

        AddLight(p, "Ceiling_Light_1", LightType.Point, 1.35f, 2.3f, 3.6f, warmWhite, 1.2f, 4f);
        AddLight(p, "Ceiling_Light_2", LightType.Point, 1.35f, 2.3f, 4.6f, warmWhite, 1.2f, 4f);
        AddLight(p, "Corridor_Light",  LightType.Point, 1.05f, 2.1f, 0.8f, warmWhite, 0.8f, 3f);
        AddLight(p, "Bathroom_Light",  LightType.Point, 2.15f, 2.1f, BathLightZ, warmWhite, 0.9f, 3f);

        for (int i = 0; i < 3; i++) // shine down onto the counter
            AddLight(p, "UnderCabinet_" + (i + 1), LightType.Spot, 0.28f, 1.47f, 1.35f + i * 0.55f, warm, 2f, 1.3f);
    }

    // Points the scene's sun so daylight comes in through the window.
    static void AimSunThroughWindow()
    {
        foreach (Light light in Object.FindObjectsOfType<Light>())
        {
            if (light.type != LightType.Directional) continue;
            Undo.RecordObject(light.transform, "Aim sun");
            light.transform.rotation = Quaternion.Euler(35f, 200f, 0f); // tilted down, coming from outside the window
        }
    }

    // ======================================================================
    // Materials (colours). Saved in Assets/Materials/Room so you can edit them later.
    // ======================================================================
    // ======================================================================
    // Details from the photo looking from the bed back toward the entry (photo 7):
    // the oak box rail the bathroom door slides on, my clothes hanging off it on chained hangers,
    // the headboard, the corridor ceiling (vent grille, downlight, smoke detector),
    // the key-card holder by the front door, and the door's lever handle on the bathroom side.
    //
    // Bilbao > Add Details From Photo 7  adds these to the room that's open now, WITHOUT rebuilding it,
    // so anything added by hand in the scene is kept. Running it again replaces them (no duplicates).
    // ======================================================================
    [MenuItem("Bilbao/Add Details From Photo 7")]
    public static void AddPhotoDetailsToOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        materialCache.Clear();
        Undo.SetCurrentGroupName("Add Details From Photo 7");
        BuildPhotoDetails(room.transform);
        KeepWide(room.transform, "PhotoDetails");
        // Give the new oak pieces real-size wood grain like the rest of the room (also saves the scene).
        PhotoTextures.Apply();
        Debug.Log("Added the details from photo 7.");
    }

    static void BuildPhotoDetails(Transform room)
    {
        // Replace anything an earlier run (or the old block-out) made, so nothing is doubled up.
        foreach (string old in new[] { "PhotoDetails", "DoorRail", "DoorHandle" })
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == old) { Undo.DestroyObjectImmediate(t.gameObject); break; }

        Transform p = Group(room, "PhotoDetails");
        Undo.RegisterCreatedObjectUndo(p.gameObject, "Add Details From Photo 7");

        // ---- Sliding-door rail: a chunky oak box along the whole corridor side of the bathroom,
        //      from the entry wall to the corner by the bed, just under the lowered ceiling. ----
        Box(p, "DoorRail_Oak", 1.44f, 2.175f, BathLength / 2f,  0.12f, 0.15f, BathLength, Oak, solid: false);

        // ---- Front door: lever handle on the bathroom side, pointing toward the hinges. ----
        Box(p, "DoorHandle_Rose",  1.38f, 1.0f, -0.02f,  0.05f, 0.05f, 0.01f, Steel, solid: false);
        Box(p, "DoorHandle_Lever", 1.32f, 1.0f,  0.0f,   0.13f, 0.02f, 0.025f, Steel, solid: false);
        Box(p, "DoorLock",         1.38f, 0.9f, -0.02f,  0.03f, 0.03f, 0.01f, Steel, solid: false);

        // ---- Key-card holder and light switch on the corridor wall, just inside the front door. ----
        Box(p, "KeyCardHolder", 1.495f, 1.3f,  0.25f,  0.012f, 0.12f, 0.08f, WhiteGloss, solid: false);
        Box(p, "LightSwitch",   1.495f, 1.05f, 0.25f,  0.012f, 0.08f, 0.08f, WhiteGloss, solid: false);

        // ---- Corridor ceiling (the lowered ceiling, underside at 2.25 m). ----
        Box(p, "CeilingVent",    0.8f,  2.245f, 1.7f,  0.55f, 0.01f, 0.55f, Grey, solid: false);
        Cyl(p, "Downlight_Hall", 1.05f, 2.245f, 0.9f,  0.09f, 0.01f, WhiteGloss);
        Cyl(p, "SmokeDetector",  1.05f, 2.23f,  0.55f, 0.1f,  0.04f, WhiteGloss);

        // ---- Headboard: oak panel with a grey top edge, against the bathroom wall behind the pillow. ----
        Box(p, "Headboard",      BedCentre, 0.65f,  BathLength + 0.015f,  BedRight - BedLeft, 0.6f,  0.03f, Oak, solid: false);
        Box(p, "Headboard_Edge", BedCentre, 0.955f, BathLength + 0.015f,  BedRight - BedLeft, 0.02f, 0.035f, Grey, solid: false);
        // The socket sits just above the headboard, not behind it.
        Transform socket = FindIn(room, "BedSocket");
        if (socket != null)
        {
            Undo.RecordObject(socket, "Add Details From Photo 7");
            Vector3 s = socket.localPosition; s.y = 1.07f; socket.localPosition = s;
        }

        // ---- My clothes, hanging off the rail near the corner by the bed.
        //      Each hanger hooks onto the one above it, so they cascade down the wall. ----
        Material blackTee = Mat("Clothes_Black", new Color(0.08f, 0.08f, 0.085f), 0.05f);
        Material gingham  = Fabric("Clothes_Gingham", "Gingham");
        Material brownTee = Mat("Clothes_Brown",  new Color(0.40f, 0.31f, 0.24f), 0.05f);
        Material floral   = Fabric("Clothes_Floral",  "Floral");

        float wall = 1.5f; // corridor-side face of the bathroom wall
        //       name            z      top    length width  layer  material
        Garment(p, "Tee_Black",    BathLength - 0.25f, 2.08f, 0.50f, 0.50f, 0.03f, blackTee);
        Garment(p, "Top_Gingham",  BathLength - 0.32f, 1.92f, 0.72f, 0.60f, 0.05f, gingham);
        Garment(p, "Tee_Brown",    BathLength - 0.38f, 1.76f, 0.52f, 0.62f, 0.07f, brownTee);
        Garment(p, "Dress_Floral", BathLength - 0.42f, 1.56f, 0.95f, 0.38f, 0.09f, floral);

        void Garment(Transform parent, string name, float z, float top, float length, float width,
                     float layer, Material mat)
        {
            float x = wall - layer;
            Box(parent, name, x, top - length / 2f, z,  0.015f, length, width, mat, solid: false);
            // Wire hanger: shoulder bar, plus a hook up to the rail or the hanger above.
            Box(parent, name + "_Hanger", x, top + 0.01f, z,  0.006f, 0.006f, width * 0.8f, Steel, solid: false);
            Box(parent, name + "_Hook",   x, top + 0.07f, z,  0.006f, 0.12f,  0.006f,        Steel, solid: false);
        }
    }

    // A fabric material using one of the textures cropped from photo 7 (one copy of the print per garment).
    static Material Fabric(string name, string texture)
    {
        Material mat = Mat(name, Color.white, 0.05f);
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Room/" + texture + ".jpg");
        if (tex != null && mat.GetTexture("_BaseMap") != tex)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    static Transform FindIn(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    // ======================================================================
    // My laptop (ASUS TUF Gaming A14) on the desk, from photo 8: black, 311 x 227 mm,
    // backlit keyboard and my stickers (straightened out of the photo onto the deck),
    // the screen showing my Spotify screenshot, the lid tilted back ~110 degrees.
    // It plays "Cheer Me On" with music notes floating out while it plays (LaptopMusic.cs).
    //
    // Bilbao > Add Laptop From Photo  swaps it into the room that's open now, WITHOUT rebuilding,
    // so anything added by hand is kept. Running it again replaces it (no duplicates).
    // ======================================================================
    [MenuItem("Bilbao/Add Laptop From Photo")]
    public static void AddLaptopToOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        materialCache.Clear();
        Undo.SetCurrentGroupName("Add Laptop From Photo");
        BuildLaptop(room.transform);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(room.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(room.scene);

        bool hasSong = FindSong() != null;
        EditorUtility.DisplayDialog("Laptop added", hasSong
            ? "The laptop is on the desk and plays " + FindSong().name + ". Press Play and walk over to it."
            : "The laptop is on the desk.\n\nTo make it play music, put the song in Assets/Audio with \"cheer\" in " +
              "its file name (e.g. CheerMeOn.mp3), then run Bilbao > Add Laptop From Photo again.", "OK");
    }

    static void BuildLaptop(Transform room)
    {
        // Replace the old block-out laptop, and anything an earlier run made.
        foreach (string old in new[] { "Laptop", "LaptopScreen", "Laptop_ASUS" })
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == old) { Undo.DestroyObjectImmediate(t.gameObject); break; }

        Transform p = Group(room, "Laptop_ASUS");
        Undo.RegisterCreatedObjectUndo(p.gameObject, "Add Laptop From Photo");

        // Base: 311 mm wide (along the desk, Z) x 227 mm deep (X) x 17 mm thick, hinge toward the wall.
        const float deskTop = 0.75f, hingeX = 0.17f, depth = 0.227f, width = 0.311f, thick = 0.017f, z = 4.6f;
        float baseX = hingeX + depth / 2f;
        Box(p, "Laptop_Base", baseX, deskTop + thick / 2f, z,  depth, thick, width, Black, solid: false);

        // Keyboard deck: the photo of my keyboard + stickers, lying on top. Texture "up" points to the hinge.
        Picture(p, "Laptop_Deck", new Vector3(baseX, deskTop + thick + 0.0005f, z),
                Quaternion.Euler(90f, -90f, 0f), new Vector2(width, depth),
                Photo("Laptop_Deck", "LaptopDeck", 0.35f, glow: 0f));

        // Lid, tilted back 20 degrees past upright (a ~110 degree opening).
        const float tilt = 20f, lidHeight = 0.215f, lidThick = 0.006f;
        Quaternion lean = Quaternion.AngleAxis(tilt, Vector3.forward);
        Vector3 lidUp = lean * Vector3.up, lidFront = lean * Vector3.right; // front faces me, at the chair
        Vector3 hinge = new Vector3(hingeX, deskTop + thick, z);
        Vector3 lidCentre = hinge + lidUp * (lidHeight / 2f);
        GameObject lid = Box(p, "Laptop_Lid", lidCentre.x, lidCentre.y, lidCentre.z, lidThick, lidHeight, width, Black, solid: false);
        lid.transform.localRotation = lean;

        // Screen: my Spotify screenshot (16:10, like the real 2.5K screen), glowing softly.
        Picture(p, "Laptop_Screen", lidCentre + lidFront * (lidThick / 2f + 0.0005f) + lidUp * 0.004f,
                lean * Quaternion.Euler(0f, -90f, 0f), new Vector2(0.29f, 0.29f / 1.6f),
                Photo("Laptop_Screen", "LaptopScreen", 0.6f, glow: 1.0f));

        // ---- Music: the song plays from the laptop, notes float up out of it while it plays ----
        GameObject music = new GameObject("Laptop_Music");
        music.transform.SetParent(p, false);
        music.transform.localPosition = new Vector3(hingeX + 0.05f, deskTop + thick + 0.03f, z);

        AudioSource audio = music.AddComponent<AudioSource>();
        audio.clip = FindSong();
        audio.loop = true;
        audio.playOnAwake = false;          // LaptopMusic starts it
        audio.volume = 0.7f;
        audio.spatialBlend = 1f;            // 3D: louder as you walk up to the desk
        audio.rolloffMode = AudioRolloffMode.Logarithmic;
        audio.minDistance = 0.8f;
        audio.maxDistance = 8f;

        ParticleSystem notes = MusicNotes(music);
        LaptopMusic player = music.AddComponent<LaptopMusic>();
        player.source = audio;
        player.notes = notes;
    }

    // The first audio file in Assets/Audio with "cheer" in its name (e.g. CheerMeOn.mp3), or null.
    static AudioClip FindSong()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileName(path).ToLowerInvariant().Contains("cheer"))
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }

    // A flat picture (Unity's Quad) with no collider.
    static GameObject Picture(Transform parent, string name, Vector3 centre, Quaternion rotation, Vector2 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Place(go, parent, name, centre, new Vector3(size.x, size.y, 1f), mat, solid: false);
        go.transform.localRotation = rotation;
        return go;
    }

    // A material showing one of the photos in Assets/Textures/Room. glow > 0 makes it light up (a screen).
    static Material Photo(string name, string texture, float smoothness, float glow)
    {
        Material mat = Mat(name, Color.white, smoothness);
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Room/" + texture + ".jpg");
        if (tex != null)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            if (glow > 0f)
            {
                mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", Color.white * glow);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    // Soft white music notes (two shapes, picked at random) drifting up and toward the chair, swaying a little.
    static ParticleSystem MusicNotes(GameObject host)
    {
        const string texPath = "Assets/Textures/Room/MusicNotes.png";
        if (AssetImporter.GetAtPath(texPath) is TextureImporter importer && !importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        string matPath = MaterialFolder + "/MusicNotes.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            // See-through (alpha blended), like any soft particle.
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(mat, matPath);
        }

        ParticleSystem ps = host.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.97f, 0.9f), new Color(1f, 0.85f, 0.6f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 24;

        var emission = ps.emission;
        emission.rateOverTime = 2f;                         // about two notes a second

        var shape = ps.shape;                               // they come from across the keyboard, by the screen
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.06f, 0.01f, 0.26f);

        var velocity = ps.velocityOverLifetime;             // up, and drifting toward the chair
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.10f, 0.16f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

        var noise = ps.noise;                               // a gentle sway
        noise.enabled = true;
        noise.strength = 0.05f;
        noise.frequency = 0.8f;

        var rotation = ps.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

        var fade = ps.colorOverLifetime;                    // fade in, float, fade out
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        var sheet = ps.textureSheetAnimation;               // ♪ or ♫, picked at random
        sheet.enabled = true;
        sheet.numTilesX = 2;
        sheet.numTilesY = 1;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1.99f);

        var renderer = host.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        ps.Play();
        return ps;
    }

    // ======================================================================
    // Openable doors (vlog photos 5, 6, 12, 17-20). The wardrobe, the under-counter fridge, the two
    // cupboards under the counter and the two wall cupboards become hollow, with hinged doors that
    // swing open with E (OpenableDoor.cs + the E prompts), and the things I keep inside them.
    // The bathroom's sliding door also slides shut / open with E.
    //
    // Bilbao > Make Doors Openable  swaps the solid blocks in the open room for these WITHOUT
    // rebuilding, so hand edits are kept. Running it again replaces them (no duplicates).
    // ======================================================================
    [MenuItem("Bilbao/Make Doors Openable")]
    public static void MakeDoorsOpenableInOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        materialCache.Clear();
        Undo.SetCurrentGroupName("Make Doors Openable");
        BuildOpenables(room.transform);
        KeepWide(room.transform, "Openables");   // built at the sketch numbers: fit them to the shortened room
        PhotoTextures.Apply();   // real-size wood grain on the new panels (also saves the scene)
        Debug.Log("Wardrobe, fridge and cupboard doors now open with E.");
    }

    static void RemoveByName(Transform room, string name, bool meshOnly = false)
    {
        foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == name && (!meshOnly || t.GetComponent<MeshFilter>() != null))
                Undo.DestroyObjectImmediate(t.gameObject);
    }

    static void BuildOpenables(Transform room)
    {
        // The solid blocks and loose handles these replace, plus an earlier run.
        RemoveByName(room, "Openables");
        RemoveByName(room, "Wardrobe", meshOnly: true);   // the block, not the Wardrobe group
        foreach (string name in new[] { "BaseCabinets", "Upper_Left", "Upper_Right", "DoorGap",
                                        "Handle_Left", "Handle_Right", "BaseHandle_1", "BaseHandle_2", "BaseHandle_3",
                                        "UpperHandle_L", "UpperHandle_R", "TeaTowel", "GreenCloth" })
            RemoveByName(room, name);

        Transform o = Group(room, "Openables");
        Undo.RegisterCreatedObjectUndo(o.gameObject, "Make Doors Openable");

        Material white   = Mat("CarcassWhite",  new Color(0.93f, 0.93f, 0.91f), 0.3f);
        Material clear   = Mat("Plastic_Clear", new Color(0.65f, 0.82f, 0.95f, 0.4f), 0.85f, 0f, MakeTransparent);
        Material veg     = Mat("Veg_Green",     new Color(0.25f, 0.55f, 0.2f), 0.3f);
        Material green   = Mat("Cloth_Green",   new Color(0.42f, 0.74f, 0.33f), 0.05f);
        Material olive   = Mat("Bag_Olive",     new Color(0.44f, 0.48f, 0.29f), 0.1f);
        Material orange  = Mat("Mat_Orange",    new Color(0.95f, 0.55f, 0.2f), 0.1f);
        Material yellow  = Mat("Sponge_Yellow", new Color(0.95f, 0.85f, 0.2f), 0.1f);
        Material bread   = Mat("Bread",         new Color(0.82f, 0.6f, 0.33f), 0.15f);
        Material choc    = Mat("Jar_Choc",      new Color(0.3f, 0.17f, 0.1f), 0.5f);
        Material cereal  = Mat("Box_Cereal",    new Color(0.75f, 0.25f, 0.2f), 0.2f);
        Material blue    = Mat("Plastic_Blue",  new Color(0.22f, 0.33f, 0.82f), 0.5f);
        Material milk    = Mat("Carton_Milk",   new Color(0.3f, 0.55f, 0.85f), 0.2f);

        // ---------------- Under the counter: plinth, then three 60 cm units ----------------
        // Sink cupboard (Z 1.0-1.6) | fridge (1.6-2.2) | pot cupboard (2.2-2.8). Doors Y 0.1-0.875.
        Box(o, "Base_Plinth", 0.28f, 0.05f, 1.9f, 0.56f, 0.1f, 1.8f, Black, solid: false);
        const float bY0 = 0.1f, bY1 = 0.875f, bMid = (bY0 + bY1) / 2f;

        Carcass(o, "SinkUnit", 0.6f, bY0, 0.88f, 1.0f, 1.6f, white, Oak);
        Door(o, "SinkCupboardDoor", 0.6f, bY0, bY1, 1.0f, 1.6f, 0.8f, 0.15f, false, "cupboard");
        Cyl(o, "Bin",         0.32f, 0.28f, 1.42f, 0.25f, 0.32f, Grey);
        Cyl(o, "BinLid",      0.32f, 0.445f,1.42f, 0.26f, 0.015f, Black);
        Cyl(o, "Cleaner_1",   0.18f, 0.22f, 1.1f,  0.07f, 0.2f, blue);
        Cyl(o, "Cleaner_2",   0.3f,  0.21f, 1.1f,  0.06f, 0.18f, green);
        Box(o, "Sponges",     0.45f, 0.135f,1.15f, 0.07f, 0.03f, 0.1f, yellow, solid: false);

        Carcass(o, "FridgeUnit", 0.6f, bY0, 0.88f, 1.6f, 2.2f, white, white);
        OpenableDoor fridge = Door(o, "FridgeDoor", 0.6f, bY0, bY1, 2.2f, 1.6f, 0.8f, 0.15f, false, "fridge");
        // inside: freezer box at the top, glass shelf, salad drawer, tubs of greens (photos 19, 20)
        Box(o, "Fridge_Freezer",     0.265f, 0.78f,  1.9f, 0.47f, 0.13f,  0.54f, WhiteGloss, solid: false);
        Box(o, "Fridge_FreezerFlap", 0.5f,   0.78f,  1.9f, 0.005f, 0.12f, 0.5f,  Grey, solid: false);
        Glass(Box(o, "Fridge_Shelf", 0.265f, 0.45f,  1.9f, 0.47f, 0.006f, 0.54f, GlassMat, solid: false));
        Box(o, "Fridge_SaladDrawer", 0.265f, 0.2f,   1.9f, 0.47f, 0.15f,  0.52f, clear, solid: false);
        Box(o, "Fridge_SaladGreens", 0.265f, 0.18f,  1.9f, 0.4f,  0.08f,  0.45f, veg, solid: false);
        Box(o, "Fridge_Tub1",        0.28f,  0.52f,  1.76f,0.3f,  0.12f,  0.2f,  clear, solid: false);
        Box(o, "Fridge_Tub1Greens",  0.28f,  0.5f,   1.76f,0.26f, 0.07f,  0.16f, veg, solid: false);
        Box(o, "Fridge_Tub2",        0.28f,  0.52f,  2.04f,0.3f,  0.12f,  0.2f,  clear, solid: false);
        Box(o, "Fridge_Tub2Food",    0.28f,  0.5f,   2.04f,0.26f, 0.07f,  0.16f, orange, solid: false);
        Box(o, "Fridge_Milk",        0.12f,  0.6f,   1.9f, 0.07f, 0.2f,   0.07f, milk, solid: false);
        // the light that comes on when the door opens
        GameObject fl = new GameObject("Fridge_Light");
        fl.transform.SetParent(o, false);
        fl.transform.localPosition = new Vector3(0.35f, 0.68f, 1.9f);
        Light light = fl.AddComponent<Light>();
        light.type = LightType.Point; light.color = new Color(0.85f, 0.93f, 1f);
        light.intensity = 1.2f; light.range = 0.9f; light.shadows = LightShadows.None;
        fridge.interiorLight = light;
        // door shelves on the inside of the fridge door, with bottles; they swing with the door
        Transform fd = fridge.transform;
        float fw = 0.6f;
        Box(fd, "Fridge_DoorLiner", -0.025f, 0f, -fw / 2f, 0.01f, bY1 - bY0 - 0.04f, fw - 0.04f, WhiteGloss, solid: false);
        for (int i = 0; i < 3; i++)
            Box(fd, "Fridge_DoorBin_" + (i + 1), -0.06f, -0.25f + i * 0.22f, -fw / 2f, 0.06f, 0.05f, fw - 0.08f, clear, solid: false);
        Cyl(fd, "Fridge_Bottle_1", -0.06f, -0.15f, -0.2f, 0.05f, 0.18f, green);
        Cyl(fd, "Fridge_Bottle_2", -0.06f, -0.16f, -0.28f, 0.05f, 0.16f, orange);
        Cyl(fd, "Fridge_Sauce",    -0.06f,  0.05f, -0.4f, 0.04f, 0.12f, RedPaint);
        // the striped tea towel hangs off the fridge handle (moved here from the vlog details)
        Box(fd, "Fridge_TeaTowel", 0.013f, 0.71f - bMid, -(fw - 0.12f), 0.008f, 0.2f, 0.13f, WhiteGloss, solid: false);

        Carcass(o, "PotUnit", 0.6f, bY0, 0.88f, 2.2f, 2.8f, white, Oak);
        // Under the hob: a cutlery drawer on top (photo), the pot cupboard door below it.
        const float drawerY0 = 0.72f;
        // Hinged on the wardrobe side (as in the real kitchen). Open, it lies flat against the open wardrobe door.
        OpenableDoor pots = Door(o, "PotCupboardDoor", 0.6f, bY0, drawerY0 - 0.005f, 2.8f, 2.2f, 0.62f, 0.15f, false, "cupboard");
        Box(o, "PotUnit_DrawerRail", 0.29f, drawerY0 - 0.012f, 2.5f, 0.54f, 0.018f, 0.56f, white, solid: false);
        BuildCutleryDrawer(o, 0.6f, drawerY0, bY1, 2.2f, 2.8f);
        Box(o, "PotUnit_Shelf",  0.29f, 0.48f, 2.5f, 0.54f, 0.018f, 0.56f, white, solid: false);
        Cyl(o, "BigPot",         0.3f,  0.2f,  2.4f, 0.24f, 0.16f, Steel);
        Cyl(o, "BigPotLid",      0.3f,  0.285f,2.4f, 0.245f,0.01f, Steel);
        Cyl(o, "FryingPan",      0.32f, 0.13f, 2.67f,0.24f, 0.03f, Black);
        Cyl(o, "Plates",         0.3f,  0.52f, 2.38f,0.22f, 0.06f, WhiteGloss);
        Cyl(o, "Bowls",          0.3f,  0.53f, 2.65f,0.15f, 0.08f, WhiteGloss);
        Box(pots.transform, "PotDoor_GreenCloth", 0.013f, 0.56f - (bY0 + drawerY0) / 2f, -(fw - 0.12f), 0.008f, 0.18f, 0.12f, green, solid: false);

        // ---------------- Wall cupboards (front at X 0.35) ----------------
        // Left of the microwave: crockery (photo 6). Right, above the hood: food (photo 5).
        Carcass(o, "CrockeryUnit", 0.35f, 1.5f, 2.25f, 1.0f, 1.6f, white, Oak);
        Door(o, "CrockeryDoor", 0.35f, 1.5f, 2.25f, 1.0f, 1.6f, 1.58f, 0.12f, false, "cupboard");
        Box(o, "Crockery_Shelf1", 0.165f, 1.75f, 1.3f, 0.31f, 0.018f, 0.56f, white, solid: false);
        Box(o, "Crockery_Shelf2", 0.165f, 2.0f,  1.3f, 0.31f, 0.018f, 0.56f, white, solid: false);
        Box(o, "Crockery_OrangeMat", 0.17f, 1.522f, 1.3f, 0.26f, 0.004f, 0.5f, orange, solid: false);
        Cyl(o, "Crockery_Bowl",   0.17f, 1.56f, 1.28f, 0.2f, 0.07f, WhiteGloss);   // between the memory camera and the glasses
        Cyl(o, "Crockery_Glass1", 0.17f, 1.575f,1.45f, 0.06f, 0.1f, GlassMat);
        Cyl(o, "Crockery_Glass2", 0.17f, 1.575f,1.53f, 0.06f, 0.1f, GlassMat);
        Cyl(o, "Crockery_Colander", 0.17f, 1.8f, 1.2f, 0.22f, 0.08f, green);
        Cyl(o, "Crockery_Pan",    0.17f, 1.766f,1.43f, 0.22f, 0.012f, Black);
        Cyl(o, "Crockery_Plates", 0.17f, 2.04f, 1.3f,  0.22f, 0.05f, WhiteGloss);
        Cyl(o, "Crockery_Mug",    0.17f, 2.06f, 1.5f,  0.08f, 0.09f, WhiteGloss);

        Carcass(o, "FoodUnit", 0.35f, 1.56f, 2.25f, 2.2f, 2.8f, white, Oak);
        Door(o, "FoodDoor", 0.35f, 1.56f, 2.25f, 2.8f, 2.2f, 1.65f, 0.12f, false, "cupboard");
        Box(o, "Food_Shelf1", 0.165f, 1.82f, 2.5f, 0.31f, 0.018f, 0.56f, white, solid: false);
        Box(o, "Food_Shelf2", 0.165f, 2.04f, 2.5f, 0.31f, 0.018f, 0.56f, white, solid: false);
        Box(o, "Food_Cereal", 0.17f, 1.69f, 2.3f,  0.08f, 0.22f, 0.15f, cereal, solid: false);
        Cyl(o, "Food_ChocJar",0.2f,  1.63f, 2.48f, 0.08f, 0.1f, choc);
        Cyl(o, "Food_JarLid", 0.2f,  1.685f,2.48f, 0.08f, 0.012f, WhiteGloss);
        Box(o, "Food_GreenBag", 0.17f, 1.64f, 2.68f, 0.15f, 0.12f, 0.12f, green, solid: false);
        Box(o, "Food_Bread",  0.17f, 1.87f, 2.6f,  0.12f, 0.08f, 0.25f, bread, solid: false);
        Cyl(o, "Food_Jar2",   0.17f, 1.88f, 2.33f, 0.07f, 0.1f, RedPaint);
        Box(o, "Food_Snacks", 0.17f, 2.1f,  2.45f, 0.2f,  0.1f, 0.35f, orange, solid: false);

        // ---------------- Wardrobe (X 0-0.6, Z 2.8-3.8): both doors open together ----------------
        // Inside: a high shelf on top, the hanging rail right across under it, and two low shelves at the
        // bottom (shoes and a storage box on the floor under them).
        Carcass(o, "WardrobeUnit", 0.6f, 0f, 2.25f, 2.8f, 3.8f, white, Oak);
        OpenableDoor wl = Door(o, "WardrobeDoor_Left",  0.6f, 0.02f, 2.24f, 2.8f, 3.3f, 1.15f, 0.3f, true, "wardrobe");
        OpenableDoor wr = Door(o, "WardrobeDoor_Right", 0.6f, 0.02f, 2.24f, 3.8f, 3.3f, 1.15f, 0.3f, true, "wardrobe");
        Transform anchor = new GameObject("Wardrobe_PromptAnchor").transform;
        anchor.SetParent(o, false);
        anchor.localPosition = new Vector3(0.6f, 1.15f, 3.3f);
        wl.promptAnchor = anchor;
        wl.alsoMove = new[] { wr };
        wr.promptAnchor = null;

        Box(o, "Wardrobe_TopShelf", 0.29f, 1.92f, 3.3f,  0.54f, 0.018f, 0.96f, white, solid: false);
        Box(o, "Wardrobe_Rail",     0.3f,  1.83f, 3.3f,  0.02f, 0.02f,  0.94f, Steel, solid: false);
        const float lowShelf1 = 0.32f, lowShelf2 = 0.62f;
        Box(o, "Wardrobe_LowShelf_1", 0.29f, lowShelf1, 3.3f, 0.54f, 0.018f, 0.96f, white, solid: false);
        Box(o, "Wardrobe_LowShelf_2", 0.29f, lowShelf2, 3.3f, 0.54f, 0.018f, 0.96f, white, solid: false);
        Color[] clothes = {
            new Color(0.3f, 0.36f, 0.2f), new Color(0.75f, 0.12f, 0.12f), new Color(0.95f, 0.95f, 0.93f),
            new Color(0.12f, 0.15f, 0.3f), new Color(0.55f, 0.56f, 0.58f), new Color(0.3f, 0.5f, 0.75f),
            new Color(0.82f, 0.74f, 0.6f), new Color(0.08f, 0.08f, 0.09f), new Color(0.4f, 0.65f, 0.35f) };
        float[] lengths = { 0.85f, 0.6f, 0.65f, 0.95f, 0.7f, 0.6f, 1.0f, 0.75f, 0.65f };   // all clear of the low shelves
        for (int i = 0; i < clothes.Length; i++)
        {
            float z = 2.88f + i * 0.095f;   // spread along the whole rail
            Box(o, "Hanger_" + (i + 1),  0.3f, 1.8f, z, 0.38f, 0.012f, 0.01f, Black, solid: false);
            Box(o, "Clothes_" + (i + 1), 0.3f, 1.79f - lengths[i] / 2f, z, 0.44f, lengths[i], 0.035f,
                Mat("Clothes_" + (i + 1), clothes[i], 0.05f), solid: false);
        }
        Box(o, "Wardrobe_StorageBox", 0.3f, 0.13f, 3.1f, 0.4f, 0.22f, 0.4f, Cardboard, solid: false);
        // shoes and the storage box on the floor, sandals + a basket on the first low shelf, folded clothes
        // and another basket on the second
        Box(o, "Sneakers_L", 0.25f, 0.05f, 3.55f, 0.26f, 0.08f, 0.09f, WhiteGloss, solid: false);
        Box(o, "Sneakers_R", 0.25f, 0.05f, 3.66f, 0.26f, 0.08f, 0.09f, WhiteGloss, solid: false);
        Box(o, "Sandals_L",  0.25f, lowShelf1 + 0.024f, 3.55f, 0.25f, 0.03f, 0.09f, Brown, solid: false);
        Box(o, "Sandals_R",  0.25f, lowShelf1 + 0.024f, 3.66f, 0.25f, 0.03f, 0.09f, Brown, solid: false);
        Box(o, "Basket_1",   0.3f,  lowShelf1 + 0.094f, 3.05f, 0.4f, 0.17f, 0.3f, WhiteGloss, solid: false);
        Box(o, "Folded_1",   0.3f,  lowShelf2 + 0.059f, 3.63f, 0.3f, 0.1f,  0.28f, Mat("Clothes_4", clothes[3], 0.05f), solid: false);
        Box(o, "Folded_2",   0.3f,  lowShelf2 + 0.149f, 3.63f, 0.3f, 0.08f, 0.28f, Mat("Clothes_7", clothes[6], 0.05f), solid: false);
        Box(o, "Basket_2",   0.3f,  lowShelf2 + 0.094f, 3.05f, 0.4f, 0.17f, 0.3f, WhiteGloss, solid: false);
        Box(o, "Wardrobe_Bag",  0.3f, 2.05f, 3.05f, 0.35f, 0.24f, 0.4f, olive, solid: false);
        Box(o, "Wardrobe_Box2", 0.3f, 2.04f, 3.55f, 0.4f, 0.22f, 0.35f, Cardboard, solid: false);

        // ---------------- Bathroom sliding door: E slides it shut along its oak rail, and open again ----------------
        // The door box is scaled, so it and its pulls go under an unscaled "BathroomDoor" pivot that moves.
        Transform slide = FindIn(room, "SlidingDoor");
        if (slide != null)
        {
            Transform pivot = slide.parent.name == "BathroomDoor" ? slide.parent : null;
            if (pivot == null)
            {
                pivot = new GameObject("BathroomDoor").transform;
                Undo.RegisterCreatedObjectUndo(pivot.gameObject, "Make Doors Openable");
                pivot.SetParent(slide.parent, false);
                pivot.localPosition = slide.localPosition;
                Undo.SetTransformParent(slide, pivot, "Make Doors Openable");
                Transform outerPull = FindIn(room, "DoorPull");
                if (outerPull != null) Undo.SetTransformParent(outerPull, pivot, "Make Doors Openable");
            }
            Transform pull = FindIn(pivot, "DoorPull");
            if (pull != null && FindIn(pivot, "DoorPull_Inside") == null)
            {
                // a matching pull on the bathroom side, so it looks right from inside too
                GameObject inside = Object.Instantiate(pull.gameObject, pivot);
                inside.name = "DoorPull_Inside";
                Vector3 lp = pull.localPosition; lp.x = -lp.x; inside.transform.localPosition = lp;
                Undo.RegisterCreatedObjectUndo(inside, "Make Doors Openable");
            }
            foreach (var c in pivot.GetComponents<OpenableDoor>()) Undo.DestroyObjectImmediate(c);
            foreach (var c in pivot.GetComponents<Interactable>()) Undo.DestroyObjectImmediate(c);

            OpenableDoor bath = Undo.AddComponent<OpenableDoor>(pivot.gameObject);
            bath.thing = "bathroom door";
            bath.startsOpen = true;                         // parked open, as in the photos
            float closedZ = (BathDoorStart + BathDoorEnd) / 2f;
            bath.slideBy = new Vector3(0f, 0f, pivot.localPosition.z - closedZ);
            bath.swingTime = 0.7f;
            bath.promptAnchor = pull != null ? pull : pivot;
            bath.promptOffset = new Vector3(-0.06f, 0f, 0f); // on the corridor side of the pull
            foreach (Transform t in pivot.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        }

        // Everything riding on a door moves with it, so none of it can be static.
        foreach (OpenableDoor door in o.GetComponentsInChildren<OpenableDoor>(true))
            foreach (Transform t in door.GetComponentsInChildren<Transform>(true))
                t.gameObject.isStatic = false;
    }

    // The cutlery drawer under the hob: an oak front with a bar handle, a grey drawer box behind it with the
    // moulded cutlery tray (long slots on the left, one wide compartment on the right), a few knives and forks.
    // E slides it out of the cupboard (OpenableDoor with Slide By), pulled out toward the room (+X).
    static void BuildCutleryDrawer(Transform p, float front, float y0, float y1, float z0, float z1)
    {
        Material tray = Mat("Drawer_Grey",  new Color(0.46f, 0.52f, 0.58f), 0.35f);
        Material moul = Mat("Drawer_Tray",  new Color(0.34f, 0.39f, 0.45f), 0.3f);
        float h = y1 - y0, w = z1 - z0;
        Transform d = Group(p, "CutleryDrawer");
        d.localPosition = new Vector3(front, (y0 + y1) / 2f, (z0 + z1) / 2f);
        Box(d, "CutleryDrawer_Front", -0.01f, 0f, 0f, 0.02f, h - 0.004f, w - 0.004f, Oak, solid: true);
        GameObject handle = Box(d, "CutleryDrawer_Handle", 0.006f, 0.015f, 0f, 0.01f, 0.015f, 0.15f, Black, solid: false);

        // the drawer box (0.5 deep, just inside the cupboard sides)
        const float depth = 0.5f, boxH = 0.09f;
        float inner = w - 0.06f, by = -h / 2f + 0.02f;     // bottom of the box
        Box(d, "CutleryDrawer_Bottom", -0.02f - depth / 2f, by,              0f, depth, 0.006f, inner, tray, solid: false);
        Box(d, "CutleryDrawer_SideA",  -0.02f - depth / 2f, by + boxH / 2f, -inner / 2f, depth, boxH, 0.01f, tray, solid: false);
        Box(d, "CutleryDrawer_SideB",  -0.02f - depth / 2f, by + boxH / 2f,  inner / 2f, depth, boxH, 0.01f, tray, solid: false);
        Box(d, "CutleryDrawer_Back",   -0.02f - depth,      by + boxH / 2f,  0f, 0.01f, boxH, inner, tray, solid: false);
        // moulded tray: four long slots on the left 60%, a wide compartment on the right
        float tz0 = -inner / 2f + 0.01f, slot = inner * 0.6f / 4f;
        for (int i = 1; i <= 4; i++)
            Box(d, "CutleryTray_Divider_" + i, -0.02f - depth / 2f, by + 0.025f, tz0 + i * slot, depth - 0.02f, 0.045f, 0.008f, moul, solid: false);
        Box(d, "CutleryTray_Cross", -0.02f - depth + 0.12f, by + 0.02f, tz0 + slot * 2f, 0.008f, 0.035f, slot * 4f, moul, solid: false);
        // a knife, a fork and a spoon in the first three slots
        for (int i = 0; i < 3; i++)
            Box(d, "Cutlery_" + (i + 1), -0.02f - depth / 2f + 0.05f, by + 0.01f, tz0 + (i + 0.5f) * slot, 0.2f, 0.004f, 0.018f, Steel, solid: false);

        OpenableDoor door = d.gameObject.AddComponent<OpenableDoor>();
        door.thing = "drawer";
        door.slideBy = new Vector3(0.4f, 0f, 0f);
        door.swingTime = 0.4f;
        door.promptAnchor = handle.transform;
    }

    // Hollow cupboard body open at the front (front face at X = front, back against the wall at X 0),
    // with one invisible collider so you can't walk into it.
    static void Carcass(Transform p, string name, float front, float y0, float y1, float z0, float z1,
                        Material inside, Material sides)
    {
        const float t = 0.018f;
        float d = front - 0.02f;            // the door fills the last 2 cm
        float cy = (y0 + y1) / 2f, cz = (z0 + z1) / 2f, h = y1 - y0, w = z1 - z0;
        Box(p, name + "_Back",   t / 2f, cy, cz, t, h, w, inside, solid: false);
        Box(p, name + "_Top",    d / 2f, y1 - t / 2f, cz, d, t, w, inside, solid: false);
        Box(p, name + "_Bottom", d / 2f, y0 + t / 2f, cz, d, t, w, inside, solid: false);
        Box(p, name + "_SideA",  d / 2f, cy, z0 + t / 2f, d, h, t, sides, solid: false);
        Box(p, name + "_SideB",  d / 2f, cy, z1 - t / 2f, d, h, t, sides, solid: false);
        GameObject col = new GameObject(name + "_Collider");
        col.transform.SetParent(p, false);
        BoxCollider bc = col.AddComponent<BoxCollider>();
        bc.center = new Vector3(d / 2f, cy, cz);
        bc.size = new Vector3(d, h, w);
        col.isStatic = true;
        col.layer = 2;   // "Ignore Raycast": doesn't hide the E prompts of things inside (still blocks walking)
    }

    // A hinged oak door on a cupboard front. The returned object is the hinge pivot (it rotates);
    // the panel and handle are its children. hingeZ = hinge edge, otherZ = the edge that swings out.
    static OpenableDoor Door(Transform p, string name, float front, float y0, float y1,
                             float hingeZ, float otherZ, float handleY, float handleLength,
                             bool verticalHandle, string thing)
    {
        float w = Mathf.Abs(otherZ - hingeZ);
        float dir = Mathf.Sign(otherZ - hingeZ);
        float cy = (y0 + y1) / 2f;
        Transform pivot = Group(p, name);
        pivot.localPosition = new Vector3(front, cy, hingeZ);
        // Solid: the panel's collider swings with it, so you bump into an open door instead of walking through.
        Box(pivot, name + "_Panel", -0.01f, 0f, dir * w / 2f, 0.02f, y1 - y0 - 0.004f, w - 0.004f, Oak, solid: true);
        GameObject handle = verticalHandle
            ? Box(pivot, name + "_Handle", 0.01f,  handleY - cy, dir * (w - 0.05f), 0.015f, handleLength, 0.015f, Black, solid: false)
            : Box(pivot, name + "_Handle", 0.006f, handleY - cy, dir * (w - 0.12f), 0.01f, 0.015f, handleLength, Black, solid: false);
        OpenableDoor door = pivot.gameObject.AddComponent<OpenableDoor>();
        door.thing = thing;
        // Always swings out into the room, and stops square to the cupboard front (90 deg), so it lies flat
        // against the next cupboard's edge instead of swinging into it (or into the wall beside it).
        door.openAngle = 90f * dir;
        door.promptAnchor = handle.transform;
        foreach (Transform t in pivot.GetComponentsInChildren<Transform>(true))
            t.gameObject.isStatic = false;    // it moves, so no static batching / baked lighting
        return door;
    }

    // ======================================================================
    // Memory cameras: my DJI Osmo Pocket 3 (References/dji camera.png), the camera I vlogged Spain with.
    // Each one is a collectible that plays a video memory (MemoryCamera.cs + MemoryPlayer.cs). They stay
    // put after being found (so you can rewatch), with a gold prompt + twinkle until then (IntroScreen.cs
    // explains the goal when the room loads, MemoriesHud.cs counts them):
    //   1. inside the upper-left kitchen cupboard (open the door first)  -> 10 May 2026, 23:41
    //   2. on the shelf above the desk, at the window end                -> 9 May 2026, 12:36
    // The videos are in Assets/StreamingAssets/Videos (converted from the DJI exports in Assets/Videos).
    //
    // Bilbao > Add Memory Cameras  adds them to the open room (no rebuild). Running it again replaces them.
    // ======================================================================
    [MenuItem("Bilbao/Add Memory Cameras")]
    public static void AddMemoryCamerasToOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        materialCache.Clear();
        Undo.SetCurrentGroupName("Add Memory Cameras");
        BuildMemoryCameras(room.transform);
        PhotoTextures.Apply();   // rounds the camera's edges too (also saves the scene)
        Debug.Log("Added the memory cameras.");
    }

    static void BuildMemoryCameras(Transform room)
    {
        RemoveByName(room, "Memories");
        Transform m = Group(room, "Memories");
        Undo.RegisterCreatedObjectUndo(m.gameObject, "Add Memory Cameras");

        // The cupboard bodies' invisible colliders go on "Ignore Raycast", so the camera's prompt inside
        // an open cupboard isn't hidden by them (you still can't walk into the cupboards).
        foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
            if (t.name.EndsWith("_Collider") && t.GetComponent<BoxCollider>() != null) t.gameObject.layer = 2;

        // Each camera is turned to face what its video's first frame shows. Yaw: 0 = toward the window,
        // 90 = straight across the room (bathroom / bed side), 180 = toward the entry door.
        // 1. Upper-left kitchen cupboard, at the left of the orange mat, then the bowl, then the glasses.
        //    First frame: looking out past the cooks, down the corridor toward the window.
        Transform crockery = FindIn(room, "CrockeryDoor");
        Transform bowl = FindIn(room, "Crockery_Bowl");
        if (bowl != null) bowl.localPosition = new Vector3(bowl.localPosition.x, bowl.localPosition.y, 1.28f);   // make room
        MemoryCamera kitchen = DjiCamera(m, "MemoryCamera_Kitchen", new Vector3(0.2f, 1.524f, 1.1f), yaw: 50f);
        kitchen.shotTilt = 8f;
        kitchen.number = 1;
        kitchen.videoFile = "Videos/memory_kitchen_2026-05-10.mp4";
        kitchen.caption = "10 May 2026, 23:41";
        kitchen.insideOf = crockery != null ? crockery.GetComponent<OpenableDoor>() : null;
        kitchen.insideOfDoor = "CrockeryDoor";   // re-found by name at runtime if the doors get rebuilt

        // 2. Shelf above the desk (top at Y 1.58), at the window end.
        //    First frame: looking down over the desk chair at the bed, the entry in the far corner.
        MemoryCamera desk = DjiCamera(m, "MemoryCamera_Desk", new Vector3(0.27f, 1.58f, 5.02f), yaw: 140f);
        desk.shotTilt = 38f;
        desk.number = 2;
        desk.videoFile = "Videos/memory_desk_2026-05-09.mp4";
        desk.caption = "9 May 2026, 12:36";
    }

    // DJI Osmo Pocket 3, about 14 cm tall: black handle with the screen, joystick and orange record button,
    // a short neck, and the gimbal arm holding the round lens. Stands on 'bottom', screen and lens facing
    // the 'yaw' direction (0 = toward the window, 90 = across the room, i.e. its own +X).
    static MemoryCamera DjiCamera(Transform parent, string name, Vector3 bottom, float yaw)
    {
        Material body   = Mat("DJI_Body",   new Color(0.07f, 0.07f, 0.075f), 0.35f);
        Material screen = Mat("DJI_Screen", new Color(0.18f, 0.26f, 0.38f), 0.9f, 0f, mat => MakeGlow(mat, 0.6f));
        Material lens   = Mat("DJI_Lens",   new Color(0.08f, 0.12f, 0.2f), 0.95f, 0.3f);
        Material orange = Mat("DJI_Record", new Color(1f, 0.45f, 0.1f), 0.5f);

        Transform c = Group(parent, name);
        c.localPosition = bottom;
        c.localRotation = Quaternion.Euler(0f, yaw - 90f, 0f);
        Box(c, "Handle",      0f,      0.05f,  0f,      0.033f, 0.1f,   0.042f, body, solid: false);
        Box(c, "Screen",      0.0172f, 0.068f, 0f,      0.002f, 0.046f, 0.031f, screen, solid: false);
        Cyl(c, "Joystick",    0.0175f, 0.026f, -0.008f, 0.012f, 0.006f, Grey, axis: 'x');
        Cyl(c, "RecordButton",0.0175f, 0.026f, 0.009f,  0.009f, 0.005f, orange, axis: 'x');
        Cyl(c, "Neck",        0f,      0.108f, 0f,      0.03f,  0.016f, body);
        Box(c, "GimbalArm",   0f,      0.126f, -0.017f, 0.016f, 0.03f,  0.009f, body, solid: false);
        Box(c, "Head",        0.003f,  0.143f, 0.002f,  0.026f, 0.026f, 0.032f, body, solid: false);
        Cyl(c, "LensRing",    0.017f,  0.143f, 0.004f,  0.02f,  0.006f, body, axis: 'x');
        Cyl(c, "LensGlass",   0.0205f, 0.143f, 0.004f,  0.013f, 0.002f, lens, axis: 'x');
        ParticleSystem glint = Glint(c, new Vector3(0.01f, 0.08f, 0f));
        foreach (Transform t in c.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        MemoryCamera memory = c.gameObject.AddComponent<MemoryCamera>();
        memory.glint = glint;
        return memory;
    }

    // A slow gold twinkle around a memory camera, so it stands out from across the room.
    static ParticleSystem Glint(Transform parent, Vector3 localCentre)
    {
        const string texPath = "Assets/Textures/Room/Sparkle.png";
        if (AssetImporter.GetAtPath(texPath) is TextureImporter importer && !importer.alphaIsTransparency)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        string matPath = MaterialFolder + "/Sparkle.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            // Additive: it only ever brightens, like a glint of light.
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(mat, matPath);
        }

        GameObject go = new GameObject("Glint");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localCentre;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 0.8f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.95f, 0.8f));
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 10;

        var emission = ps.emission;
        emission.rateOverTime = 3.5f;

        var shape = ps.shape;                       // around the camera, mostly on the side facing the room
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(0.06f, 0.16f, 0.07f);

        var size = ps.sizeOverLifetime;             // grows then shrinks: a twinkle
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.35f, 1f), new Keyframe(1f, 0f)));

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();
        return ps;
    }

    // ======================================================================
    // Details from my room vlog (References/photo_1 ... photo_20, 30 Nov 2026):
    // kitchen counter clutter, cloths on the cabinet handles, the mop, the fuse box by the door,
    // bathroom towels/toiletries/shelves, the long oak shelf above the bed, my bag,
    // and everything on my desk + the map and receipts pinned to the cork board.
    //
    // Bilbao > Add Details From Vlog  adds these to the room that's open now WITHOUT rebuilding,
    // so anything added by hand is kept. Running it again replaces them (no duplicates).
    // ======================================================================
    [MenuItem("Bilbao/Add Details From Vlog")]
    public static void AddVlogDetailsToOpenRoom()
    {
        GameObject room = GameObject.Find("Room");
        if (room == null)
        {
            EditorUtility.DisplayDialog("No room found", "Open the BilbaoRoom scene first.", "OK");
            return;
        }
        materialCache.Clear();
        Undo.SetCurrentGroupName("Add Details From Vlog");
        BuildVlogDetails(room.transform);
        KeepWide(room.transform, "VlogDetails");
        PhotoTextures.Apply();   // real-size wood grain on the new oak pieces (also saves the scene)
        Debug.Log("Added the details from the vlog photos.");
    }

    static void BuildVlogDetails(Transform room)
    {
        // Replace an earlier run, the plain dish-rack block, and the small cubby (it's really a long shelf).
        string[] old = { "VlogDetails", "DishRack", "Cubby_Back", "Cubby_Top", "Cubby_Bottom", "Cubby_Side1", "Cubby_Side2" };
        foreach (string name in old)
            foreach (Transform t in room.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == name) { Undo.DestroyObjectImmediate(t.gameObject); break; }

        Transform v = Group(room, "VlogDetails");
        Undo.RegisterCreatedObjectUndo(v.gameObject, "Add Details From Vlog");

        Material lilac   = Mat("Towel_Lilac",  new Color(0.82f, 0.79f, 0.93f), 0.05f);
        Material yellow  = Mat("Towel_Edge",   new Color(0.93f, 0.88f, 0.25f), 0.05f);
        Material green   = Mat("Cloth_Green",  new Color(0.42f, 0.74f, 0.33f), 0.05f);
        Material olive   = Mat("Bag_Olive",    new Color(0.44f, 0.48f, 0.29f), 0.1f);
        Material oil     = Mat("Bottle_Oil",   new Color(0.95f, 0.78f, 0.25f), 0.8f);
        Material soy     = Mat("Bottle_Soy",   new Color(0.33f, 0.17f, 0.07f), 0.8f);
        Material soap    = Mat("Bottle_Soap",  new Color(0.72f, 0.8f, 0.52f), 0.6f);
        Material paper   = Mat("Paper_Map",    new Color(0.93f, 0.9f, 0.8f), 0.05f);
        Material tissue  = Mat("Box_Tissue",   new Color(0.42f, 0.29f, 0.23f), 0.2f);
        Material rugMat  = Mat("Rug_Brown",    new Color(0.38f, 0.27f, 0.2f), 0.05f);

        // ---------------- Kitchen (counter top at Y 0.92, front edge X 0.62) ----------------
        Transform k = Group(v, "Kitchen");
        // the soap (the tap + water filter: BuildKitchenSink)
        Cyl(k, "Soap",        0.1f,  0.98f, 1.53f, 0.06f, 0.12f, soap);
        Cyl(k, "SoapPump",    0.1f,  1.06f, 1.53f, 0.015f, 0.04f, Black);
        // the lilac towel with a yellow edge, draped over the front of the sink
        Box(k, "SinkTowel_Top",   0.5f,   0.925f, 1.4f, 0.24f, 0.006f, 0.4f, lilac, solid: false);
        Box(k, "SinkTowel_Front", 0.625f, 0.85f,  1.4f, 0.006f, 0.15f, 0.4f, lilac, solid: false);
        Box(k, "SinkTowel_Edge",  0.627f, 0.772f, 1.4f, 0.006f, 0.012f, 0.4f, yellow, solid: false);
        // socket on the backsplash above the dish rack
        Box(k, "Socket_Kitchen",  0.022f, 1.15f, 1.75f, 0.01f, 0.08f, 0.08f, WhiteGloss, solid: false);
        // (the wire dish rack: BuildDishRack)
        // bottles by the paper towels, the wire trivet and a white mug by the hob
        Cyl(k, "OilBottle",    0.08f, 1.04f,  2.22f, 0.07f, 0.24f, oil);
        Cyl(k, "OilCap",       0.08f, 1.17f,  2.22f, 0.035f, 0.025f, RedPaint);
        Cyl(k, "SoyBottle",    0.13f, 1.03f,  2.29f, 0.06f, 0.22f, soy);
        Cyl(k, "SoyCap",       0.13f, 1.155f, 2.29f, 0.03f, 0.03f, green);
        Cyl(k, "Trivet",       0.36f, 0.925f, 2.22f, 0.2f,  0.005f, Steel);
        Cyl(k, "Mug",          0.5f,  0.97f,  2.12f, 0.085f, 0.1f, WhiteGloss);
        Box(k, "MugHandle",    0.55f, 0.97f,  2.12f, 0.025f, 0.06f, 0.01f, WhiteGloss, solid: false);
        // (the tea towel and green cloth on the cupboard handles are added with the doors: BuildOpenables)
        // (the mop leaning in the corner by the door: BuildExtraWalls)

        // ---------------- Entry ----------------
        Box(v, "FuseBox", 1.49f, 2.0f, 0.25f, 0.03f, 0.3f, 0.3f, WhiteGloss, solid: false);

        // ---------------- Bathroom (inside X 1.6-2.7) ----------------
        Transform b = Group(v, "Bathroom");
        Box(b, "TowelHook",   2.525f, 1.62f, TowelHookZ, 0.02f, 0.02f, 0.03f, Steel, solid: false);
        Cyl(b, "Sink_PinkBottle",   2.62f, 0.93f, BathSinkZ - 0.15f, 0.04f, 0.11f, Pink);
        Cyl(b, "Sink_ToothbrushCup",2.62f, 0.92f, BathSinkZ - 0.07f, 0.06f, 0.09f, WhiteGloss);
        Cyl(b, "Sink_Toothbrush",   2.62f, 0.99f, BathSinkZ - 0.07f, 0.012f, 0.14f, green);
        Cyl(b, "Sink_YellowBottle", 2.62f, 0.94f, BathSinkZ + 0.12f, 0.045f, 0.12f, oil);
        Cyl(b, "Sink_BlackBottle",  2.62f, 0.95f, BathSinkZ + 0.19f, 0.035f, 0.15f, Black);
        Cyl(b, "Shower_Bottle1", 2.6f,  0.14f, BathLength - 0.17f, 0.06f, 0.16f, WhiteGloss);
        Cyl(b, "Shower_Bottle2", 2.6f,  0.14f, BathLength - 0.25f, 0.06f, 0.16f, soap);
        Cyl(b, "Shower_Bottle3", 2.52f, 0.13f, BathLength - 0.17f, 0.05f, 0.14f, soy);
        Cyl(b, "CeilingVent", 2.15f, 2.245f, BathInnerStart + 0.5f, 0.16f, 0.01f, Grey);
        Box(b, "BathMat",     2.2f, 0.004f, BathMatZ, 0.4f, 0.008f, 0.6f, rugMat, solid: false);

        // ---------------- Bed: the long open oak shelf on the wall above it, and my bag ----------------
        Transform s = Group(v, "BedShelf");
        const float sz = BedStart + BedPanelLength / 2f, sw = BedPanelLength;   // hugs the bed-head corner, as long as the oak panel
        Box(s, "Shelf_Back",   2.69f,  1.75f, sz, 0.02f, 0.3f, sw, Oak, solid: false);
        Box(s, "Shelf_Top",    2.575f, 1.89f, sz, 0.25f, 0.02f, sw, Oak, solid: false);
        Box(s, "Shelf_Bottom", 2.575f, 1.61f, sz, 0.25f, 0.02f, sw, Oak, solid: false);
        Box(s, "Shelf_Left",   2.575f, 1.75f, sz - sw / 2f + 0.01f, 0.25f, 0.3f, 0.02f, Oak, solid: false);
        Box(s, "Shelf_Right",  2.575f, 1.75f, sz + sw / 2f - 0.01f, 0.25f, 0.3f, 0.02f, Oak, solid: false);
        // (my green hoodie on the bed: Detail Props, BlockoutBuilder.Props.cs)

        // ---------------- Desk (top at Y 0.75) ----------------
        Transform d = Group(v, "Desk");
        Box(d, "TissueBox",   0.12f, 0.8f,  3.98f, 0.12f, 0.1f, 0.22f, tissue, solid: false);
        Box(d, "Tissue",      0.12f, 0.87f, 3.98f, 0.06f, 0.04f, 0.08f, WhiteGloss, solid: false);
        GameObject frame = Box(d, "LEDMirror", 0.16f, 0.86f, 4.22f, 0.015f, 0.22f, 0.16f, WhiteGloss, solid: false);
        frame.transform.localRotation = Quaternion.Euler(0f, 0f, 10f);
        GameObject face = Box(d, "LEDMirror_Glass", 0.168f, 0.86f, 4.22f, 0.006f, 0.19f, 0.13f, MirrorMat, solid: false);
        face.transform.localRotation = Quaternion.Euler(0f, 0f, 10f);
        Box(d, "Tablet_Case", 0.4f,  0.753f, 4.25f, 0.19f, 0.006f, 0.26f, Grey, solid: false);
        Box(d, "Tablet",      0.4f,  0.757f, 4.25f, 0.18f, 0.004f, 0.25f, Black, solid: false);
        Box(d, "Phone",       0.44f, 0.755f, 4.88f, 0.15f, 0.008f, 0.075f, Black, solid: false);
        Box(d, "Controller",      0.33f, 0.77f, 5.0f,  0.08f, 0.035f, 0.14f, Black, solid: false);
        Box(d, "Controller_GripL",0.36f, 0.765f, 4.94f, 0.07f, 0.03f, 0.04f, Black, solid: false);
        Box(d, "Controller_GripR",0.36f, 0.765f, 5.06f, 0.07f, 0.03f, 0.04f, Black, solid: false);
        Cyl(d, "PenCup",      0.08f, 0.805f, 4.83f, 0.08f, 0.11f, Grey);
        Cyl(d, "Brush1",      0.07f, 0.9f,   4.82f, 0.008f, 0.2f, Pink);
        Cyl(d, "Brush2",      0.09f, 0.89f,  4.84f, 0.008f, 0.18f, Black);
        Cyl(d, "Brush3",      0.08f, 0.91f,  4.85f, 0.008f, 0.22f, oil);
        // the map and receipts pinned to the cork board (board face at X 0.02)
        Box(d, "PinnedMap",      0.022f, 1.42f, 3.98f, 0.003f, 0.3f,  0.24f,  paper, solid: false);
        Box(d, "PinnedReceipt1", 0.022f, 1.28f, 4.15f, 0.003f, 0.45f, 0.06f,  WhiteGloss, solid: false);
        Box(d, "PinnedReceipt2", 0.022f, 1.32f, 4.22f, 0.003f, 0.38f, 0.055f, WhiteGloss, solid: false);
    }

    static Material WallWhite    => Mat("WallWhite",    new Color(0.92f, 0.92f, 0.90f), 0.1f);
    static Material CeilingWhite => Mat("CeilingWhite", new Color(0.96f, 0.96f, 0.95f), 0.05f);
    static Material FloorWood    => Mat("FloorWood",    new Color(0.52f, 0.37f, 0.25f), 0.35f);
    static Material Oak          => Mat("Oak",          new Color(0.78f, 0.64f, 0.47f), 0.25f);
    static Material Granite      => Mat("Granite",      new Color(0.07f, 0.07f, 0.08f), 0.75f);
    static Material Cork         => Mat("Cork",         new Color(0.84f, 0.56f, 0.33f), 0.05f);
    static Material Tile         => Mat("Tile",         new Color(0.90f, 0.87f, 0.81f), 0.45f);
    static Material WhiteGloss   => Mat("WhiteGloss",   new Color(0.96f, 0.96f, 0.96f), 0.6f);
    static Material Steel        => Mat("Steel",        new Color(0.72f, 0.73f, 0.75f), 0.65f, 0.9f);
    static Material Black        => Mat("Black",        new Color(0.04f, 0.04f, 0.045f), 0.4f);
    static Material Grey         => Mat("Grey",         new Color(0.55f, 0.55f, 0.57f), 0.3f);
    static Material MirrorMat    => Mat("Mirror",       new Color(0.90f, 0.92f, 0.94f), 0.98f, 1f);
    static Material Bedding      => Mat("Bedding",      new Color(0.97f, 0.97f, 0.98f), 0.05f);
    static Material Pink         => Mat("PinkBlanket",  new Color(0.93f, 0.74f, 0.76f), 0.05f);
    static Material RedPaint     => Mat("Red",          new Color(0.62f, 0.07f, 0.05f), 0.6f);
    static Material BlueCloth    => Mat("BlueCloth",    new Color(0.45f, 0.65f, 0.85f), 0.05f);
    static Material Cardboard    => Mat("Cardboard",    new Color(0.72f, 0.55f, 0.37f), 0.1f);
    static Material Brown        => Mat("Brown",        new Color(0.35f, 0.22f, 0.15f), 0.2f);
    static Material Navy         => Mat("Jacket",       new Color(0.10f, 0.10f, 0.14f), 0.1f);
    static Material GlassMat     => Mat("Glass",        new Color(0.80f, 0.90f, 0.95f, 0.2f), 0.95f, 0f, MakeTransparent);
    static Material WarmGlow     => Mat("WarmGlow",     new Color(1f, 0.72f, 0.4f), 0.5f, 0f, m => MakeGlow(m, 2f));
    static Material SkyView      => Mat("SkyView",      new Color(0.62f, 0.76f, 0.92f), 0f, 0f, m => MakeGlow(m, 1f));

    const string MaterialFolder = "Assets/Materials/Room";
    static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();

    // Loads Assets/Materials/Room/<name>.mat, or creates it with this colour if it doesn't exist yet.
    // 'extraSetup' runs only when the material is first created (used for glass and glowing materials).
    static Material Mat(string name, Color color, float smoothness, float metallic = 0f,
                        Action<Material> extraSetup = null)
    {
        if (materialCache.TryGetValue(name, out Material cached)) return cached;

        string path = MaterialFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialFolder))     AssetDatabase.CreateFolder("Assets/Materials", "Room");

            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            extraSetup?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, path);
        }
        materialCache[name] = mat;
        return mat;
    }

    // Turns a URP Lit material see-through (uses the colour's alpha).
    static void MakeTransparent(Material m)
    {
        m.SetFloat("_Surface", 1f); // 0 = Opaque, 1 = Transparent
        m.SetFloat("_Blend", 0f);   // Alpha blending
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
    }

    // Makes a material glow in its own colour (for the LED strip and the sky placeholder).
    static void MakeGlow(Material m, float strength)
    {
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", m.GetColor("_BaseColor") * strength);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
    }

    // ======================================================================
    // Shape helpers
    // ======================================================================

    // Empty object used as a folder in the Hierarchy.
    static Transform Group(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.isStatic = true;
        return go.transform;
    }

    // A box: centre (x,y,z), size (sx,sy,sz).
    // solid = true keeps its collider (you bump into it); false = decoration you can't hit.
    static GameObject Box(Transform parent, string name, float x, float y, float z,
                          float sx, float sy, float sz, Material mat, bool solid = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Place(go, parent, name, new Vector3(x, y, z), new Vector3(sx, sy, sz), mat, solid);
        return go;
    }

    // A cylinder: centre (x,y,z), diameter and height. Stands upright unless axis = 'x' (lies along X).
    static GameObject Cyl(Transform parent, string name, float x, float y, float z,
                          float diameter, float height, Material mat, bool solid = false, char axis = 'y')
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        // Unity's cylinder is 2 units tall at scale 1, so height is halved.
        Place(go, parent, name, new Vector3(x, y, z), new Vector3(diameter, height / 2f, diameter), mat, solid);
        if (axis == 'x') go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        return go;
    }

    static void Place(GameObject go, Transform parent, string name, Vector3 centre, Vector3 size,
                      Material mat, bool solid)
    {
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = centre;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = true; // never moves -> lighting can be baked onto it later
    }

    // Glass shouldn't cast a solid shadow.
    static void Glass(GameObject go)
    {
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    static void AddLight(Transform parent, string name, LightType type, float x, float y, float z,
                         Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        Light light = go.AddComponent<Light>();
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        if (type == LightType.Spot)
        {
            light.spotAngle = 120f;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // point straight down
        }
    }
}
