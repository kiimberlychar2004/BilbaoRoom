// PlanarMirror.cs
// Makes a flat mirror actually reflect the room (the bathroom mirror, the long mirror in the wardrobe door).
//
// How: just before the game camera draws a frame, a hidden second camera draws the room as seen
// "through the looking glass" (the game camera flipped across the mirror's surface) into a texture.
// The mirror's shader (Assets/Shaders/PlanarMirror.shader) then shows that texture.
// It only does this while the mirror is on screen and you're in front of it, at reduced resolution,
// so it stays light enough for phones.
//
// The mirror's reflecting face is its local -X side (the side facing away from the wall / door).
// Added by Bilbao > Add Mirrors (Mirrors.cs).

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(MeshRenderer))]
public class PlanarMirror : MonoBehaviour
{
    [Tooltip("Reflection sharpness: 1 = full screen resolution, 0.5 = half (lighter on phones).")]
    [Range(0.25f, 1f)] public float resolution = 0.5f;
    [Tooltip("Stop updating the reflection when you're further away than this (metres).")]
    public float maxDistance = 7f;
    [Tooltip("How bright the reflection is. The room's ambient occlusion (soft shadows in corners) can't be\n" +
             "drawn in the mirrored view, so the reflection comes out brighter than the room: this darkens it\n" +
             "back to match. You can drag it while playing.")]
    [Range(0.3f, 1.2f)] public float brightness = 0.75f;
    [Tooltip("Redraw the reflection every N frames (1 = every frame). PerformanceGuard.cs raises this on slow\n" +
             "devices: each redraw draws the whole room a second time.")]
    [Range(1, 6)] public int updateEvery = 1;

    static readonly int ReflectionTex = Shader.PropertyToID("_ReflectionTex");
    static readonly int Brightness = Shader.PropertyToID("_Brightness");
    static bool rendering;              // stops one mirror's reflection from drawing another mirror forever

    MeshRenderer rend;
    Camera reflectionCam;
    RenderTexture target;
    MaterialPropertyBlock block;
    readonly List<Renderer> playerParts = new List<Renderer>();
    StarterAssets.FirstPersonController player;   // found once, not every frame

    void OnEnable()
    {
        rend = GetComponent<MeshRenderer>();
        block = new MaterialPropertyBlock();
        RenderPipelineManager.beginCameraRendering += BeforeCameraDraws;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCameraDraws;
        if (reflectionCam != null) Destroy(reflectionCam.gameObject);
        if (target != null) { target.Release(); Destroy(target); }
        reflectionCam = null; target = null;
    }

    void BeforeCameraDraws(ScriptableRenderContext context, Camera cam)
    {
        if (rendering || cam != Camera.main || !rend.isVisible) return;

        // The mirror's surface: a point on it and the direction it faces.
        Vector3 normal = transform.TransformDirection(Vector3.left).normalized;
        Vector3 point = transform.position + normal * (transform.lossyScale.x * 0.5f);
        Vector3 toCam = cam.transform.position - point;
        if (Vector3.Dot(toCam, normal) <= 0f || toCam.magnitude > maxDistance) return;   // behind it / too far
        // On slow devices, keep showing the last reflection for a few frames instead of redrawing it.
        if (target != null && updateEvery > 1 && (Time.frameCount + GetInstanceID()) % updateEvery != 0) return;
        // "On screen" only means "inside the camera's view", even if a wall is in the way (the bathroom
        // mirror seen from the corridor through the wall). Skip it unless we can actually see some of it.
        if (!CanSee(cam.transform.position, point, normal)) return;

        SetUp(cam);

        // Flip the game camera across the mirror's surface.
        float d = -Vector3.Dot(normal, point);
        Matrix4x4 flip = Reflection(new Vector4(normal.x, normal.y, normal.z, d));
        reflectionCam.CopyFrom(cam);
        reflectionCam.targetTexture = target;
        reflectionCam.worldToCameraMatrix = cam.worldToCameraMatrix * flip;
        reflectionCam.transform.position = flip.MultiplyPoint(cam.transform.position);
        // Don't draw anything behind the mirror (the wall, the inside of the wardrobe).
        Vector4 clip = CameraSpacePlane(reflectionCam.worldToCameraMatrix, point, normal);
        reflectionCam.projectionMatrix = cam.CalculateObliqueMatrix(clip);

        rendering = true;
        rend.enabled = false;                     // the mirror shouldn't block its own view
        HidePlayer(true);
        GL.invertCulling = true;                  // a mirrored view turns faces inside out; undo that
#pragma warning disable 618                       // the standard way to draw an extra camera in URP 14
        UniversalRenderPipeline.RenderSingleCamera(context, reflectionCam);
#pragma warning restore 618
        GL.invertCulling = false;
        HidePlayer(false);
        rend.enabled = true;
        rendering = false;

        rend.GetPropertyBlock(block);
        block.SetTexture(ReflectionTex, target);
        block.SetFloat(Brightness, brightness);
        rend.SetPropertyBlock(block);
    }

    // Makes the hidden camera and a texture the right size for the screen.
    void SetUp(Camera cam)
    {
        int w = Mathf.Max(64, Mathf.Min(1024, (int)(cam.pixelWidth * resolution)));
        int h = Mathf.Max(64, Mathf.Min(1024, (int)(cam.pixelHeight * resolution)));
        if (target == null || target.width != w || target.height != h)
        {
            if (target != null) { target.Release(); Destroy(target); }
            target = new RenderTexture(w, h, 16, cam.allowHDR ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default)
                     { name = name + "_Reflection" };
        }
        if (reflectionCam == null)
        {
            var go = new GameObject(name + "_ReflectionCamera") { hideFlags = HideFlags.HideAndDontSave };
            reflectionCam = go.AddComponent<Camera>();
            reflectionCam.enabled = false;        // only draws when we tell it to
        }
        var data = reflectionCam.GetUniversalAdditionalCameraData();
        data.renderShadows = false;               // lighting is baked anyway
        data.renderPostProcessing = false;        // the game camera's colour grading applies to the mirror once
        data.requiresDepthTexture = false;
        data.requiresColorTexture = false;
    }

    // The player has no visible body in first person, but hide any capsule etc. just in case.
    void HidePlayer(bool hide)
    {
        if (hide)
        {
            playerParts.Clear();
            if (player == null) player = FindObjectOfType<StarterAssets.FirstPersonController>();
            if (player == null) return;
            foreach (Renderer r in player.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; playerParts.Add(r); }
        }
        else
        {
            foreach (Renderer r in playerParts) if (r != null) r.enabled = true;
            playerParts.Clear();
        }
    }

    // True if a straight line from the camera reaches the middle or any corner of the mirror without
    // hitting a wall (5 quick ray tests, much cheaper than drawing the room again for nothing).
    bool CanSee(Vector3 eye, Vector3 point, Vector3 normal)
    {
        Vector3 up = transform.up * (transform.lossyScale.y * 0.4f);
        Vector3 side = transform.forward * (transform.lossyScale.z * 0.4f);
        Vector3 front = point + normal * 0.02f;   // just in front of the glass, so the mirror itself doesn't count
        Vector3[] spots = { front, front + up + side, front + up - side, front - up + side, front - up - side };
        foreach (Vector3 spot in spots)
            if (!Physics.Linecast(eye, spot, ~0, QueryTriggerInteraction.Ignore)) return true;
        return false;
    }

    // The plane in the reflection camera's space, nudged a little toward the room.
    static Vector4 CameraSpacePlane(Matrix4x4 worldToCam, Vector3 point, Vector3 normal)
    {
        Vector3 p = worldToCam.MultiplyPoint(point + normal * 0.01f);
        Vector3 n = worldToCam.MultiplyVector(normal).normalized;
        return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
    }

    // The matrix that mirrors points across the plane (n.x, n.y, n.z, d).
    static Matrix4x4 Reflection(Vector4 p)
    {
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y;     m.m02 = -2f * p.x * p.z;     m.m03 = -2f * p.w * p.x;
        m.m10 = -2f * p.y * p.x;     m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z;     m.m13 = -2f * p.w * p.y;
        m.m20 = -2f * p.z * p.x;     m.m21 = -2f * p.z * p.y;     m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
        return m;
    }
}
