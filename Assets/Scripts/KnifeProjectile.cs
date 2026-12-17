// =====================================================================================================
//  LANTERN WARD - KnifeProjectile.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    Moves one thrown sword from the launch point to the warden and decides what kind of contact it
//    made: a clean hit in an open patch, a collision (the patch was already claimed, or the blade is
//    too close to a sword already in the rind), or a miss. It reports the outcome to
//    KnifeGameController and then stops. It sits on the root of every sword prefab next to
//    KnifeDefinition, which supplies the point it sweeps from.
//
//  HOW IT WORKS (one Update per frame while in flight)
//    1. Travel distance for this frame: the sword starts at 'launchSpeed' and eases up to 'speed' over
//       'accelerationTime', multiplied by the frame's delta time.
//    2. Sweep: Physics.SphereCast from the sword's TIP along flightDirection, for that distance plus a
//       small margin. The sphere radius is KnifeDefinition.collisionRadius.
//    3. The sweep only counts if the first thing it touches is one of the target's OWN colliders
//       (target.OwnsCollider). Anything else is ignored and flown through, so scenery can never stop
//       a sword and two swords in flight cannot block each other.
//    4. On a valid contact: map the hit point to a patch and ask the target to attach the sword.
//         - attached -> game.RegisterHit(cell, point, normal). The sword stays in the scene as a child
//                       of the warden; this component goes dormant ('resolved').
//         - refused  -> game.RegisterCollision(...). The sword destroys itself.
//    5. If nothing was hit: advance the transform, roll the sword about its long axis for show, and
//       give up once 'maximumTravelDistance' has been covered: game.RegisterMiss(), then destroy.
//    While the run is not in the Playing state (paused, won, lost) the sword simply freezes.
//
//  WHO USES IT
//    KnifeGameController.TryThrowAlongRay (creates it, calls Initialize, tracks it as the active
//    projectile), Assets/Editor/LanternWardSetup.cs (tunes the fields on each generated sword prefab).
// =====================================================================================================
using UnityEngine;

[RequireComponent(typeof(KnifeDefinition))]
public sealed class KnifeProjectile : MonoBehaviour
{
    // ---- Tuning (set per sword prefab by the editor builder) ----------------------------------------------

    [Min(0.1f)] public float speed = 23f;
    [Min(0f)] public float launchSpeed = 9f;
    [Min(0f)] public float accelerationTime = 0.11f;
    [Min(0f)] public float rollDegreesPerSecond = 720f;
    public LayerMask targetLayers = ~0;

    // ---- Handed in by the controller at launch ------------------------------------------------------------
    public RotatingTarget target { get; private set; }
    public KnifeGameController game { get; private set; }
    public Vector3 flightDirection { get; private set; } = Vector3.forward;

    // ---- Flight bookkeeping (private) ----------------------------------------------------------------------
    KnifeDefinition knifeDefinition;
    bool resolved;
    float age;
    float travelledDistance;
    float maximumTravelDistance;

    void Awake()
    {
        knifeDefinition = GetComponent<KnifeDefinition>();
    }

    // Called by KnifeGameController.TryThrowAlongRay right after the sword is aimed.
    // 'maximumTravelDistance' = distance to the warden's centre + the collider's extent along the
    // flight direction + a margin: far enough to reach any point of the surface, near enough that a
    // sword aimed past the warden is declared a miss quickly.
    public void Initialize(RotatingTarget newTarget, KnifeGameController gameController, Vector3 direction)
    {
        target = newTarget;
        game = gameController;
        flightDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
        if (knifeDefinition == null)
            knifeDefinition = GetComponent<KnifeDefinition>();

        float distance = target != null ? Vector3.Distance(knifeDefinition.TipPosition, target.ColliderCenter) : 4f;
        float extent = target != null ? target.ProjectedColliderExtent(flightDirection) : 1f;
        maximumTravelDistance = distance + extent + 0.75f;
    }

    void Update()
    {
        if (resolved || target == null || game == null || knifeDefinition == null || game.State != KnifeGameController.RunState.Playing)
            return;

        float deltaTime = Time.deltaTime;
        age += deltaTime;
        float acceleration = accelerationTime <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, age / accelerationTime);
        float stepDistance = Mathf.Lerp(launchSpeed, speed, acceleration) * deltaTime;
        if (stepDistance <= 0f)
            return;

        if (Physics.SphereCast(knifeDefinition.TipPosition, knifeDefinition.collisionRadius, flightDirection,
                out RaycastHit hit, stepDistance + 0.002f, targetLayers, QueryTriggerInteraction.Ignore)
            && target.OwnsCollider(hit.collider))
        {
            Vector3 localDirection = target.ToLocalSurfaceDirection(hit.point);
            int hitCell = target.FindCell(localDirection);
            bool hitOccupiedRegion = target.IsCellCovered(hitCell);
            bool attached = target.TryAttachKnife(gameObject, localDirection, hit.point, hit.normal,
                knifeDefinition.surfaceFootprintDegrees, out int cellIndex);
            resolved = true;

            if (!attached)
            {
                game.RegisterCollision(hitOccupiedRegion, hit.point, hit.normal);
                Destroy(gameObject);
                return;
            }

            game.RegisterHit(cellIndex, hit.point, hit.normal);
            return;
        }

        transform.position += flightDirection * stepDistance;
        travelledDistance += stepDistance;
        transform.Rotate(knifeDefinition.LocalTipForward, rollDegreesPerSecond * deltaTime, Space.Self);

        if (travelledDistance >= maximumTravelDistance)
        {
            resolved = true;
            game.RegisterMiss();
            Destroy(gameObject);
        }
    }
}
