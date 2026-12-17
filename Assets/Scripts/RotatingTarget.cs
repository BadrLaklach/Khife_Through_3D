// =====================================================================================================
//  LANTERN WARD - RotatingTarget.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    The warden (the pumpkin boss). One component that combines four jobs:
//      1. MOTION   : a random spin on all three axes whose speed and direction change at random
//                    intervals, so no two throws are timed the same way.
//      2. COVERAGE : the warden is split into 12 "patches" by a SphereCoverageDefinition. Each patch
//                    can be claimed exactly once.
//      3. VISUALS  : for every patch the script generates, at runtime, a fill mesh that hugs the real
//                    surface plus a glowing rim, and colours them open / claimed through material
//                    property blocks. It also draws the aim reticle under the pointer.
//      4. KNIVES   : it decides whether a sword may stick (open patch, far enough from other swords),
//                    seats it into the surface, parents it to itself so it spins with the warden, and
//                    remembers where every sword landed.
//
//  KEY IDEA - the "local normal"
//    Position on the warden is always expressed as a UNIT VECTOR in the warden's own local space: the
//    direction from the centre out to a surface point. Patch identity is the nearest cell normal,
//    sword spacing is the angle between two local normals, and visuals are built from local directions
//    and then projected onto the real mesh. Because everything is local, the warden can spin freely
//    and every patch, rim and stuck sword turns with it.
//
//  LIFECYCLE
//    Awake      : caches colliders, builds the 12 fills + rims and the reticle, picks a first spin.
//    FixedUpdate: integrates the spin and hands it to the kinematic Rigidbody (MoveRotation).
//    OnDestroy  : frees the generated meshes.
//
//  WHO USES IT
//    KnifeGameController (reset, stop, aim preview, colours), KnifeProjectile (attach / collision),
//    Assets/Editor/LanternWardSetup.cs -> CreateBossPrefab() (adds and tunes it on each warden prefab).
// =====================================================================================================
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class RotatingTarget : MonoBehaviour
{
    // Straight segments used to draw each curved rim edge. 5 edges x 6 = 30 points per pentagon.
    const int RingSegments = 6;

    // ---- COVERAGE: which patches exist, what they look like, how far above the mesh they sit ------------------
    // Colours are authored as LINEAR values with optional HDR intensity, because they are sent straight
    // to shaders through MaterialPropertyBlocks (not through the sRGB-aware UGUI colour path).

    [Header("Coverage")]
    public SphereCoverageDefinition coverageDefinition;
    public Material coverageMaterial;
    [Tooltip("Faint tint over patches that are still open. Values are linear, as the shader reads them.")]
    [ColorUsage(true)] public Color openCellColor = new Color(1f, 0.2f, 0.03f, 0.07f);
    [Tooltip("Char left where a patch has been claimed.")]
    [ColorUsage(true)] public Color coveredCellColor = new Color(0.012f, 0.006f, 0.004f, 0.94f);
    [Tooltip("Ember rim around an open patch.")]
    [ColorUsage(true, true)] public Color openPatchGlow = new Color(1f, 0.26f, 0.02f, 0.6f) * 0.8f;
    [Tooltip("Ember a claimed patch keeps after it is charred.")]
    [ColorUsage(true, true)] public Color claimedPatchGlow = new Color(1f, 0.27f, 0.025f) * 2.2f;
    [Min(0.001f)] public float localSurfaceRadius = 0.5f;
    [Min(0f)] public float surfaceOffset = 0.003f;
    [Min(0f)] public float outlineWidth = 0.0065f;

    // ---- AIM RETICLE: the small ring shown under the pointer on an open patch (red on a claimed one) -------

    [Header("Aim reticle")]
    [ColorUsage(true, true)] public Color openReticleColor = new Color(0.93f, 0.76f, 0.52f) * 1.6f;
    [ColorUsage(true, true)] public Color occupiedReticleColor = new Color(1f, 0.05f, 0.015f) * 2.2f;

    // ---- MOTION: per-axis maximum and minimum speeds (deg/s), how fast speed may change, and how long a
    //      chosen speed is kept before a new one is picked. ---------------------------------------------------

    [Header("Random multi-axis motion")]
    [Tooltip("Maximum absolute rotation speed for each local axis. Speed and direction change at random intervals.")]
    public Vector3 rotationDegreesPerSecond = new Vector3(45f, 70f, 50f);
    [Tooltip("Minimum speed on each axis. Keep values above zero for visible 3-axis movement.")]
    public Vector3 minimumRotationDegreesPerSecond = new Vector3(8f, 12f, 8f);
    [Min(1f)] public float angularAcceleration = 120f;
    [Min(0.25f)] public float minimumChangeInterval = 1.2f;
    [Min(0.25f)] public float maximumChangeInterval = 2.8f;

    // ---- KNIFE SPACING: a new sword must be at least this many degrees from every sword already in the
    //      rind. The two blades' footprints can raise that requirement (see IsBlocked). ----------------------

    [Header("Knife spacing")]
    [Range(1f, 20f)] public float minimumKnifeSeparationDegrees = 7f;

    // ---- Private state --------------------------------------------------------------------------------------

    // Every collider on this object and its children (the warden's mesh parts). Cached in Awake and
    // serialised, so it is visible on the prefab. "Owned" colliders are the only ones that count as hits.
    [SerializeField] Collider[] targetColliders = new Collider[0];
    Rigidbody targetBody;

    // Where one sword ended up: the sword itself, the local direction it points out of, and how wide
    // its blade is. Kept so IsBlocked can space later swords around it and ResetTarget can destroy them.
    struct KnifePlacement
    {
        public GameObject gameObject;
        public Vector3 localNormal;
        public float footprintDegrees;
    }

    // Shader property IDs, looked up once. The cell fills, the rims and the reticle all share one
    // material ("Rind Ink.mat", a URP Unlit shader). _BaseColor is the property that shader reads;
    // _Color and _EmissionColor are written as well so the same code also drives shaders that use
    // those names (on the Unlit material those two writes simply have no effect).
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    // Attached swords, generated meshes (to free on destroy), per-cell fill renderers, per-cell rims.
    readonly List<KnifePlacement> placements = new List<KnifePlacement>();
    readonly List<Mesh> generatedMeshes = new List<Mesh>();
    readonly List<MeshRenderer> cellRenderers = new List<MeshRenderer>();
    readonly List<LineRenderer> cellRings = new List<LineRenderer>();
    MaterialPropertyBlock propertyBlock;
    LineRenderer aimReticle;
    MaterialPropertyBlock aimReticleBlock;
    bool[] coveredCells = new bool[0];
    bool spinning = true;
    Vector3 angularVelocity;
    Vector3 targetAngularVelocity;
    Quaternion startingLocalRotation;
    float timeUntilNextChange;

    public Collider TargetCollider => targetColliders != null && targetColliders.Length > 0
        ? targetColliders[0]
        : null;
    public Vector3 ColliderCenter => transform.position;
    public int CellCount => coverageDefinition != null ? coverageDefinition.CellCount : 0;
    public int CoveredCount { get; private set; }
    public int UncoveredCount => Mathf.Max(0, CellCount - CoveredCount);
    public bool IsSpinning => spinning;
    public float SpeedScale { get; set; } = 1f;

    // =====================================================================================================
    //  LIFECYCLE
    // =====================================================================================================

    // Runs before anything else touches the warden. Order matters: colliders must be cached before
    // the visuals are built (SurfacePoint casts against them), and coverage state must exist before
    // the first cell is coloured.
    void Awake()
    {
        startingLocalRotation = transform.localRotation;
        targetBody = GetComponent<Rigidbody>();
        CacheTargetColliders();
        if (coverageDefinition == null)
            coverageDefinition = ScriptableObject.CreateInstance<SphereCoverageDefinition>();

        coverageDefinition.EnsureDefaultLayout();
        EnsureCoverageState();
        BuildCellVisuals();
        BuildAimReticle();
        angularVelocity = RandomAngularVelocity();
        ChooseNewMotionTarget();
    }

    // One physics step of the spin. Stop() sets 'spinning' false and this becomes a no-op.
    //  - Every 'timeUntilNextChange' seconds a new random angular velocity is chosen as the target.
    //  - The current velocity moves toward that target at up to 'angularAcceleration' deg/s^2.
    //  - New rotation = current * Euler(velocity * dt * SpeedScale). SpeedScale lets the controller
    //    slow the warden to a gentle turn on the title screen (0.22) or run it at full speed (1).
    //  - For a kinematic Rigidbody the rotation goes through MoveRotation so interpolation and
    //    continuous collision detection stay correct; otherwise the transform is written directly.
    void FixedUpdate()
    {
        if (!spinning)
            return;

        float deltaTime = Time.fixedDeltaTime;
        timeUntilNextChange -= deltaTime;
        if (timeUntilNextChange <= 0f)
            ChooseNewMotionTarget();

        float maxSpeedChange = angularAcceleration * deltaTime;
        angularVelocity.x = Mathf.MoveTowards(angularVelocity.x, targetAngularVelocity.x, maxSpeedChange);
        angularVelocity.y = Mathf.MoveTowards(angularVelocity.y, targetAngularVelocity.y, maxSpeedChange);
        angularVelocity.z = Mathf.MoveTowards(angularVelocity.z, targetAngularVelocity.z, maxSpeedChange);
        Quaternion nextLocalRotation = transform.localRotation * Quaternion.Euler(angularVelocity * (deltaTime * SpeedScale));
        if (targetBody != null && targetBody.isKinematic)
        {
            Quaternion nextWorldRotation = transform.parent != null
                ? transform.parent.rotation * nextLocalRotation
                : nextLocalRotation;
            targetBody.MoveRotation(nextWorldRotation);
        }
        else
        {
            transform.localRotation = nextLocalRotation;
        }
    }

    // =====================================================================================================
    //  COORDINATE HELPERS: world <-> the warden's local space
    // =====================================================================================================

    public Vector3 ToLocalSurfaceNormal(Vector3 worldNormal)
    {
        return transform.InverseTransformDirection(worldNormal).normalized;
    }

    // Takes a world POINT (a physics hit) and returns the direction from the warden's centre to that
    // point, in local space: the "local normal" that identifies a patch everywhere else.
    public Vector3 ToLocalSurfaceDirection(Vector3 worldPoint)
    {
        return transform.InverseTransformPoint(worldPoint).normalized;
    }

    // =====================================================================================================
    //  COLLIDER HELPERS: which colliders belong to the warden, and where a direction meets its surface
    // =====================================================================================================

    // True only for the warden's own colliders. KnifeProjectile uses this to ignore everything else.
    public bool OwnsCollider(Collider candidate)
    {
        if (candidate == null || targetColliders == null)
            return false;
        for (int i = 0; i < targetColliders.Length; i++)
            if (targetColliders[i] == candidate)
                return true;
        return false;
    }

    // Casts a ray against each owned collider (Collider.Raycast sees ONLY that collider) and returns
    // the closest hit. Used for aiming, the pointer preview and for placing the patch visuals.
    public bool RaycastTarget(Ray ray, float maxDistance, out RaycastHit closestHit)
    {
        closestHit = default;
        bool found = false;
        float closestDistance = maxDistance;
        if (targetColliders == null)
            return false;

        for (int i = 0; i < targetColliders.Length; i++)
        {
            Collider candidate = targetColliders[i];
            if (candidate == null || !candidate.enabled || !candidate.Raycast(ray, out RaycastHit hit, closestDistance))
                continue;
            closestHit = hit;
            closestDistance = hit.distance;
            found = true;
        }

        return found;
    }

    // Maps a local direction to a real point on the mesh: start far outside along that direction and
    // cast toward the centre. The first hit is the surface point; its normal is returned too.
    // This is why the patch fills follow the carved, bumpy pumpkin instead of a perfect sphere.
    bool TryProjectDirection(Vector3 localDirection, out Vector3 worldPoint, out Vector3 worldNormal)
    {
        worldPoint = default;
        worldNormal = default;
        if (targetColliders == null || targetColliders.Length == 0 || localDirection.sqrMagnitude < 0.0001f)
            return false;

        Vector3 worldDirection = transform.TransformDirection(localDirection.normalized).normalized;
        Bounds bounds = GetCombinedColliderBounds();
        float rayDistance = bounds.extents.magnitude + 1f;
        Ray ray = new Ray(ColliderCenter + worldDirection * rayDistance, -worldDirection);
        if (!RaycastTarget(ray, rayDistance * 2f, out RaycastHit hit))
            return false;

        worldPoint = hit.point;
        worldNormal = hit.normal.normalized;
        return true;
    }

    // World-space bounding box around all owned colliders.
    Bounds GetCombinedColliderBounds()
    {
        bool initialized = false;
        Bounds bounds = new Bounds(ColliderCenter, Vector3.one * localSurfaceRadius * 2f);
        if (targetColliders == null)
            return bounds;

        for (int i = 0; i < targetColliders.Length; i++)
        {
            Collider candidate = targetColliders[i];
            if (candidate == null || !candidate.enabled)
                continue;
            if (!initialized)
            {
                bounds = candidate.bounds;
                initialized = true;
            }
            else
            {
                bounds.Encapsulate(candidate.bounds);
            }
        }

        return bounds;
    }

    void CacheTargetColliders()
    {
        targetColliders = GetComponentsInChildren<Collider>(true);
    }

    // =====================================================================================================
    //  CELL QUERIES: which patch is this, is it taken, how crowded is the neighbourhood
    // =====================================================================================================

    public int FindCell(Vector3 localSurfaceNormal)
    {
        return coverageDefinition != null ? coverageDefinition.FindNearestCell(localSurfaceNormal) : -1;
    }

    public bool IsCellCovered(int cellIndex)
    {
        return cellIndex >= 0 && cellIndex < coveredCells.Length && coveredCells[cellIndex];
    }

    // How far the collider extends along a world direction (half-size of its box projected on the
    // direction). KnifeProjectile uses it to size its maximum travel distance.
    public float ProjectedColliderExtent(Vector3 worldDirection)
    {
        if (TargetCollider == null)
        {
            Vector3 scale = transform.lossyScale;
            return localSurfaceRadius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        }

        Vector3 extent = GetCombinedColliderBounds().extents;
        Vector3 direction = worldDirection.normalized;
        return Mathf.Abs(direction.x) * extent.x
            + Mathf.Abs(direction.y) * extent.y
            + Mathf.Abs(direction.z) * extent.z;
    }

    // True when a sword may NOT land on this direction, for either reason:
    //   a) the patch there is already claimed, or
    //   b) an attached sword is closer than the required angle. The requirement is the larger of the
    //      fixed minimum separation and half the sum of the two blades' footprints, so a broad blade
    //      pushes its neighbours further away than a thin one.
    public bool IsBlocked(Vector3 localSurfaceNormal, float footprintDegrees = 0f)
    {
        int cellIndex = FindCell(localSurfaceNormal);
        if (IsCellCovered(cellIndex))
            return true;

        foreach (KnifePlacement placement in placements)
        {
            float requiredSeparation = Mathf.Max(minimumKnifeSeparationDegrees,
                (placement.footprintDegrees + footprintDegrees) * 0.5f);
            if (Vector3.Angle(localSurfaceNormal, placement.localNormal) < requiredSeparation)
                return true;
        }

        return false;
    }

    // =====================================================================================================
    //  KNIFE ATTACHMENT
    // =====================================================================================================

    // Called by KnifeProjectile at the moment of contact. Refuses (returns false, changes nothing) if
    // the sword is null or the spot is blocked; otherwise:
    //   1. seats the sword so its point is embedded and its blade faces into the surface,
    //   2. stops and clears the flight trail,
    //   3. parents the sword to the warden (keeping its world pose) so it spins along from now on,
    //   4. records the placement for the spacing check and for reset.
    // 'cellIndex' always receives the patch the hit landed in. NOTE: this method does NOT claim the
    // patch; KnifeGameController does that through MarkCellCovered after a successful attach.
    public bool TryAttachKnife(GameObject knife, Vector3 localSurfaceNormal,
        Vector3 worldHitPoint, Vector3 worldSurfaceNormal, float footprintDegrees, out int cellIndex)
    {
        cellIndex = FindCell(localSurfaceNormal);
        if (knife == null || cellIndex < 0 || IsBlocked(localSurfaceNormal, footprintDegrees))
            return false;

        KnifeDefinition definition = knife.GetComponent<KnifeDefinition>();
        if (definition == null)
            definition = knife.AddComponent<KnifeDefinition>();
        definition.PlaceTipAtSurface(worldHitPoint, worldSurfaceNormal);

        TrailRenderer trail = knife.GetComponent<TrailRenderer>();
        if (trail != null)
        {
            trail.emitting = false;
            trail.Clear();
        }

        knife.transform.SetParent(transform, true);
        placements.Add(new KnifePlacement
        {
            gameObject = knife,
            localNormal = localSurfaceNormal.normalized,
            footprintDegrees = Mathf.Max(0f, footprintDegrees)
        });
        return true;
    }

    // =====================================================================================================
    //  COVERAGE STATE: claiming, clearing and freezing the warden
    // =====================================================================================================

    // Claims one patch. Returns false if the index is out of range or the patch is already claimed
    // (which is the game's "bad cut" rule). On success it chars the fill and starts the rim pulse.
    public bool MarkCellCovered(int cellIndex)
    {
        EnsureCoverageState();
        if (cellIndex < 0 || cellIndex >= coveredCells.Length || coveredCells[cellIndex])
            return false;

        coveredCells[cellIndex] = true;
        CoveredCount++;
        SetCellVisual(cellIndex, true);
        StartCoroutine(PulseCell(cellIndex));
        return true;
    }

    // =====================================================================================================
    //  AIM PREVIEW: the reticle shown under the pointer
    // =====================================================================================================

    // Puts the reticle on the surface along 'localSurfaceNormal' (lifted slightly so it does not
    // z-fight the rind) and colours it by whether that patch is already claimed.
    public void ShowAimPreview(Vector3 localSurfaceNormal, bool occupied)
    {
        if (aimReticle == null || localSurfaceNormal.sqrMagnitude < 0.0001f)
            return;

        if (!TryProjectDirection(localSurfaceNormal, out Vector3 point, out Vector3 normal))
        {
            aimReticle.enabled = false;
            return;
        }

        Vector3 localNormal = transform.InverseTransformDirection(normal).normalized;
        aimReticle.transform.localPosition = transform.InverseTransformPoint(point + normal * (surfaceOffset + 0.012f));
        aimReticle.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, localNormal);
        Color color = occupied ? occupiedReticleColor : openReticleColor;
        if (aimReticleBlock == null)
            aimReticleBlock = new MaterialPropertyBlock();
        aimReticleBlock.SetColor(BaseColorId, color);
        aimReticleBlock.SetColor(ColorId, color);
        aimReticleBlock.SetColor(EmissionColorId, color * 0.8f);
        aimReticle.SetPropertyBlock(aimReticleBlock);
        aimReticle.enabled = true;
    }

    public void HideAimPreview()
    {
        if (aimReticle != null)
            aimReticle.enabled = false;
    }

    // Brings the warden back to a fresh state for a new run: resumes spinning, restores the rotation
    // it was given in the scene, picks a new spin, destroys every attached sword, and clears all
    // coverage + visuals (including any pulse that was mid-animation).
    public void ResetTarget()
    {
        spinning = true;
        if (targetBody != null && targetBody.isKinematic)
        {
            Quaternion startWorldRotation = transform.parent != null
                ? transform.parent.rotation * startingLocalRotation
                : startingLocalRotation;
            targetBody.rotation = startWorldRotation;
        }
        else
        {
            transform.localRotation = startingLocalRotation;
        }
        angularVelocity = RandomAngularVelocity();
        ChooseNewMotionTarget();

        for (int i = 0; i < placements.Count; i++)
        {
            if (placements[i].gameObject != null)
                Destroy(placements[i].gameObject);
        }
        placements.Clear();

        EnsureCoverageState();
        for (int i = 0; i < coveredCells.Length; i++)
        {
            coveredCells[i] = false;
            SetCellVisual(i, false);
            if (i < cellRenderers.Count && cellRenderers[i] != null)
                cellRenderers[i].transform.localScale = Vector3.one;
        }
        CoveredCount = 0;
    }

    // Freezes the spin in place (used when a run ends, so the warden holds still under the report).
    public void Stop() => spinning = false;

    // Keeps the 'coveredCells' array the same length as the coverage layout.
    void EnsureCoverageState()
    {
        int count = coverageDefinition != null ? coverageDefinition.CellCount : 0;
        if (coveredCells.Length == count)
            return;

        coveredCells = new bool[count];
        CoveredCount = 0;
    }

    // =====================================================================================================
    //  VISUAL CONSTRUCTION (once, in Awake)
    //  All visuals are built in the warden's LOCAL space: the children below are created with
    //  SetParent(transform, false), and every vertex / point is converted back from world space by
    //  SurfacePoint. So they rotate with the warden without any per-frame work.
    // =====================================================================================================

    // Returns a LOCAL point on the warden for a local direction: the real surface point (via a ray
    // cast) lifted by 'lift', or a plain sphere of 'localSurfaceRadius' if the ray misses.
    Vector3 SurfacePoint(Vector3 direction, float lift)
    {
        if (TryProjectDirection(direction, out Vector3 surfacePoint, out Vector3 surfaceNormal))
            return transform.InverseTransformPoint(surfacePoint + surfaceNormal * lift);
        return direction.normalized * (localSurfaceRadius + lift);
    }

    // Creates, for each patch, two children under the warden:
    //   "Coverage Cell NN"  MeshFilter + MeshRenderer : the fill (see BuildCellMesh)
    //   "Coverage Ring NN"  LineRenderer             : the rim    (see BuildCellRing)
    // Both use the one shared coverage material and are coloured through property blocks. Runs once;
    // guarded by cellRenderers.Count so a second Awake can never duplicate them.
    void BuildCellVisuals()
    {
        if (coverageMaterial == null || coverageDefinition == null || cellRenderers.Count > 0)
            return;

        propertyBlock = new MaterialPropertyBlock();
        for (int i = 0; i < coverageDefinition.CellCount; i++)
        {
            Vector3[] polygon = coverageDefinition.GetCellPolygon(i);
            if (polygon.Length < 3)
            {
                Debug.LogWarning($"Coverage cell {i} has fewer than three polygon corners and will not render.", this);
                cellRenderers.Add(null);
                cellRings.Add(null);
                continue;
            }

            var cell = new GameObject($"Coverage Cell {i + 1:00}");
            cell.transform.SetParent(transform, false);
            cell.layer = gameObject.layer;
            var filter = cell.AddComponent<MeshFilter>();
            var renderer = cell.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = coverageMaterial;
            filter.sharedMesh = BuildCellMesh(i, polygon);
            cellRenderers.Add(renderer);
            cellRings.Add(BuildCellRing(i, polygon));
            SetCellVisual(i, false);
        }
    }

    // The rim of one patch: a closed LineRenderer that follows the patch's polygon. Each polygon edge
    // is subdivided into RingSegments slerped steps and every step is projected onto the real surface
    // and lifted slightly above the fill, so the rim reads as a line of light drawn on the rind.
    // alignment = View makes the flat ribbon always face the camera.
    LineRenderer BuildCellRing(int index, Vector3[] polygon)
    {
        var ringObject = new GameObject($"Coverage Ring {index + 1:00}");
        ringObject.transform.SetParent(transform, false);
        ringObject.layer = gameObject.layer;
        LineRenderer ring = ringObject.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.alignment = LineAlignment.View;
        ring.positionCount = polygon.Length * RingSegments;
        ring.startWidth = outlineWidth;
        ring.endWidth = outlineWidth;
        ring.numCornerVertices = 2;
        ring.numCapVertices = 2;
        ring.sharedMaterial = coverageMaterial;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;

        int position = 0;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector3 from = polygon[i];
            Vector3 to = polygon[(i + 1) % polygon.Length];
            for (int segment = 0; segment < RingSegments; segment++)
            {
                Vector3 direction = Vector3.Slerp(from, to, segment / (float)RingSegments);
                ring.SetPosition(position++, SurfacePoint(direction, surfaceOffset + 0.0015f));
            }
        }
        return ring;
    }

    // A single ring of 40 points (radius 0.07) in local space, hidden until ShowAimPreview moves it.
    // It is parented to the warden but repositioned every frame while visible, so it stays under the
    // pointer even while the warden turns.
    void BuildAimReticle()
    {
        if (aimReticle != null)
            return;

        var reticleObject = new GameObject("Aim Reticle");
        reticleObject.transform.SetParent(transform, false);
        aimReticle = reticleObject.AddComponent<LineRenderer>();
        aimReticle.useWorldSpace = false;
        aimReticle.loop = true;
        aimReticle.alignment = LineAlignment.TransformZ;
        aimReticle.positionCount = 40;
        aimReticle.startWidth = 0.012f;
        aimReticle.endWidth = 0.012f;
        aimReticle.numCornerVertices = 2;
        aimReticle.numCapVertices = 2;
        aimReticle.sharedMaterial = coverageMaterial;
        aimReticle.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        aimReticle.receiveShadows = false;

        const float ringRadius = 0.07f;
        for (int i = 0; i < aimReticle.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / aimReticle.positionCount;
            aimReticle.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, Mathf.Sin(angle) * ringRadius, 0f));
        }
        aimReticle.enabled = false;
    }

    // Builds the fill of one patch as a mesh in LOCAL space.
    //  A pentagon has 5 corners, so it is split into 5 triangular "wedges" (centre, corner, corner).
    //  Each wedge becomes a triangular lattice with 'subdivisions' rows: row r holds r+1 points, and
    //  each point's direction is found by two spherical interpolations (centre -> edge, and along the
    //  edge between the two corners). Every direction is then projected onto the real surface and
    //  lifted by surfaceOffset. The corners are pulled 0.4% toward the centre, which leaves a hair of
    //  daylight between neighbouring patches so the rims read as separate lines.
    //  Normals point straight away from the centre (the shader is Unlit, so this only matters for
    //  anything that later reads them).
    Mesh BuildCellMesh(int index, Vector3[] polygon)
    {
        const int subdivisions = 5;
        Vector3 center = coverageDefinition.GetCellNormal(index);
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int wedge = 0; wedge < polygon.Length; wedge++)
        {
            Vector3 cornerA = Vector3.Slerp(polygon[wedge], center, 0.004f).normalized;
            Vector3 cornerB = Vector3.Slerp(polygon[(wedge + 1) % polygon.Length], center, 0.004f).normalized;
            int start = vertices.Count;
            for (int row = 0; row <= subdivisions; row++)
            {
                for (int column = 0; column <= row; column++)
                {
                    float across = row == 0 ? 0f : column / (float)row;
                    Vector3 edge = Vector3.Slerp(cornerA, cornerB, across);
                    Vector3 direction = Vector3.Slerp(center, edge, row / (float)subdivisions).normalized;
                    vertices.Add(SurfacePoint(direction, surfaceOffset));
                }
            }

            for (int row = 0; row < subdivisions; row++)
            {
                for (int column = 0; column <= row; column++)
                {
                    int current = start + row * (row + 1) / 2 + column;
                    int next = start + (row + 1) * (row + 2) / 2 + column;
                    triangles.Add(current);
                    triangles.Add(next);
                    triangles.Add(next + 1);

                    if (column < row)
                    {
                        triangles.Add(current);
                        triangles.Add(next + 1);
                        triangles.Add(current + 1);
                    }
                }
            }
        }

        var mesh = new Mesh { name = $"Coverage Cell Mesh {index + 1:00}" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        var normals = new Vector3[vertices.Count];
        for (int i = 0; i < vertices.Count; i++)
            normals[i] = vertices[i].normalized;
        mesh.SetNormals(normals);
        mesh.RecalculateBounds();
        generatedMeshes.Add(mesh);
        return mesh;
    }

    // =====================================================================================================
    //  VISUAL STATE
    // =====================================================================================================

    // Colours one patch. All 12 fills share ONE material, so the colour goes into a
    // MaterialPropertyBlock per renderer instead of into the material.
    //  - Fill : the char colour when covered, a faint tint when open.
    //  - Rim  : the patch's glow colour (claimed or open), multiplied by 'glowBoost'. These are HDR
    //           values above 1.0, which is what makes the rim bloom.
    //  'glowBoost' > 1 is only used by PulseCell to flare the rim for a moment.
    void SetCellVisual(int index, bool covered, float glowBoost = 1f)
    {
        if (index < 0 || index >= cellRenderers.Count)
            return;

        if (propertyBlock == null)
            propertyBlock = new MaterialPropertyBlock();

        Color fill = covered ? coveredCellColor : openCellColor;
        propertyBlock.SetColor(BaseColorId, fill);
        propertyBlock.SetColor(ColorId, fill);
        propertyBlock.SetColor(EmissionColorId, covered ? claimedPatchGlow * (0.05f * glowBoost) : Color.black);
        if (cellRenderers[index] != null)
            cellRenderers[index].SetPropertyBlock(propertyBlock);

        if (index < cellRings.Count && cellRings[index] != null)
        {
            Color rim = (covered ? claimedPatchGlow * glowBoost : openPatchGlow);
            propertyBlock.SetColor(BaseColorId, rim);
            propertyBlock.SetColor(ColorId, rim);
            propertyBlock.SetColor(EmissionColorId, rim * 0.8f);
            cellRings[index].SetPropertyBlock(propertyBlock);
        }
    }

    // The "just claimed" feedback: for 0.34 s the fill swells up to 5% and the rim starts at 4.5x its
    // brightness and settles at 1x. It stops itself early if the patch gets un-claimed (a reset).
    IEnumerator PulseCell(int index)
    {
        Renderer fill = index >= 0 && index < cellRenderers.Count ? cellRenderers[index] : null;
        Transform cell = fill != null ? fill.transform : null;

        const float duration = 0.34f;
        float elapsed = 0f;
        while (elapsed < duration && IsCellCovered(index))
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            if (cell != null)
                cell.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(t * Mathf.PI));
            SetCellVisual(index, true, Mathf.Lerp(4.5f, 1f, t));
            yield return null;
        }
        if (cell != null)
            cell.localScale = Vector3.one;
        if (IsCellCovered(index))
            SetCellVisual(index, true);
    }

    // =====================================================================================================
    //  MOTION: picking speeds
    // =====================================================================================================

    // Picks the next target velocity and when it will change again (a random interval).
    void ChooseNewMotionTarget()
    {
        targetAngularVelocity = RandomAngularVelocity();
        float minInterval = Mathf.Max(0.25f, minimumChangeInterval);
        float maxInterval = Mathf.Max(minInterval, maximumChangeInterval);
        timeUntilNextChange = Random.Range(minInterval, maxInterval);
    }

    // One signed speed per local axis, each between its own minimum and maximum.
    Vector3 RandomAngularVelocity()
    {
        return new Vector3(
            RandomSignedSpeed(minimumRotationDegreesPerSecond.x, rotationDegreesPerSecond.x),
            RandomSignedSpeed(minimumRotationDegreesPerSecond.y, rotationDegreesPerSecond.y),
            RandomSignedSpeed(minimumRotationDegreesPerSecond.z, rotationDegreesPerSecond.z));
    }

    static float RandomSignedSpeed(float minimum, float maximum)
    {
        float minMagnitude = Mathf.Max(1f, Mathf.Abs(minimum));
        float maxMagnitude = Mathf.Max(minMagnitude, Mathf.Abs(maximum));
        float speed = Random.Range(minMagnitude, maxMagnitude);
        return Random.value < 0.5f ? -speed : speed;
    }

    // The coverage meshes are created at runtime, so they are not assets and must be freed by hand.
    void OnDestroy()
    {
        for (int i = 0; i < generatedMeshes.Count; i++)
        {
            if (generatedMeshes[i] != null)
                Destroy(generatedMeshes[i]);
        }
    }
}
