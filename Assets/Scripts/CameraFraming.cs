// =====================================================================================================
//  LANTERN WARD - CameraFraming.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    Owns the gameplay camera's transform and lens. Nothing else moves "Main Camera": this script
//    places it every frame (in LateUpdate, after everything else has moved) at one of three poses and
//    eases between them, so every screen change is a smooth camera move instead of a cut.
//
//  THE THREE POSES (each = position + look-at point + vertical field of view)
//    - Gameplay : framed on the warden, with room below it for the HUD counters.
//    - Title    : tighter and looking lower, so the warden reads as a close-up behind the wordmark.
//    - Report   : a step back, so the whole warden with all twelve swords fits behind the report.
//
//  HOW IT WORKS
//    - ShowTitle(bool) / ShowReport(bool) set two target flags. Two blend values chase those flags at
//      'blendSpeed' per second (range 0..1) and are eased with SmoothStep.
//    - Apply() starts from the gameplay pose, blends toward the title pose by the title blend, then
//      toward the report pose by the report blend. In practice only one blend is ever non-zero.
//    - ShakeOffset is added to the final position. KnifeGameController writes it from its camera-shake
//      coroutine and always returns it to zero; this script never changes it.
//    - Lens fit: phones differ in aspect ratio. The horizontal field of view is never allowed below
//      'minimumHorizontalFov', so on a narrow screen the vertical FOV widens to compensate and the
//      warden keeps clear of the side edges.
//    - Timing uses unscaled time, so camera moves continue while the game is paused.
//
//  WHO USES IT
//    KnifeGameController (ShowTitle, ShowReport, ShakeOffset), Assets/Editor/LanternWardSetup.cs ->
//    CreateCamera() (adds the component next to Camera and AudioListener).
// =====================================================================================================
using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class CameraFraming : MonoBehaviour
{
    // ---- The three poses. Positions are world positions on the camera's side of the warden; the
    //      look-at targets are world points the camera turns toward. --------------------------------------
    [Header("Gameplay pose")]
    public Vector3 gameplayPosition = new Vector3(0f, 0.12f, -5.4f);
    public Vector3 gameplayLookAt = new Vector3(0f, -0.21f, 0f);

    [Header("Title pose")]
    public Vector3 titlePosition = new Vector3(0f, 0.12f, -5.4f);
    public Vector3 titleLookAt = new Vector3(0f, -0.68f, 0f);
    [Tooltip("Slightly tighter than gameplay so the hero reads as a close-up above the wordmark.")]
    [Min(1f)] public float titleVerticalFov = 31f;

    [Header("Report pose")]
    [Tooltip("Steps back so the whole bristling warden fits behind the cutting report.")]
    public Vector3 reportPosition = new Vector3(0f, 0.05f, -6.6f);
    public Vector3 reportLookAt = new Vector3(0f, -0.05f, 0f);
    [Min(1f)] public float reportVerticalFov = 34f;

    [Header("Lens")]
    [Tooltip("Vertical field of view on a 9:16 screen. Narrower phones widen it so the warden keeps clear of the side edges.")]
    [Min(1f)] public float verticalFov = 33.5f;
    [Min(1f)] public float minimumHorizontalFov = 19.5f;
    [Min(0.1f)] public float blendSpeed = 3f;

    public bool ShowingTitle { get; private set; }
    public bool ShowingReport { get; private set; }
    public Vector3 ShakeOffset { get; set; }

    // ---- State (private) ---------------------------------------------------------------------------------

    Camera lens;
    float titleBlend;      // 0 = gameplay framing, 1 = title framing
    float reportBlend;     // 0 = gameplay framing, 1 = report framing

    void Awake()
    {
        lens = GetComponent<Camera>();
        titleBlend = ShowingTitle ? 1f : 0f;
        reportBlend = ShowingReport ? 1f : 0f;
        Apply();
    }

    public void ShowTitle(bool show) => ShowingTitle = show;

    public void ShowReport(bool show) => ShowingReport = show;

    void LateUpdate()
    {
        titleBlend = Mathf.MoveTowards(titleBlend, ShowingTitle ? 1f : 0f, Time.unscaledDeltaTime * blendSpeed);
        reportBlend = Mathf.MoveTowards(reportBlend, ShowingReport ? 1f : 0f, Time.unscaledDeltaTime * blendSpeed);
        Apply();
    }

    // Composes the pose: gameplay -> (title blend) -> (report blend), then applies position, rotation
    // and the aspect-corrected field of view.
    void Apply()
    {
        float title = Mathf.SmoothStep(0f, 1f, titleBlend);
        float report = Mathf.SmoothStep(0f, 1f, reportBlend);

        Vector3 position = Vector3.Lerp(gameplayPosition, titlePosition, title);
        Vector3 lookAt = Vector3.Lerp(gameplayLookAt, titleLookAt, title);
        float fov = Mathf.Lerp(verticalFov, titleVerticalFov, title);
        position = Vector3.Lerp(position, reportPosition, report);
        lookAt = Vector3.Lerp(lookAt, reportLookAt, report);
        fov = Mathf.Lerp(fov, reportVerticalFov, report);

        lens.transform.SetPositionAndRotation(position + ShakeOffset, Quaternion.LookRotation(lookAt - position));

        float aspect = lens.aspect;
        if (aspect <= 0.01f)
            return;
        float halfHorizontal = Mathf.Tan(minimumHorizontalFov * 0.5f * Mathf.Deg2Rad);
        float halfVertical = Mathf.Max(Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), halfHorizontal / aspect);
        lens.fieldOfView = 2f * Mathf.Atan(halfVertical) * Mathf.Rad2Deg;
    }
}
