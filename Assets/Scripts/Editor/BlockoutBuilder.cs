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

public static class BlockoutBuilder
{
    // ---------- Key layout numbers (change one, then rebuild) ----------
    // Bathroom length along Z, from the entry wall to the OUTSIDE of its back wall.
    // The bed's head is against that wall, so this also sets the gap between the bed and the window:
    // 5.5 - 3.1 - 2.05 = 0.35 m, just enough for the suitcase (as in the photos).
    const float BathLength = 3.1f;
    const float BedLength  = 2.05f;
    const float BedStart   = BathLength;              // bed head Z
    const float BedEnd     = BathLength + BedLength;  // bed foot Z
    // Bathroom door opening in the corridor-side wall.
    const float BathDoorStart = 0.575f;               // Z where the opening starts (centred on Z 1.0)
    const float BathDoorEnd   = 1.425f;               // 0.85 m wide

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
        AimSunThroughWindow();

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

        // Oak trim around the door (the right side is hidden by the bathroom wall).
        Box(p, "Trim_Left",   0.565f, 1.07f,  0.005f, 0.07f, 2.14f, 0.01f, Oak, solid: false);
        Box(p, "Trim_Top",    1.015f, 2.135f, 0.005f, 0.97f, 0.07f, 0.01f, Oak, solid: false);

        // Coat hook with the jacket, on the wall beside the door.
        Box(p, "CoatHook",    0.3f, 1.7f,  0.025f,  0.03f, 0.03f, 0.05f, Steel, solid: false);
        Box(p, "Jacket",      0.3f, 1.35f, 0.07f,   0.4f,  0.65f, 0.1f,  Navy,  solid: false);

        // Thermostat and socket on the bathroom's outer wall, facing the bed (photo 1).
        Box(p, "Thermostat",  1.62f, 1.5f, BathLength + 0.005f,  0.08f, 0.08f, 0.01f, WhiteGloss, solid: false);
        Box(p, "BedSocket",   2.45f, 1.07f, BathLength + 0.005f,  0.15f, 0.08f, 0.01f, WhiteGloss, solid: false);

        // Cardboard box on the floor by the wardrobe, just past the corridor (photos 1 and 5).
        Box(p, "CardboardBox", 0.85f, 0.15f, BathLength + 0.2f,  0.4f, 0.3f, 0.3f, Cardboard);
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
        Box(p, "Tiles_Entry",   2.15f,  1.125f, 0.005f,             1.1f,  2.25f, 0.01f,     Tile, solid: false);
        Box(p, "Tiles_Back",    2.15f,  1.125f, backInner - 0.005f, 1.1f,  2.25f, 0.01f,     Tile, solid: false);
        Box(p, "Tiles_Front_A", 1.605f, 1.125f, BathDoorStart / 2f, 0.01f, 2.25f, BathDoorStart, Tile, solid: false);
        Box(p, "Tiles_Front_B", 1.605f, 1.125f, (BathDoorEnd + backInner) / 2f, 0.01f, 2.25f, backInner - BathDoorEnd, Tile, solid: false);

        // Sliding oak door, parked open beside the opening, toward the bed (photo 5).
        Box(p, "SlidingDoor", 1.475f, 1.05f, BathDoorEnd + 0.45f,  0.04f, 2.1f, 0.9f, Oak);
        // (The oak box rail the door slides on: see BuildPhotoDetails.)
        Cyl(p, "DoorPull",    1.452f, 1.0f,  BathDoorEnd + 0.08f,  0.06f, 0.005f, Steel, axis: 'x');

        // Shower in the far corner against the back wall: tray 1.0 x 1.0, glass on two sides (photo 2).
        float showerZ = backInner - 0.5f; // centre of the tray
        Box(p, "ShowerTray",   2.2f,  0.04f, showerZ,  1.0f, 0.08f, 1.0f, WhiteGloss);
        Glass(Box(p, "ShowerGlass_Front", 2.2f, 1.04f, showerZ - 0.5f,  1.0f, 1.9f, 0.01f, GlassMat));
        Glass(Box(p, "ShowerGlass_Side",  1.7f, 1.04f, showerZ,         0.01f, 1.9f, 1.0f, GlassMat));
        Box(p, "ShowerFrame_Front", 2.2f, 1.99f, showerZ - 0.5f,  1.0f, 0.03f, 0.03f, Steel, solid: false);
        Box(p, "ShowerFrame_Side",  1.7f, 1.99f, showerZ,         0.03f, 0.03f, 1.0f, Steel, solid: false);
        Box(p, "ShowerFrame_Post",  1.7f, 1.04f, showerZ - 0.5f,  0.03f, 1.9f, 0.03f, Steel, solid: false);
        Box(p, "ShowerRail",   2.675f, 1.3f,  showerZ,  0.02f, 1.0f, 0.02f, Steel, solid: false);
        Cyl(p, "ShowerHead",   2.62f,  1.85f, showerZ,  0.12f, 0.02f, Steel);

        // Wall-hung sink with mirror above, on the outer wall straight across from the door.
        Box(p, "Sink",         2.5f,  0.8f,  1.0f,   0.4f,  0.15f, 0.4f,  WhiteGloss);
        Cyl(p, "SinkPipe",     2.62f, 0.55f, 1.0f,   0.05f, 0.35f, Steel);
        Box(p, "SinkTap",      2.66f, 0.92f, 1.0f,   0.06f, 0.08f, 0.03f, Steel, solid: false);
        Box(p, "Mirror",       2.688f, 1.45f, 1.0f,  0.01f, 0.65f, 0.5f,  MirrorMat, solid: false); // memory spot

        // Toilet against the entry wall, towel shelf above it (photo 3).
        Box(p, "ToiletTank",   2.2f, 0.6f,  0.1f,    0.36f, 0.4f,  0.18f, WhiteGloss);
        Box(p, "ToiletBowl",   2.2f, 0.2f,  0.4f,    0.36f, 0.4f,  0.5f,  WhiteGloss);
        Box(p, "TowelShelf",   2.2f, 1.65f, 0.13f,   0.5f,  0.02f, 0.25f, WhiteGloss);
        Box(p, "Towels",       2.2f, 1.71f, 0.13f,   0.35f, 0.1f,  0.2f,  Bedding, solid: false);
    }

    // ======================================================================
    // Kitchen: X 0-0.6, Z 1.0-2.8. Sink at the entry end, hob under the hood.
    // ======================================================================
    static void BuildKitchen(Transform p)
    {
        // Base cabinets + black granite top (overhangs 2 cm).
        Box(p, "BaseCabinets", 0.3f,  0.44f, 1.9f,   0.6f,  0.88f, 1.8f, Oak);
        Box(p, "Countertop",   0.31f, 0.9f,  1.9f,   0.62f, 0.04f, 1.8f, Granite);
        for (int i = 0; i < 3; i++) // drawer handles
            Box(p, "BaseHandle_" + (i + 1), 0.605f, 0.8f, 1.3f + i * 0.6f, 0.01f, 0.015f, 0.15f, Black, solid: false);

        // Oak backsplash between counter and upper cabinets.
        Box(p, "Backsplash",   0.01f, 1.21f, 1.9f,   0.02f, 0.58f, 1.8f, Oak, solid: false);

        // Sink + tap (entry end), induction hob (wardrobe end).
        Box(p, "Sink",         0.33f, 0.922f, 1.4f,  0.38f, 0.005f, 0.4f, Steel, solid: false);
        Box(p, "Tap",          0.05f, 0.99f,  1.4f,  0.03f, 0.15f,  0.03f, Steel, solid: false);
        Box(p, "TapSpout",     0.1f,  1.055f, 1.4f,  0.1f,  0.02f,  0.02f, Steel, solid: false);
        Box(p, "Hob",          0.3f,  0.922f, 2.45f, 0.5f,  0.005f, 0.5f,  Black, solid: false);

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
        Box(p, "BlueCloth",    0.38f, 0.922f, 1.78f, 0.4f,  0.004f, 0.3f,  BlueCloth, solid: false);
        Box(p, "DishRack",     0.38f, 1.0f,   1.78f, 0.3f,  0.15f,  0.25f, WhiteGloss, solid: false);
        Cyl(p, "Kettle",       0.1f,  1.03f,  2.0f,  0.16f, 0.22f, Black);
        Cyl(p, "PaperTowel",   0.1f,  1.045f, 2.13f, 0.12f, 0.25f, WhiteGloss);
        Cyl(p, "SteelPot",     0.3f,  0.98f,  2.33f, 0.18f, 0.12f, Steel);
        Cyl(p, "RedPot",       0.3f,  0.99f,  2.58f, 0.2f,  0.13f, RedPaint, solid: true); // memory object
        Cyl(p, "RedPotLid",    0.3f,  1.06f,  2.58f, 0.2f,  0.01f, Black);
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
        Cyl(p, "Bin",          0.2f, 0.175f, 5.35f,  0.25f, 0.35f, Grey, solid: true);

        // Chair facing the desk, pink blanket over the back (photo 4).
        Box(p, "ChairSeat",    0.8f, 0.45f, 4.5f,  0.42f, 0.03f, 0.42f, Oak);
        Box(p, "ChairBack",    1.0f, 0.72f, 4.5f,  0.03f, 0.3f,  0.4f,  Oak);
        float[] legX = { 0.61f, 0.99f }, legZ = { 4.31f, 4.69f };
        foreach (float lx in legX)
            foreach (float lz in legZ)
                Box(p, "ChairLeg", lx, 0.22f, lz, 0.02f, 0.44f, 0.02f, Black, solid: false);
        Box(p, "PinkBlanket",  1.02f, 0.68f, 4.5f,  0.07f, 0.5f, 0.46f, Pink, solid: false);
    }

    // ======================================================================
    // Bed: X 1.725-2.675, head against the bathroom wall (Z = BedStart), foot near the window
    // ======================================================================
    static void BuildBed(Transform p)
    {
        float mid = BedStart + BedLength / 2f;
        Box(p, "BedBase",      2.2f, 0.175f, mid,  0.95f, 0.35f, BedLength, Oak);   // with drawers
        Box(p, "DrawerGap",    1.724f, 0.175f, mid, 0.002f, 0.3f, 0.006f, Black, solid: false);
        Box(p, "DrawerHandle_1", 1.72f, 0.25f, BedStart + 0.55f, 0.015f, 0.015f, 0.15f, Black, solid: false);
        Box(p, "DrawerHandle_2", 1.72f, 0.25f, BedStart + 1.5f,  0.015f, 0.015f, 0.15f, Black, solid: false);
        Box(p, "Mattress",     2.2f, 0.45f, mid,               0.9f, 0.2f, 2.0f,  Bedding); // memory object
        Box(p, "Pillow",       2.2f, 0.6f,  BedStart + 0.25f,  0.6f, 0.1f, 0.35f, Bedding, solid: false);

        // Oak panel on the wall along the bed, up to the window wall (photo 1).
        float panelLen = 5.5f - BedStart;
        Box(p, "WallPanel",    2.69f, 0.5f, BedStart + panelLen / 2f,  0.02f, 1.0f, panelLen, Oak, solid: false);

        // Small open oak cubby on the wall above the bed head (photo 5).
        float cz = BedStart + 0.2f;
        Box(p, "Cubby_Back",   2.69f, 1.75f, cz,          0.02f, 0.3f,  0.3f,  Oak, solid: false);
        Box(p, "Cubby_Top",    2.55f, 1.89f, cz,          0.3f,  0.02f, 0.3f,  Oak, solid: false);
        Box(p, "Cubby_Bottom", 2.55f, 1.61f, cz,          0.3f,  0.02f, 0.3f,  Oak, solid: false);
        Box(p, "Cubby_Side1",  2.55f, 1.75f, cz - 0.14f,  0.3f,  0.3f,  0.02f, Oak, solid: false);
        Box(p, "Cubby_Side2",  2.55f, 1.75f, cz + 0.14f,  0.3f,  0.3f,  0.02f, Oak, solid: false);

        // Suitcase standing in the snug gap between the bed foot and the window wall.
        Box(p, "Suitcase",     2.2f,  0.325f, (BedEnd + 5.5f) / 2f,  0.42f, 0.65f, 0.25f, Black); // memory object
        // Bags on the floor beside the bed, near the window (photo 5); flip-flops by the bed.
        Box(p, "Backpack",     1.55f, 0.225f, 4.95f,  0.2f,  0.45f, 0.3f,  Black);
        Box(p, "FlipFlop_L",   1.55f, 0.01f,  BedStart + 0.5f,   0.1f, 0.02f, 0.26f, Brown, solid: false);
        Box(p, "FlipFlop_R",   1.66f, 0.01f,  BedStart + 0.53f,  0.1f, 0.02f, 0.26f, Brown, solid: false);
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
        Box(p, "Sill",         1.35f, 0.9f,  5.45f,  2.2f,  0.03f, 0.12f, WhiteGloss);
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
        AddLight(p, "Bathroom_Light",  LightType.Point, 2.15f, 2.1f, BathLength / 2f, warmWhite, 0.9f, 3f);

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
        Box(p, "Headboard",      2.2f, 0.65f,  BathLength + 0.015f,  0.95f, 0.6f,  0.03f, Oak, solid: false);
        Box(p, "Headboard_Edge", 2.2f, 0.955f, BathLength + 0.015f,  0.95f, 0.02f, 0.035f, Grey, solid: false);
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
        Garment(p, "Tee_Black",    2.85f, 2.08f, 0.50f, 0.50f, 0.03f, blackTee);
        Garment(p, "Top_Gingham",  2.78f, 1.92f, 0.72f, 0.60f, 0.05f, gingham);
        Garment(p, "Tee_Brown",    2.72f, 1.76f, 0.52f, 0.62f, 0.07f, brownTee);
        Garment(p, "Dress_Floral", 2.68f, 1.56f, 0.95f, 0.38f, 0.09f, floral);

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
