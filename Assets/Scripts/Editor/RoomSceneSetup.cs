// RoomSceneSetup.cs
// Editor-only helper. Adds two menu items:
//
//   Bilbao > Set Up Room Scene   - builds the whole scene from scratch:
//       new scene -> grey-box room -> first-person player at the entry -> player fitted to you -> save
//
//   Bilbao > Fit Player To Me    - only re-applies the body size / eye height / field of view
//       to the player in the scene that's open now (use this later, so you don't lose your work).

using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class RoomSceneSetup
{
    const string ScenePath = "Assets/Scenes/BilbaoRoom.unity";
    const string PlayerPrefabPath =
        "Assets/Starter Assets/Runtime/FirstPersonController/Prefabs/NestedParent_Unpack.prefab";

    // Where the player starts: middle of the corridor, just inside the entry door.
    static readonly Vector3 PlayerStart = new Vector3(1.05f + BlockoutBuilder.ExtraWidth / 2f, 0.1f, 0.5f);

    // ---------- Your body (change these numbers to taste) ----------
    const float BodyWidth  = 0.43f; // shoulder width in metres
    const float BodyHeight = 1.65f; // your height in metres
    const float EyeHeight  = 1.54f; // eyes are ~11 cm below the top of your head
    const float FieldOfView = 70f;  // how wide you see (Starter Assets uses 40, which feels zoomed in)
    const float NearClip    = 0.05f; // how close things can be before the camera cuts through them

    [MenuItem("Bilbao/Set Up Room Scene")]
    public static void SetUp()
    {
        // Give you the chance to save anything open first.
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // Don't silently overwrite a scene you've already worked on.
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            bool overwrite = EditorUtility.DisplayDialog(
                "BilbaoRoom scene already exists",
                "Replace " + ScenePath + " with a fresh set-up? Anything you added to it will be lost.",
                "Replace", "Cancel");
            if (!overwrite) return;
        }

        // Find the player prefab before changing anything.
        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        if (playerPrefab == null)
        {
            EditorUtility.DisplayDialog("Starter Assets not found",
                "Couldn't find " + PlayerPrefabPath + ". Is Starter Assets imported?", "OK");
            return;
        }

        // 1. New scene with Unity's default camera + sun light.
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // 2. The room.
        BlockoutBuilder.Build();

        // 3. Swap the default camera for the Starter Assets player (it brings its own camera).
        GameObject defaultCamera = GameObject.Find("Main Camera");
        if (defaultCamera != null) Object.DestroyImmediate(defaultCamera);

        GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
        // "Unpack" turns the prefab copy into normal objects, as the Starter Assets docs say to.
        PrefabUtility.UnpackPrefabInstance(player, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);

        // 4. Move the capsule (the body you walk with) to the entry. Default facing is +Z = toward the window.
        Transform capsule = FindByName(player.transform, "PlayerCapsule");
        if (capsule != null) capsule.position = PlayerStart;

        // 5. Fit the body and camera to you.
        FitPlayer();

        // 6. Save, and make this the scene builds start in.
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        Debug.Log("BilbaoRoom scene ready. Press Play to walk around.");
    }

    [MenuItem("Bilbao/Fit Player To Me")]
    public static void FitPlayerMenu()
    {
        if (FitPlayer())
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
        }
    }

    // Applies the body/eye/FOV numbers above to the player in the open scene.
    // Returns false if there's no Starter Assets player in the scene.
    static bool FitPlayer()
    {
        GameObject capsule = GameObject.Find("PlayerCapsule");
        if (capsule == null)
        {
            EditorUtility.DisplayDialog("No player found",
                "There's no 'PlayerCapsule' in this scene. Run Bilbao > Set Up Room Scene first.", "OK");
            return false;
        }

        // --- Body: the invisible capsule that bumps into walls ---
        // Starter Assets' default is 1 m wide - too wide for the 0.9 m corridor.
        float radius = BodyWidth / 2f;
        CharacterController controller = capsule.GetComponent<CharacterController>();
        Undo.RecordObject(controller, "Fit Player");
        controller.radius = radius;
        controller.height = BodyHeight;
        // Keep the capsule's bottom where Starter Assets had it (0.07 below the feet point).
        controller.center = new Vector3(0f, BodyHeight / 2f - 0.07f, 0f);

        // The ground check is a small sphere at the feet; keep it the same width as the body.
        var fps = capsule.GetComponent<StarterAssets.FirstPersonController>();
        Undo.RecordObject(fps, "Fit Player");
        fps.GroundedRadius = radius;

        // --- The visible body ("Capsule"): Starter Assets makes it a 1 m wide, 2 m tall pill no matter
        //     how big the collider is. Unity's capsule mesh is 1 wide x 2 tall at scale 1, so scale it to
        //     my width and height, and centre it where the collider is. ---
        Transform body = FindByName(capsule.transform, "Capsule");
        if (body != null)
        {
            Undo.RecordObject(body, "Fit Player");
            body.localScale = new Vector3(BodyWidth, BodyHeight / 2f, BodyWidth);
            body.localPosition = controller.center;
        }

        // --- Eyes: the camera follows this point ---
        // The capsule's own position sits ~0.09 above the floor, so subtract that.
        Transform eyes = FindByName(capsule.transform, "PlayerCameraRoot");
        if (eyes != null)
        {
            Undo.RecordObject(eyes, "Fit Player");
            eyes.localPosition = new Vector3(0f, EyeHeight - 0.09f, 0f);
        }

        // --- Field of view: set on the Cinemachine camera, which controls the real camera ---
        GameObject followCam = GameObject.Find("PlayerFollowCamera");
        Component vcam = followCam != null ? followCam.GetComponent("CinemachineVirtualCamera") : null;
        if (vcam != null)
        {
            // SerializedObject edits the same fields you'd see in the Inspector.
            var so = new SerializedObject(vcam);
            so.FindProperty("m_Lens.FieldOfView").floatValue = FieldOfView;
            so.FindProperty("m_Lens.NearClipPlane").floatValue = NearClip;
            so.ApplyModifiedProperties();
        }

        Debug.Log("Player fitted: " + BodyWidth + " m wide, " + BodyHeight + " m tall, eyes at "
                  + EyeHeight + " m, FOV " + FieldOfView + ".");
        return true;
    }

    // Finds a child (or grandchild...) by name.
    static Transform FindByName(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
