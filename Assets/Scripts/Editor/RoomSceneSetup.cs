// RoomSceneSetup.cs
// Editor-only helper: adds the menu item  Bilbao > Set Up Room Scene
// One click does all of this:
//   1. Makes a new scene and saves it as Assets/Scenes/BilbaoRoom.unity
//   2. Builds the grey-box room (uses BlockoutBuilder.Build)
//   3. Removes the default Main Camera and adds the Starter Assets first-person player
//   4. Puts the player just inside the entry door, facing the window
//   5. Saves the scene and makes it the scene that opens in builds

using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class RoomSceneSetup
{
    const string ScenePath = "Assets/Scenes/BilbaoRoom.unity";
    const string PlayerPrefabPath =
        "Assets/Starter Assets/Runtime/FirstPersonController/Prefabs/NestedParent_Unpack.prefab";

    // Where the player starts: middle of the corridor, just inside the entry door.
    static readonly Vector3 PlayerStart = new Vector3(1.05f, 0.1f, 0.5f);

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
        foreach (Transform t in player.GetComponentsInChildren<Transform>())
        {
            if (t.name == "PlayerCapsule")
            {
                t.position = PlayerStart;
                MakePersonSized(t.gameObject);
                break;
            }
        }

        // 5. Save, and make this the scene builds start in.
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        Debug.Log("BilbaoRoom scene ready. Press Play to walk around.");
    }

    // Starter Assets' capsule is 1 m wide (radius 0.5) - too wide for the 0.9 m corridor.
    // A real person is ~0.5 m across the shoulders, so shrink it to that.
    // (Done here, not in the Starter Assets prefab, so re-importing Starter Assets won't undo it.)
    static void MakePersonSized(GameObject capsule)
    {
        const float radius = 0.25f; // 0.5 m wide
        const float height = 1.7f;  // body height; the camera (eye) height is set separately on PlayerCameraRoot

        CharacterController controller = capsule.GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.radius = radius;
            controller.height = height;
            // Keep the capsule's bottom where Starter Assets had it (0.07 below the feet point).
            controller.center = new Vector3(0f, height / 2f - 0.07f, 0f);
        }

        // The ground check is a small sphere at the feet; keep it the same width as the body.
        StarterAssets.FirstPersonController fps = capsule.GetComponent<StarterAssets.FirstPersonController>();
        if (fps != null) fps.GroundedRadius = radius;
    }
}
