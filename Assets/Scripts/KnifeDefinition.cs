// =====================================================================================================
//  LANTERN WARD - KnifeDefinition.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    The geometry contract of a sword. Gameplay never inspects a sword's mesh; it only asks this
//    component "where is your sharp point, which way does it point, how thick is it, how far does it
//    sink into the rind, how much room does the blade need?" Every generated sword prefab
//    (Ward01_IvoryThorn, Ward02_RedRook, Ward03_CinderBrand) carries one on its root, next to
//    KnifeProjectile.
//
//  HOW IT WORKS
//    - tip (optional child Transform): sits exactly on the point of the sword. If a prefab has no
//      marker, fallbackTipPosition / fallbackTipForward describe the point in the root's local space.
//    - TipPosition / TipForward / LocalTipForward: world- and local-space accessors for that point.
//    - AlignTipForward(direction): rotates the whole sword so the point looks along a direction.
//      Used at launch (aim at the tap point) and at impact (point into the surface).
//    - PlaceTipAtSurface(hitPoint, normal): seats the sword so the point lies 'embedDepth' inside the
//      rind with the blade pointing against the surface normal. This is what makes a sword "stick".
//    - collisionRadius: radius of the sphere swept in front of the point by KnifeProjectile.
//    - surfaceFootprintDegrees: angular width of the blade. RotatingTarget.IsBlocked adds the widths
//      of two swords together so neighbours can never overlap on the rind.
//
//  WHO USES IT
//    KnifeProjectile (sweep origin, every frame), RotatingTarget.TryAttachKnife (seating),
//    KnifeGameController.TryThrowAlongRay (aiming at launch), Assets/Editor/LanternWardSetup.cs
//    (adds and configures the component on each generated sword prefab).
// =====================================================================================================
using UnityEngine;

[AddComponentMenu("Knife Hit/Knife Definition")]
public sealed class KnifeDefinition : MonoBehaviour
{
    // ---- Point of the sword: a marker Transform, or local-space fallback values -----------------------
    [Tooltip("Place this marker at the sharp point of this knife prefab. Its forward axis must point out through the tip.")]
    public Transform tip;

    [Tooltip("Used when no Tip marker is assigned. Set it to the local position of this knife's point.")]
    public Vector3 fallbackTipPosition = new Vector3(0f, 0f, 0.46f);

    [Tooltip("Used when no Tip marker is assigned. This axis points from the handle through the knife point.")]
    public Vector3 fallbackTipForward = Vector3.forward;

    // ---- Physical footprint: how the point collides, how deep it seats, how wide the blade is --------------
    [Min(0.001f)] public float collisionRadius = 0.035f;
    [Min(0f)] public float embedDepth = 0.075f;
    [Tooltip("Angular radius used by the target to prevent knives with broad blades from overlapping.")]
    [Range(1f, 35f)] public float surfaceFootprintDegrees = 11f;

    // ---- Accessors: world-space point and direction, plus the direction in this sword's local space -------

    public Vector3 TipPosition => tip != null
        ? tip.position
        : transform.TransformPoint(fallbackTipPosition);

    public Vector3 TipForward => tip != null
        ? tip.forward.normalized
        : transform.TransformDirection(SafeLocalTipForward);

    public Vector3 LocalTipForward => tip != null
        ? transform.InverseTransformDirection(tip.forward).normalized
        : SafeLocalTipForward;

    Vector3 SafeLocalTipForward => fallbackTipForward.sqrMagnitude > 0.0001f
        ? fallbackTipForward.normalized
        : Vector3.forward;

    // ---- Placement: aim at launch, then seat into the surface on impact -------------------------------------

    // Rotates the sword by the shortest arc that takes its current point direction onto the wanted one.
    public void AlignTipForward(Vector3 desiredWorldDirection)
    {
        if (desiredWorldDirection.sqrMagnitude < 0.0001f)
            return;

        Quaternion correction = Quaternion.FromToRotation(TipForward, desiredWorldDirection.normalized);
        transform.rotation = correction * transform.rotation;
    }

    // Called by RotatingTarget.TryAttachKnife. Step 1: make the blade point INTO the surface (against the
    // normal). Step 2: slide the sword along so its point ends up 'embedDepth' behind the hit point.
    public void PlaceTipAtSurface(Vector3 worldHitPoint, Vector3 worldSurfaceNormal)
    {
        Vector3 normal = worldSurfaceNormal.normalized;
        AlignTipForward(-normal);

        Vector3 desiredTipPosition = worldHitPoint - normal * embedDepth;
        transform.position += desiredTipPosition - TipPosition;
    }
}
