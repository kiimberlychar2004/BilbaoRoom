// OutsideView.cs
// Editor-only helper: adds the menu item  Bilbao > Build Window View
// (also run at the end of Build Block-out).
//
// What I saw from my window on level 3 (floors 0-4) at Avenida Gabriel Aresti 40, as simple 3D shapes,
// instead of the flat photo that was there. Looking out (+Z), from near to far:
//   - a stone ledge outside the window (where I took my nail photos),
//   - three floors down: micampus's lawn strip with slim conifers, the low brick wall + dark mesh fence,
//     the pavement,
//   - parked cars, a white van and the row of green / yellow / blue rubbish containers on my side;
//     parked cars and big dark-grey round-lid containers on the park side,
//   - the street (Gabriel Aresti) with its dashed middle line and yellow kerb line,
//   - the tall curved street lamps with bell-shaped heads, both sides of the road,
//   - the park across the road: lawn, pinkish paving, benches, big round trees,
//   - the blue-grey tower with tiled balconies at the park corner, the orange-brick blocks down the
//     street on my side (seen looking left), green wooded hills behind.
// Everything uses the Bilbao/Outdoor shader (soft fixed sunlight + distance haze, no baking), and is
// merged into one mesh per colour, so it's only ~20 draw calls - fine on phones.
// Running it again replaces the old view. It lives under its own "Outside" object, not the Room.

using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class OutsideView
{
    const string MatFolder  = "Assets/Materials/Outside";
    const string MeshFolder = "Assets/Models/Generated";
    const float Ground = -9.6f;   // the street, 3 floors (+ a raised ground floor) below my room's floor
    const float Downhill = 0.14f; // the street slopes down to the left (-X): 14 cm per metre

    // Shapes collected per material, then merged.
    static Dictionary<string, List<CombineInstance>> parts;
    static Mesh cube, cylinder, sphere;
    static Vector3 sunDir;
    static float slopeCentre;
    static Color sunColour;

    [MenuItem("Bilbao/Build Window View")]
    public static void RunFromMenu()
    {
        Build();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        Debug.Log("Built the street view outside the window.");
    }

    public static void Build()
    {
        GameObject glass = GameObject.Find("Glass");
        if (glass == null) { Debug.LogWarning("No window glass found: build the room first."); return; }
        Bounds win = glass.GetComponent<Renderer>().bounds;
        float wallZ = win.max.z + 0.05f;          // outside face of the window wall
        float cx = win.center.x;                  // middle of my window
        slopeCentre = cx;

        GameObject old = GameObject.Find("Outside");
        if (old != null) Undo.DestroyObjectImmediate(old);
        GameObject view = GameObject.Find("View_Placeholder");   // the old flat photo
        if (view != null) { Undo.RecordObject(view, "Build Window View"); view.SetActive(false); }

        Light sun = RenderSettings.sun;
        sunDir = sun != null ? sun.transform.forward : new Vector3(-0.2f, -0.47f, -0.86f);
        sunColour = sun != null ? sun.color * Mathf.Min(1.3f, sun.intensity * 0.35f) : new Color(1f, 0.8f, 0.6f);

        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        parts = new Dictionary<string, List<CombineInstance>>();
        footprints.Clear();
        Random.InitState(40);   // same "random" layout every time

        float G = Ground;
        // ---- Stone ledge outside the window ----
        Box("Ledge", new Vector3(cx, win.min.y - 0.04f, wallZ + 0.12f), new Vector3(win.size.x + 0.3f, 0.08f, 0.26f));

        // ---- Ground: one big lawn, then the hard surfaces on top of it ----
        Box("Grass", new Vector3(cx, G - 0.05f, 150f), new Vector3(1000f, 0.1f, 900f));   // reaches past the view's edges
        // The street runs straight from the far right to the bend just past Caser (xb), then turns away
        // to the south-west (BendSouth). Everything along the street stops at xb; the bend carries it on.
        // My room is close to both ends: the bend (just past Caser) on the left, and the blue-grey tower
        // + the crossroads with Jesus Galindez Etorbidea on the right.
        xb = cx - 40f;
        xr = cx + 42f;
        float roadMid = (xb + cx + 200f) / 2f, roadLen = cx + 200f - xb;
        Box("Pavement", new Vector3(roadMid, G + 0.06f, wallZ + 4.4f), new Vector3(roadLen, 0.12f, 2.0f));
        Box("Asphalt",  new Vector3(roadMid, G + 0.01f, wallZ + 10.0f), new Vector3(roadLen, 0.02f, 9.2f));
        Box("Pavement", new Vector3(roadMid, G + 0.06f, wallZ + 15.9f), new Vector3(roadLen, 0.12f, 2.6f));
        for (float x = xb + 2f; x < cx + 120f; x += 6f)                                         // dashed middle line
            Box("Paint", new Vector3(x, G + 0.025f, wallZ + 10.2f), new Vector3(3f, 0.01f, 0.12f));
        Box("Paint", new Vector3(roadMid, G + 0.025f, wallZ + 6.6f), new Vector3(roadLen, 0.01f, 0.1f)); // parking lane line
        for (float x = xb + 1f; x < cx + 120f; x += 2f)                                         // yellow kerb line, park side
            Box("PaintYellow", new Vector3(x, G + 0.025f, wallZ + 14.45f), new Vector3(1f, 0.01f, 0.1f));

        // ---- Below my window (Street View of micampus): a strip of lawn with a few slim conifers and one
        //      bigger one, then along the pavement a low red-brick wall with a dark mesh fence on top ----
        for (float x = cx - 38f; x < cx + 40f; x += Random.Range(5f, 8f))
            Blob("Conifer", new Vector3(x, G + 1.1f, wallZ + 1.7f), new Vector3(0.8f, 2.4f, 0.8f));
        Blob("Conifer", new Vector3(cx + 4.5f, G + 2.8f, wallZ + 1.6f), new Vector3(2.8f, 5.8f, 2.8f));
        Blob("Hedge",   new Vector3(cx - 2.0f, G + 0.5f, wallZ + 2.6f), new Vector3(2.2f, 1.0f, 1.0f));
        Box("Brick", new Vector3(cx, G + 0.22f, wallZ + 3.3f), new Vector3(90f, 0.45f, 0.28f));
        Box("Stone", new Vector3(cx, G + 0.47f, wallZ + 3.3f), new Vector3(90f, 0.05f, 0.32f));
        for (float x = cx - 45f; x < cx + 45f; x += 2.5f)
            Box("Metal", new Vector3(x, G + 1.1f, wallZ + 3.3f), new Vector3(0.05f, 1.3f, 0.05f));
        Box("Metal",     new Vector3(cx, G + 1.74f, wallZ + 3.3f), new Vector3(90f, 0.04f, 0.04f));
        Box("FenceMesh", new Vector3(cx, G + 1.1f,  wallZ + 3.3f), new Vector3(90f, 1.25f, 0.01f));

        // ---- Parked cars along my side, the van, the rubbish containers ----
        string[] carColours = { "CarWhite", "CarSilver", "CarGrey", "CarBlue", "CarWhite", "CarRed", "CarSilver", "CarDark" };
        float carZ = wallZ + 6.5f + 1.0f;
        int c = 0;
        for (float x = xb + 4f; x < xr - 10f; x += Random.Range(4.7f, 5.6f))
        {
            if (x > cx + 2f && x < cx + 10f) continue;                         // the containers go here
            if (c == 3) Van(new Vector3(x + 0.4f, G, carZ));
            else Car(new Vector3(x, G, carZ), carColours[c % carColours.Length]);
            c++;
        }
        string[] bins = { "BinGreen", "BinGreen", "BinYellow", "BinBlue", "BinGreen" };
        for (int i = 0; i < bins.Length; i++)
        {
            Vector3 p = new Vector3(cx + 3f + i * 1.45f, G, carZ);
            Box(bins[i], p + Vector3.up * 0.7f, new Vector3(1.3f, 1.4f, 1.05f));
            Box(bins[i], p + new Vector3(0f, 1.45f, 0f), new Vector3(1.35f, 0.1f, 1.1f));   // lid
        }
        // the park side: parked cars too, and the big dark-grey containers with round lids
        float farZ = wallZ + 13.5f;
        c = 2;
        for (float x = xb + 4f; x < xr - 10f; x += Random.Range(4.8f, 5.8f))
        {
            if (x > cx - 9f && x < cx - 1f) continue;
            Car(new Vector3(x, G, farZ), carColours[c++ % carColours.Length]);
        }
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = new Vector3(cx - 8f + i * 1.7f, G, farZ);
            Box("BinDark", p + Vector3.up * 0.7f, new Vector3(1.5f, 1.4f, 1.2f));
            Add("BinDark", cylinder, Matrix4x4.TRS(p + Vector3.up * 1.4f, Quaternion.Euler(0f, 0f, 90f), new Vector3(1.2f, 0.75f, 1.2f)));
        }

        // ---- Curved street lamps, both sides ----
        for (float x = xb + 4f; x < xr - 8f; x += 16f)
        {
            Lamp(new Vector3(x + 6f, G, wallZ + 5.0f), Vector3.forward);    // my side, arching over the road
            Lamp(new Vector3(x, G, wallZ + 16.8f), Vector3.back);           // park side
        }

        float park = wallZ + 17.2f;   // where the park starts, across the road
        // ---- Buildings ----
        // Across the road, just to my right, at the corner beside the park: the tall blue-grey tower with
        // tiled balconies (close by, not down the street), and a second one behind it.
        // (its front right at the park-side pavement, beside the crossroads to the right)
        Building("BlueTower", new Vector3(xr - 17f, G, park + 7.5f), new Vector3(15f, 40f, 15f));
        Building("BlueTower", new Vector3(xr - 17f, G, park + 30f),  new Vector3(15f, 36f, 15f));
        // Poteneko parkea is deep (~100 m, map). Behind it: the school with its green artificial-turf
        // pitch, and the orange-roofed brick blocks of Txurdinaga, mostly hidden by the park's trees.
        Box("Turf", new Vector3(cx + 14f, G + 0.03f, park + 88f), new Vector3(34f, 0.06f, 24f));
        Building("CreamBlock", new Vector3(cx + 14f, G, park + 112f), new Vector3(40f, 12f, 14f));
        Building("BrownBlock", new Vector3(cx - 34f, G, park + 108f), new Vector3(30f, 18f, 16f));
        Building("BrownBlock", new Vector3(cx - 4f,  G, park + 135f), new Vector3(34f, 21f, 16f));
        Building("BrownBlock", new Vector3(cx + 48f, G, park + 120f), new Vector3(24f, 24f, 20f));
        // Down the street on my side (only seen looking left along it): the orange-brick block with
        // balconies, and at the far end the tall orange tower.
        // (their fronts line up with my building's, so they stand behind the pavement, not on the road)
        // ---- The park across the road ----
        ParkDetails(cx, park);
        Vector2[] trees = {
            new Vector2(-30, 4), new Vector2(-21, 9), new Vector2(-12, 5), new Vector2(-4, 12), new Vector2(4, 6),
            new Vector2(12, 14), new Vector2(19, 5), new Vector2(27, 10), new Vector2(36, 6), new Vector2(-26, 22),
            new Vector2(-8, 26), new Vector2(8, 30), new Vector2(24, 24), new Vector2(40, 20), new Vector2(-40, 14),
            new Vector2(0, 40), new Vector2(-18, 38), new Vector2(18, 44), new Vector2(34, 36), new Vector2(-34, 34) };
        foreach (Vector2 t in trees)
        {
            // (spread over the whole depth of the park, ~90 m)
            Vector3 foot = new Vector3(cx + t.x + Random.Range(-1f, 1f), G, park + t.y * 2.1f + Random.Range(-2f, 2f));
            bool onPitch = foot.x > cx - 5f && foot.x < cx + 33f && foot.z > park + 74f && foot.z < park + 102f;
            bool onRoad = foot.x > xr - 8f;                                                  // the cross street
            if (!InBuilding(foot, 4f) && !onPitch && !onRoad) Tree(foot, Random.Range(0.85f, 1.35f));   // not through towers / on the pitch
        }

        // Far away and low: they just peek over the park's trees, faded into the haze.
        // (Smooth, gently bumpy domes, all within the camera's 500 m view distance.)
        Blob("Hill", new Vector3(cx - 140f, G - 20f, 400f), new Vector3(420f, 100f, 180f), smooth: true);
        Blob("Hill", new Vector3(cx + 150f, G - 25f, 420f), new Vector3(460f, 115f, 180f), smooth: true);
        Blob("Hill", new Vector3(cx + 10f,  G - 30f, 440f), new Vector3(380f, 90f, 160f), smooth: true);

        WindowGlass(glass);
        DuskSky();

        BothEnds(cx, wallZ, park);
        Merge();
    }

    // Looking left and right along the street, so the view doesn't stop in empty grass.
    //   Right (uphill): ~45 m along, the crossroads with zebra crossings and traffic lights; beyond it a
    //   grey sports hall, a cream block of flats with balconies, a red-brick tower, and the steep wooded
    //   hill rising right behind them (Street View towards the right).
    //   Left (downhill): street trees along the park side, the park running on, brick blocks on both
    //   sides, more of the city in the haze, and hills closing the valley.
    static void BothEnds(float cx, float wallZ, float park)
    {
        float G = Ground;
        // ---- the crossroads ----
        Box("Asphalt", new Vector3(xr, G + 0.012f, wallZ + 20f), new Vector3(9f, 0.02f, 120f));
        Box("Pavement", new Vector3(xr - 5.8f, G + 0.06f, wallZ + 40f), new Vector3(2.6f, 0.12f, 50f));
        Box("Pavement", new Vector3(xr + 5.8f, G + 0.06f, wallZ + 20f), new Vector3(2.6f, 0.12f, 120f));
        for (int i = 0; i < 8; i++)                                                // zebra crossing over my street
            Box("Paint", new Vector3(xr - 6.8f, G + 0.03f, wallZ + 6.2f + i * 1.1f), new Vector3(3f, 0.01f, 0.5f));
        for (int i = 0; i < 7; i++)                                                // and over the cross street
            Box("Paint", new Vector3(xr - 3.6f + i * 1.1f, G + 0.03f, wallZ + 18.5f), new Vector3(0.5f, 0.01f, 3f));
        TrafficLight(new Vector3(xr - 6.5f, G, wallZ + 4.6f), Vector3.forward);
        TrafficLight(new Vector3(xr + 6.5f, G, wallZ + 15.6f), Vector3.back);
        for (int i = 0; i < 10; i++)                                               // the short bollards at the corner
            Rod("Metal", new Vector3(xr - 7.2f - i * 1.2f, G, wallZ + 15f), new Vector3(xr - 7.2f - i * 1.2f, G + 0.8f, wallZ + 15f), 0.16f);

        // ---- beyond the crossroads (uphill, right) ----
        Building("Hall",       new Vector3(xr + 30f, G, wallZ + 26f), new Vector3(34f, 8f, 22f));
        Building("CreamBlock", new Vector3(xr + 26f, G, wallZ - 6f),  new Vector3(30f, 14f, 16f));
        Building("Tower",      new Vector3(xr + 72f, G, wallZ + 48f), new Vector3(14f, 34f, 14f));
        Building("CreamBlock", new Vector3(xr + 70f, G, wallZ + 8f),  new Vector3(22f, 18f, 18f));
        for (int i = 0; i < 6; i++)
            Tree(new Vector3(xr + 12f + i * 9f, G, wallZ + 17.8f + Random.Range(-0.5f, 0.5f)), Random.Range(0.75f, 1f));
        // the steep wooded hill right behind (sits on the sloping ground, so it leans with the street)
        Blob("Forest", new Vector3(xr + 190f, G + 10f, wallZ + 60f), new Vector3(240f, 150f, 320f), smooth: true, leafy: true);
        Blob("Forest", new Vector3(xr + 140f, G + 5f, wallZ + 190f), new Vector3(220f, 120f, 200f), smooth: true, leafy: true);

        // ---- down the street (left) ----
        for (float x = xb + 4f; x < xr - 8f; x += Random.Range(8f, 11f))         // street trees on the park side
        {
            Vector3 foot = new Vector3(x, G, wallZ + 17.8f);
            if (!InBuilding(foot, 3f)) Tree(foot, Random.Range(0.8f, 1.05f));
        }
        for (float x = xb + 2f; x < cx - 40f; x += 16f)                            // lamps carry on
        {
            Lamp(new Vector3(x + 6f, G, wallZ + 5.0f), Vector3.forward);
            Lamp(new Vector3(x, G, wallZ + 16.8f), Vector3.back);
        }
        for (float x = xb + 3f; x < cx - 36f; x += Random.Range(4.8f, 6f))       // parked cars carry on, both sides
        {
            Car(new Vector3(x, G, wallZ + 7.5f), Random.value < 0.5f ? "CarSilver" : "CarWhite");
            if (Random.value < 0.8f) Car(new Vector3(x + 1.5f, G, wallZ + 13.5f), Random.value < 0.5f ? "CarGrey" : "CarDark");
        }
        // the park ends on the left at the big orange-brick block (Street View, 39 Gabriel Aresti)
        ParkEndBlock(xb + 10f, park);
        // past Caser the street bends away to the south-west, with the city along it
        BendSouth(wallZ, park);
        // the mountain at the end of the street (my dusk photo looking down Gabriel Aresti): a big rounded,
        // wooded one, straight on past the bend, rising well above the street; misty cloud drifting about.
        Vector3 streetOn = new Vector3(-Mathf.Cos(BendAngle * Mathf.Deg2Rad), 0f, Mathf.Sin(BendAngle * Mathf.Deg2Rad));
        Vector3 peak = new Vector3(xb, 0f, wallZ + 10f) + streetOn * 360f;
        Blob("Hill",  new Vector3(peak.x, G - 80f, peak.z + 30f), new Vector3(300f, 270f, 220f), smooth: true);
        Blob("Cloud", new Vector3(cx - 220f, G + 60f, wallZ + 300f), new Vector3(240f, 26f, 120f), smooth: true, leafy: true);
        Blob("Cloud", new Vector3(cx - 150f, G + 85f, wallZ + 360f), new Vector3(180f, 20f, 90f), smooth: true, leafy: true);
        Blob("Cloud", new Vector3(cx + 60f,  G + 95f, wallZ + 400f), new Vector3(260f, 24f, 110f), smooth: true, leafy: true);
        Blob("Cloud", new Vector3(cx + 200f, G + 75f, wallZ + 260f), new Vector3(200f, 22f, 120f), smooth: true, leafy: true);
        Blob("Cloud", new Vector3(cx - 40f,  G + 130f, wallZ + 330f), new Vector3(300f, 18f, 140f), smooth: true, leafy: true);
        // more of the city further off, fading into the haze (behind my side, and far beyond the park)
        for (int i = 0; i < 9; i++)
            Building(i % 2 == 0 ? "CreamBlock" : "BrownBlock",
                     new Vector3(cx - 120f - i * 30f, G, i % 2 == 0 ? wallZ - Random.Range(25f, 70f) : park + Random.Range(150f, 220f)),
                     new Vector3(Random.Range(18f, 30f), Random.Range(16f, 40f), Random.Range(14f, 24f)));
        // hills closing the valley on the left
        Blob("Hill", new Vector3(cx - 380f, G - 10f, wallZ + 60f),  new Vector3(260f, 160f, 420f), smooth: true);
        Blob("Hill", new Vector3(cx - 300f, G - 20f, wallZ + 330f), new Vector3(360f, 150f, 200f), smooth: true);
    }

    // ------------------------------------------------------------------ inside Poteneko parkea
    // From Street View straight across from micampus: grey paths (one in from the street, one across,
    // one on a slant), a raised lawn on the right held up by a low red-brick wall with metal vent grilles
    // (a car park underneath), pinkish brick paving at the corner by the tower, thin teal park lamps,
    // benches along the paths and black litter bins.
    static void ParkDetails(float cx, float park)
    {
        float G = Ground;
        // paths
        Box("ParkPath", new Vector3(cx - 6f,  G + 0.03f, park + 20f), new Vector3(3.2f, 0.04f, 40f));   // in from the street
        Box("ParkPath", new Vector3((xb + 17f + xr - 7f) / 2f, G + 0.03f, park + 40f), new Vector3(xr - 7f - xb - 17f, 0.04f, 3f));   // across
        Box("ParkPath", new Vector3(cx - 16f, G + 0.03f, park + 62f), new Vector3(3f, 0.04f, 44f));
        Add("ParkPath", cube, Matrix4x4.TRS(new Vector3(cx - 12f, G + 0.03f, park + 24f), Quaternion.Euler(0f, -38f, 0f), new Vector3(2.6f, 0.04f, 30f)));
        Box("Paving", new Vector3(cx + 14f, G + 0.025f, park + 1.5f), new Vector3(16f, 0.04f, 3f));    // pink paving by the corner
        Box("Paving", new Vector3(cx - 6f, G + 0.025f, park + 0.8f), new Vector3(7f, 0.04f, 1.6f));     // and at the way in

        // the raised lawn with its brick wall
        float rx0 = cx + 2f, rx1 = xr - 26f, rz0 = park + 3f, rz1 = park + 30f;   // right of the way in, up to the tower
        Box("Grass", new Vector3((rx0 + rx1) / 2f, G + 0.45f, (rz0 + rz1) / 2f), new Vector3(rx1 - rx0, 0.9f, rz1 - rz0));
        Box("Brick", new Vector3((rx0 + rx1) / 2f, G + 0.46f, rz0 - 0.15f), new Vector3(rx1 - rx0 + 0.3f, 0.92f, 0.3f));
        Box("Brick", new Vector3(rx0 - 0.15f, G + 0.46f, (rz0 + rz1) / 2f), new Vector3(0.3f, 0.92f, rz1 - rz0));
        Box("Stone", new Vector3((rx0 + rx1) / 2f, G + 0.94f, rz0 - 0.15f), new Vector3(rx1 - rx0 + 0.35f, 0.05f, 0.36f));
        for (int i = 0; i < 3; i++)                                                                        // vent grilles
            Box("Metal", new Vector3(rx0 + 2.5f + i * 4.8f, G + 0.42f, rz0 - 0.31f), new Vector3(2.4f, 0.42f, 0.03f));

        // thin teal park lamps with small round heads, along the paths
        Vector2[] lamps = { new Vector2(-8.5f, 6), new Vector2(-8.5f, 22), new Vector2(-3, 37.5f), new Vector2(14, 37.5f),
                            new Vector2(30, 42.5f), new Vector2(-14, 42.5f), new Vector2(-18.5f, 58), new Vector2(5, 1.5f) };
        foreach (Vector2 l in lamps)
        {
            Vector3 foot = new Vector3(cx + l.x, G, park + l.y);
            Rod("ParkLamp", foot, foot + Vector3.up * 4f, 0.1f);
            Add("ParkLamp",  cylinder, Matrix4x4.TRS(foot + Vector3.up * 4.05f, Quaternion.identity, new Vector3(0.42f, 0.03f, 0.42f)));
            Add("LampGlass", cylinder, Matrix4x4.TRS(foot + Vector3.up * 3.93f, Quaternion.identity, new Vector3(0.3f, 0.09f, 0.3f)));
        }

        // benches beside the paths (seat, backrest, legs), and black bins on posts next to some
        Bench(new Vector3(cx - 9f,  G, park + 14f), 90f);
        Bench(new Vector3(cx - 9f,  G, park + 28f), 90f);
        for (float x = xb + 20f; x < xr - 10f; x += 9f)
            Bench(new Vector3(x, G, park + 42.2f), 180f);
        Bench(new Vector3(cx - 13.5f, G, park + 52f), -90f);
        Bench(new Vector3(cx - 13.5f, G, park + 66f), -90f);
        foreach (Vector2 b in new[] { new Vector2(-8.6f, 17), new Vector2(-12, 42.4f), new Vector2(15, 42.4f), new Vector2(-4, 1.2f) })
        {
            Vector3 foot = new Vector3(cx + b.x, G, park + b.y);
            Rod("Metal", foot, foot + Vector3.up * 0.9f, 0.06f);
            Add("BinDark", cylinder, Matrix4x4.TRS(foot + new Vector3(0f, 0.75f, 0.2f), Quaternion.identity, new Vector3(0.4f, 0.3f, 0.4f)));
        }
    }

    // A big Himalayan cedar like the one on my side of the street: a tall trunk with wide, flat, drooping
    // layers of dark blue-green branches, getting narrower up to a nodding tip.
    static void Cedar(Vector3 foot, float h)
    {
        Rod("Trunk", foot, foot + Vector3.up * (h * 0.85f), 0.6f);
        const int tiers = 7;
        for (int k = 0; k < tiers; k++)
        {
            float f = k / (float)(tiers - 1);                      // 0 bottom .. 1 top
            float w = Mathf.Lerp(9f, 2.2f, f);
            Vector3 c = foot + Vector3.up * Mathf.Lerp(3f, h - 1.2f, f) + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
            Blob("Cedar", c, new Vector3(w, Mathf.Lerp(1.6f, 1.2f, f), w * Random.Range(0.8f, 1f)), leafy: true);
            // the layer's edges hang down a little
            Blob("Cedar", c + new Vector3(w * 0.35f, -0.6f, 0f), new Vector3(w * 0.45f, 1.1f, w * 0.5f), leafy: true);
        }
        Blob("Cedar", foot + new Vector3(0.6f, h - 0.2f, 0f), new Vector3(1f, 1.8f, 1f), leafy: true);   // nodding tip
    }

    // The dusk sky from my photo: blue overhead, a pink-peach glow low down toward the sunset.
    // Becomes the scene's skybox, so the room's baked light picks up its colours (re-bake to see that).
    static void DuskSky()
    {
        string path = MatFolder + "/DuskSky.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Bilbao/DuskSky");
            if (sh == null) return;
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetVector("_SunDir", sunDir);
        EditorUtility.SetDirty(m);
        RenderSettings.skybox = m;
        DynamicGI.UpdateEnvironment();
    }

    // A park bench: dark wooden seat and backrest on metal legs. yaw turns it (0 = facing -Z, the road).
    static void Bench(Vector3 foot, float yaw)
    {
        Quaternion r = Quaternion.Euler(0f, yaw, 0f);
        Add("Wood",  cube, Matrix4x4.TRS(foot + r * new Vector3(0f, 0.45f, 0f),     r, new Vector3(1.8f, 0.06f, 0.45f)));
        Add("Wood",  cube, Matrix4x4.TRS(foot + r * new Vector3(0f, 0.78f, 0.22f),  r, new Vector3(1.8f, 0.4f, 0.05f)));
        foreach (float lx in new[] { -0.75f, 0.75f })
            Add("Metal", cube, Matrix4x4.TRS(foot + r * new Vector3(lx, 0.22f, 0.05f), r, new Vector3(0.06f, 0.45f, 0.45f)));
    }

    // ------------------------------------------------------------------ the bend to the south-west
    static float xb;   // where the street starts to bend (just past Caser Residencial)
    static float xr;   // the middle of the cross street at the crossroads on the right
    const float BendAngle = 18f;   // a gentle swing to the south-west (map); my side's buildings still hide most of it

    // The street after the bend: built as if it ran straight on to the left, then everything in it is
    // turned BendAngle around the bend point, so it swings away from my side (map).
    static void BendSouth(float wallZ, float park)
    {
        float G = Ground;
        var mark = new Dictionary<string, int>();
        foreach (var kv in parts) mark[kv.Key] = kv.Value.Count;

        float x0 = xb - 170f, mid = (x0 + xb) / 2f, len = xb - x0 + 3f;   // (3 m overlap hides the joint)
        Box("Asphalt",  new Vector3(mid + 1.5f, G + 0.011f, wallZ + 10.0f), new Vector3(len, 0.02f, 9.2f));
        Box("Pavement", new Vector3(mid + 1.5f, G + 0.061f, wallZ + 4.4f),  new Vector3(len, 0.12f, 2.0f));
        Box("Pavement", new Vector3(mid + 1.5f, G + 0.061f, wallZ + 15.9f), new Vector3(len, 0.12f, 2.6f));
        Box("Paint",    new Vector3(mid + 1.5f, G + 0.026f, wallZ + 6.6f),  new Vector3(len, 0.01f, 0.1f));
        for (float x = x0; x < xb - 2f; x += 6f) Box("Paint", new Vector3(x, G + 0.026f, wallZ + 10.2f), new Vector3(3f, 0.01f, 0.12f));
        for (float x = x0; x < xb - 1f; x += 2f) Box("PaintYellow", new Vector3(x, G + 0.026f, wallZ + 14.45f), new Vector3(1f, 0.01f, 0.1f));
        string[] cars = { "CarSilver", "CarWhite", "CarGrey", "CarRed", "CarDark", "CarBlue" };
        for (float x = x0 + 4f; x < xb - 3f; x += Random.Range(4.8f, 6f))
        {
            Car(new Vector3(x, G, wallZ + 7.5f), cars[Random.Range(0, cars.Length)]);
            if (Random.value < 0.8f) Car(new Vector3(x + 1.5f, G, wallZ + 13.5f), cars[Random.Range(0, cars.Length)]);
        }
        for (float x = x0 + 6f; x < xb - 4f; x += 16f)
        {
            Lamp(new Vector3(x + 6f, G, wallZ + 5.0f), Vector3.forward);
            Lamp(new Vector3(x, G, wallZ + 16.8f), Vector3.back);
        }
        for (float x = x0 + 5f; x < xb - 6f; x += Random.Range(8f, 12f))
            Tree(new Vector3(x, G, wallZ + 17.8f), Random.Range(0.8f, 1.05f));
        // buildings lining it: my side (fronts along the pavement) and the far side
        Building("CreamBlock", new Vector3(xb - 24f,  G, wallZ - 9f),  new Vector3(26f, 18f, 18f));
        Building("Tower",      new Vector3(xb - 52f,  G, wallZ - 8f),  new Vector3(16f, 46f, 16f));   // the tall orange tower
        Building("BrownBlock", new Vector3(xb - 92f,  G, wallZ - 9f),  new Vector3(30f, 22f, 18f));
        Building("CreamBlock", new Vector3(xb - 135f, G, wallZ - 10f), new Vector3(28f, 26f, 20f));
        Building("WhiteTower", new Vector3(xb - 70f,  G, park + 14f),  new Vector3(15f, 44f, 15f));
        Building("Tower",      new Vector3(xb - 40f,  G, park + 40f),  new Vector3(14f, 34f, 14f));
        Building("WhiteTower", new Vector3(xb - 110f, G, park + 8f),   new Vector3(14f, 38f, 14f));
        Building("BrownBlock", new Vector3(xb - 150f, G, park + 30f),  new Vector3(24f, 26f, 18f));

        // turn everything added above around the bend point (on the road's middle line)
        Vector3 pivot = new Vector3(xb, 0f, wallZ + 10f);
        Matrix4x4 turn = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(0f, BendAngle, 0f)) * Matrix4x4.Translate(-pivot);
        foreach (var kv in parts)
        {
            int from = mark.TryGetValue(kv.Key, out int n) ? n : 0;
            for (int i = from; i < kv.Value.Count; i++)
            {
                CombineInstance ci = kv.Value[i];
                ci.transform = turn * ci.transform;
                kv.Value[i] = ci;
            }
        }
        // a wedge of pavement + road filling the outside of the corner
        Vector3 c = pivot + new Vector3(0f, G + 0.009f, 0f);
        Add("Asphalt", cube, Matrix4x4.TRS(c, Quaternion.Euler(0f, BendAngle / 2f, 0f), new Vector3(6f, 0.02f, 9.2f)));
    }

    // The big orange-brick block at the park's left end. Its long wing runs back from the street beside
    // the park (6 floors, on a dark recessed ground floor with pillars); at the street end it rises into a
    // 12-floor tower whose corner steps in and out with balconies, floor by floor.
    // x = the middle of the block (along the street), park = where the park starts (by the road).
    static void ParkEndBlock(float x, float park)
    {
        float G = Ground;
        const float w = 14f, lift = 3.6f;                        // wing width; height of the open ground floor
        // ground floor: dark, set back, with pillars
        Box("Shadow", new Vector3(x, G + lift / 2f, park + 30f), new Vector3(w - 2f, lift, 52f));
        for (float z = park + 5f; z < park + 56f; z += 4.5f)
            foreach (float px in new[] { x - w / 2f + 0.4f, x + w / 2f - 0.4f })
                Box("Tower", new Vector3(px, G + lift / 2f, z), new Vector3(0.6f, lift, 0.6f));
        // the long wing (6 floors above the ground floor)
        footprints.Add(new Bounds(new Vector3(x, G, park + 30f), new Vector3(w, 1f, 52f)));
        Box("Tower", new Vector3(x, G + lift + 9f, park + 34f), new Vector3(w, 18f, 44f));
        // the tall end by the street, with the stepped balcony corner
        const float tw = 18f, th = 36f;
        Box("Tower", new Vector3(x - 1f, G + lift + th / 2f, park + 6f), new Vector3(tw, th, 12f));
        Box("Roof",  new Vector3(x - 1f, G + lift + th + 0.6f, park + 6f), new Vector3(8f, 1.2f, 6f));
        for (int f = 0; f < 12; f++)
        {
            float y = G + lift + 0.15f + f * 3f;
            float step = (f % 2 == 0) ? 1.4f : 0.5f;              // in and out, floor by floor
            // on the corner facing the street and my side (+X), where Street View shows it
            Vector3 corner = new Vector3(x - 1f + tw / 2f + step / 2f - 1.75f, y, park + 0.8f + step / 2f);
            Box("Balcony", corner, new Vector3(3.5f + step, 0.22f, 3.5f + step));              // slab
            Box("Balcony", corner + new Vector3(1.75f + step / 2f, 0.55f, 0f), new Vector3(0.08f, 0.9f, 3.5f + step));      // rail
        }
        // a few trees in front of it, along the park
        for (int i = 0; i < 3; i++)
            Tree(new Vector3(x + w / 2f + 3f, G, park + 10f + i * 12f), Random.Range(0.9f, 1.15f));
    }

    // A traffic light: a pole with a curved arm reaching over the road and the light box at its end.
    static void TrafficLight(Vector3 foot, Vector3 overRoad)
    {
        Vector3 top = foot + Vector3.up * 4.6f;
        Rod("Metal", foot, top, 0.14f);
        Vector3 end = top + overRoad * 3.2f + Vector3.up * 0.3f;
        Rod("Metal", top, end, 0.1f);
        Box("Metal",    end + Vector3.down * 0.45f, new Vector3(0.3f, 0.8f, 0.3f));
        Box("RedLight", end + Vector3.down * 0.25f + overRoad * -0.16f, new Vector3(0.18f, 0.18f, 0.02f));
        Box("Metal",    foot + Vector3.up * 2.5f + overRoad * 0.2f, new Vector3(0.28f, 0.7f, 0.28f));   // the low one for walkers
    }

    // ------------------------------------------------------------------ shapes
    static void Add(string mat, Mesh mesh, Matrix4x4 m)
    {
        if (!parts.TryGetValue(mat, out var list)) parts[mat] = list = new List<CombineInstance>();
        list.Add(new CombineInstance { mesh = mesh, transform = m });
    }

    static void Box(string mat, Vector3 centre, Vector3 size, Quaternion? rot = null) =>
        Add(mat, cube, Matrix4x4.TRS(centre, rot ?? Quaternion.identity, size));

    // A cylinder from a to b (Unity's cylinder is 2 tall).
    static void Rod(string mat, Vector3 a, Vector3 b, float thickness) =>
        Add(mat, cylinder, Matrix4x4.TRS((a + b) / 2f, Quaternion.FromToRotation(Vector3.up, b - a),
                                         new Vector3(thickness, Vector3.Distance(a, b) / 2f, thickness)));

    // A lumpy ball (bush, tree crown): a sphere with its surface pushed in and out by noise.
    // smooth: a finer sphere, only gently bumped (hills - a coarse one looks like flat slabs that big).
    static void Blob(string mat, Vector3 centre, Vector3 size, bool smooth = false, bool leafy = false)
    {
        // (leaf clumps use a low-detail ball: there are hundreds of them, and the bumps hide the corners)
        Mesh baseMesh = smooth ? FineSphere() : leafy ? LowSphere() : sphere;
        Vector3[] v = baseMesh.vertices, n = baseMesh.normals;
        var verts = new Vector3[v.Length];
        float seed = Random.Range(0f, 100f), amount = smooth ? (leafy ? 0.2f : 0.12f) : leafy ? 0.6f : 0.45f;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 d = n[i];
            float bump = Mathf.PerlinNoise(d.x * 2.1f + seed, d.y * 2.1f + d.z * 1.7f + seed) - 0.5f;
            bump += 0.5f * (Mathf.PerlinNoise(d.x * 5f + seed, d.z * 5f - d.y * 3f) - 0.5f);
            if (leafy) bump += 0.45f * (Mathf.PerlinNoise(d.x * 11f - seed, d.y * 11f + d.z * 9f) - 0.5f);   // clumps of leaves
            verts[i] = v[i] * (1f + bump * amount);
        }
        var mesh = new Mesh { vertices = verts, triangles = baseMesh.triangles };
        mesh.RecalculateNormals();
        Add(mat, mesh, Matrix4x4.TRS(centre, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), size));
    }

    static Mesh fineSphere, lowSphere;
    static Mesh FineSphere() => fineSphere != null ? fineSphere : (fineSphere = UVSphere(64, 32));
    static Mesh LowSphere()  => lowSphere  != null ? lowSphere  : (lowSphere  = UVSphere(14, 9));
    static Mesh UVSphere(int lon, int lat)
    {
        var verts = new List<Vector3>(); var tris = new List<int>();
        for (int y = 0; y <= lat; y++)
            for (int x = 0; x <= lon; x++)
            {
                float a = Mathf.PI * y / lat, b = 2f * Mathf.PI * x / lon;
                verts.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)) * 0.5f);
            }
        for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i = y * (lon + 1) + x;
                tris.AddRange(new[] { i, i + 1, i + lon + 1, i + 1, i + lon + 2, i + lon + 1 });
            }
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        return mesh;
    }

    // The window gets its own almost-clear glass: the shared one is tinted enough to make the view milky.
    static void WindowGlass(GameObject glass)
    {
        Renderer r = glass.GetComponent<Renderer>();
        Material shared = r.sharedMaterial;
        if (shared == null || shared.name == "WindowGlass") return;
        const string path = "Assets/Materials/Room/WindowGlass.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shared) { name = "WindowGlass" };
            Color c = m.GetColor("_BaseColor");
            m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.05f));
            AssetDatabase.CreateAsset(m, path);
        }
        Undo.RecordObject(r, "Build Window View");
        r.sharedMaterial = m;
    }

    // A big park tree (plane / ash / lime, like across the road): a trunk that splits into a few branches,
    // and a tall, uneven crown built from a dozen clumps of leaves around the branch ends, with gaps
    // between them and darker leaves underneath, lighter on top where the sun hits.
    static void Tree(Vector3 foot, float s)
    {
        float trunkH = Random.Range(4f, 5.6f) * s;   // tall, bare trunks before the crown starts (Street View)
        Vector3 fork = foot + Vector3.up * trunkH;
        Rod("Trunk", foot, fork + Vector3.up * 0.4f, 0.55f * s);
        // crown: taller than wide, a little lopsided
        Vector3 radii = new Vector3(Random.Range(3.2f, 4.2f), Random.Range(4.2f, 5.6f), Random.Range(3.2f, 4.2f)) * s;
        Vector3 centre = fork + Vector3.up * (radii.y * 0.95f) + new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f)) * s;

        int branches = Random.Range(3, 5);
        for (int b = 0; b < branches; b++)
        {
            float a = (b + Random.value * 0.6f) / branches * Mathf.PI * 2f;
            Vector3 end = centre + new Vector3(Mathf.Cos(a) * radii.x * 0.55f, Random.Range(-0.6f, 0.9f) * radii.y * 0.5f, Mathf.Sin(a) * radii.z * 0.55f);
            Rod("Trunk", fork, end, 0.28f * s);
        }

        int clumps = Random.Range(11, 15);
        for (int k = 0; k < clumps; k++)
        {
            // spread over the crown's outer part (that's where leaves are), not packed in the middle
            Vector3 dir = Random.onUnitSphere;
            dir.y = dir.y * 0.8f + 0.1f;
            Vector3 p = centre + Vector3.Scale(dir.normalized * Random.Range(0.45f, 0.95f), radii);
            float size = Random.Range(2.2f, 3.6f) * s;
            float h = (p.y - centre.y) / radii.y;                                   // -1 bottom .. 1 top
            string mat = h > 0.35f ? "TreeLight" : h < -0.3f ? "TreeDark" : (Random.value < 0.5f ? "Tree" : "TreeLight");
            Blob(mat, p, new Vector3(size, size * Random.Range(0.75f, 0.95f), size), leafy: true);
        }
    }

    // Parked along the street (length along X).
    static void Car(Vector3 p, string colour)
    {
        Box(colour, p + new Vector3(0f, 0.62f, 0f), new Vector3(4.1f, 0.65f, 1.75f));
        Box("CarGlass", p + new Vector3(-0.2f, 1.18f, 0f), new Vector3(2.3f, 0.5f, 1.55f));
        Box(colour, p + new Vector3(-0.2f, 1.45f, 0f), new Vector3(2.1f, 0.06f, 1.5f));
        foreach (float wx in new[] { -1.3f, 1.3f })
            foreach (float wz in new[] { -0.8f, 0.8f })
                Add("Tyre", cylinder, Matrix4x4.TRS(p + new Vector3(wx, 0.33f, wz), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.66f, 0.1f, 0.66f)));
    }

    static void Van(Vector3 p)
    {
        Box("CarWhite", p + new Vector3(-0.3f, 1.25f, 0f), new Vector3(3.8f, 1.9f, 1.95f));
        Box("CarWhite", p + new Vector3(2.1f, 0.85f, 0f), new Vector3(1.1f, 1.1f, 1.9f));
        Box("CarGlass", p + new Vector3(1.75f, 1.55f, 0f), new Vector3(0.5f, 0.6f, 1.85f), Quaternion.Euler(0f, 0f, 25f));
        foreach (float wx in new[] { -1.6f, 1.9f })
            foreach (float wz in new[] { -0.85f, 0.85f })
                Add("Tyre", cylinder, Matrix4x4.TRS(p + new Vector3(wx, 0.35f, wz), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.7f, 0.1f, 0.7f)));
    }

    // The tall dark-grey lamp: a pole that curves over like a cane, with a bell-shaped head.
    static void Lamp(Vector3 foot, Vector3 towardRoad)
    {
        const float poleH = 6.5f, r = 1.3f;
        Vector3 top = foot + Vector3.up * poleH;
        Rod("Lamp", foot, top, 0.16f);
        Vector3 prev = top;
        for (int i = 1; i <= 7; i++)
        {
            float a = i / 7f * 115f * Mathf.Deg2Rad;
            Vector3 next = top + towardRoad * r * (1f - Mathf.Cos(a)) + Vector3.up * r * Mathf.Sin(a);
            Rod("Lamp", prev, next, 0.12f);
            prev = next;
        }
        Add("Lamp",      sphere,   Matrix4x4.TRS(prev + Vector3.down * 0.2f, Quaternion.identity, new Vector3(0.6f, 0.4f, 0.6f)));
        Add("LampGlass", cylinder, Matrix4x4.TRS(prev + Vector3.down * 0.42f, Quaternion.identity, new Vector3(0.5f, 0.06f, 0.5f)));
    }

    static readonly List<Bounds> footprints = new List<Bounds>();
    static bool InBuilding(Vector3 p, float margin)
    {
        foreach (Bounds b in footprints)
            if (p.x > b.min.x - margin && p.x < b.max.x + margin && p.z > b.min.z - margin && p.z < b.max.z + margin) return true;
        return false;
    }

    static void Building(string mat, Vector3 foot, Vector3 size)
    {
        footprints.Add(new Bounds(foot, size));
        Box(mat, foot + Vector3.up * size.y / 2f, size);
        Box("Roof", foot + Vector3.up * (size.y + 0.6f), new Vector3(size.x * 0.6f, 1.2f, size.z * 0.6f));   // lift housing
    }

    // ------------------------------------------------------------------ merge + materials
    static void Merge()
    {
        GameObject root = new GameObject("Outside");
        Undo.RegisterCreatedObjectUndo(root, "Build Window View");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Outside");

        // The street runs downhill to the left: lean everything on the ground down toward -X
        // (y drops Downhill per metre left of my window). Not the ledge at my window, not the far hills.
        Matrix4x4 slope = Matrix4x4.identity;
        slope.m13 = -Downhill * slopeCentre;
        slope.m10 = Downhill;
        foreach (var kv in parts)
        {
            if (kv.Key != "Ledge" && kv.Key != "Hill" && kv.Key != "Cloud")
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    CombineInstance ci = kv.Value[i];
                    ci.transform = slope * ci.transform;
                    kv.Value[i] = ci;
                }
            var mesh = new Mesh { name = "Outside_" + kv.Key, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.CombineMeshes(kv.Value.ToArray(), true, true);
            mesh.RecalculateBounds();
            string path = MeshFolder + "/Outside_" + kv.Key + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject("Outside_" + kv.Key, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root.transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = GetMaterial(kv.Key);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            // static for batching only: not part of the lighting bake (it lights itself)
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        }
        AssetDatabase.SaveAssets();
    }

    static Material GetMaterial(string key)
    {
        Color col; bool windows = false;
        switch (key)
        {
            case "Grass":      col = new Color(0.34f, 0.5f, 0.2f); break;
            case "Hedge":      col = new Color(0.2f, 0.36f, 0.14f); break;
            case "Conifer":    col = new Color(0.13f, 0.27f, 0.16f); break;
            case "Cedar":      col = new Color(0.12f, 0.22f, 0.18f); break;   // dark blue-green
            case "Tree":       col = new Color(0.27f, 0.45f, 0.17f); break;
            case "TreeLight":  col = new Color(0.38f, 0.56f, 0.2f); break;
            case "TreeDark":   col = new Color(0.17f, 0.31f, 0.13f); break;
            case "Hill":       col = new Color(0.22f, 0.36f, 0.2f); break;
            case "Trunk":      col = new Color(0.25f, 0.19f, 0.14f); break;
            case "Pavement":   col = new Color(0.62f, 0.6f, 0.56f); break;
            case "Paving":     col = new Color(0.72f, 0.52f, 0.47f); break;   // the pinkish park paving
            case "Asphalt":    col = new Color(0.22f, 0.22f, 0.23f); break;
            case "Paint":      col = new Color(0.88f, 0.88f, 0.85f); break;
            case "Stone":      col = new Color(0.66f, 0.64f, 0.6f); break;
            case "Metal":      col = new Color(0.3f, 0.32f, 0.33f); break;
            case "Lamp":       col = new Color(0.24f, 0.26f, 0.27f); break;
            case "LampGlass":  col = new Color(0.85f, 0.84f, 0.78f); break;
            case "Wood":       col = new Color(0.45f, 0.33f, 0.22f); break;
            case "Tyre":       col = new Color(0.06f, 0.06f, 0.06f); break;
            case "CarGlass":   col = new Color(0.12f, 0.14f, 0.17f); break;
            case "CarWhite":   col = new Color(0.86f, 0.86f, 0.84f); break;
            case "CarSilver":  col = new Color(0.62f, 0.63f, 0.65f); break;
            case "CarGrey":    col = new Color(0.36f, 0.37f, 0.39f); break;
            case "CarBlue":    col = new Color(0.16f, 0.24f, 0.42f); break;
            case "CarRed":     col = new Color(0.55f, 0.12f, 0.1f); break;
            case "CarDark":    col = new Color(0.1f, 0.1f, 0.12f); break;
            case "BinGreen":   col = new Color(0.14f, 0.34f, 0.2f); break;
            case "BinYellow":  col = new Color(0.86f, 0.7f, 0.12f); break;
            case "BinBlue":    col = new Color(0.12f, 0.27f, 0.6f); break;
            case "Tower":      col = new Color(0.8f, 0.46f, 0.34f);  windows = true; break;   // orange brick
            case "BlueTower":  col = new Color(0.5f, 0.56f, 0.64f);  windows = true; break;   // blue-grey tiles
            case "BrownBlock": col = new Color(0.52f, 0.33f, 0.27f); windows = true; break;   // brown brick
            case "CreamBlock": col = new Color(0.8f, 0.75f, 0.66f);  windows = true; break;   // flats with balconies
            case "WhiteTower": col = new Color(0.86f, 0.84f, 0.8f);  windows = true; break;   // white with red bands
            case "Balcony":    col = new Color(0.86f, 0.83f, 0.76f); break;
            case "Shadow":     col = new Color(0.12f, 0.11f, 0.1f); break;
            case "Hall":       col = new Color(0.62f, 0.64f, 0.66f); break;                    // grey sports hall
            case "Turf":       col = new Color(0.25f, 0.62f, 0.3f); break;                     // artificial pitch
            case "ParkPath":   col = new Color(0.6f, 0.59f, 0.56f); break;
            case "ParkLamp":   col = new Color(0.25f, 0.55f, 0.55f); break;                    // teal
            case "Forest":     col = new Color(0.2f, 0.34f, 0.16f); break;                     // the wooded hill
            case "RedLight":   col = new Color(1f, 0.25f, 0.15f); break;
            case "Ledge":      col = new Color(0.66f, 0.64f, 0.6f); break;
            case "Brick":      col = new Color(0.55f, 0.3f, 0.24f); break;
            case "FenceMesh":  col = new Color(0.2f, 0.22f, 0.22f); break;
            case "BinDark":    col = new Color(0.17f, 0.18f, 0.19f); break;
            case "PaintYellow":col = new Color(0.85f, 0.7f, 0.2f); break;
            case "Roof":       col = new Color(0.55f, 0.53f, 0.5f); break;
            default:           col = Color.grey; break;
        }
        string path = MatFolder + "/Outside_" + key + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (key == "Cloud")
        {
            if (m == null) { m = new Material(Shader.Find("Bilbao/Cloud")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_Color", new Color(0.98f, 0.88f, 0.86f, 0.5f));    // misty, touched pink by the sunset
            m.SetColor("_HazeColor", new Color(0.9f, 0.8f, 0.82f));
            EditorUtility.SetDirty(m);
            return m;
        }
        if (m == null)
        {
            m = new Material(Shader.Find("Bilbao/Outdoor"));
            m.SetColor("_Color", col);   // only on first creation, so you can recolour it in the Inspector
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetFloat("_Windows", windows ? 1f : 0f);
        m.SetVector("_SunDir", sunDir);
        m.SetColor("_SunColor", sunColour);
        // the look of the light and air (set every run, so tweaks here always reach the existing materials)
        m.SetColor("_SkyLight", new Color(0.66f, 0.7f, 0.78f));
        m.SetColor("_GroundLight", new Color(0.36f, 0.33f, 0.28f));
        m.SetColor("_HazeColor", new Color(0.76f, 0.78f, 0.86f));  // cool, misty lavender-grey (dusk, high up)
        m.SetFloat("_HazeDistance", 210f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
