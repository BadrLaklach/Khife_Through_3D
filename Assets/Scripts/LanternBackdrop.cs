// =====================================================================================================
//  LANTERN WARD - LanternBackdrop.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    The "lantern" of the title. A single light level from 0 (soot dark) to 1 (fully lit) brightens
//    three things together as patches are claimed, and flickers like a real wick while doing so:
//      - glow         : the large additive quad behind the warden  ("Ward Glow")
//      - pool         : the additive pool of light under the warden ("Ground Pool")
//      - lanternLight : a point light in front of the warden       ("Wick Light")
//    It is the game's progress bar in disguise: KnifeGameController raises the level after every claim
//    (on a power curve, see its CoverageLevel property) and sets it to 1 on a win.
//
//  HOW IT WORKS
//    - SetLevel(value) only records a target. Update() eases the actual 'level' toward it at
//      'responseSpeed' units per second, so brightening is always a smooth ramp, never a jump.
//    - Each element's colour is lerped between a 'dim' and a 'lit' HDR colour. Values above 1.0 push
//      into bloom, which is what makes the halo read as light rather than paint.
//    - Flicker: two Perlin noise samples (one slow, one fast) modulate brightness by up to
//      +/- flickerAmount. A random seed per instance stops two backdrops flickering in step.
//    - The two quads share one material ("Lantern Glow.mat"), so colours are pushed through a
//      MaterialPropertyBlock instead of material instances: no duplicated materials, nothing to clean up.
//    - Timing detail: the ease uses unscaled time (so it still settles while paused) but the flicker
//      samples Time.time (so the flicker itself freezes while paused).
//
//  WHO USES IT
//    KnifeGameController (SetLevel), Assets/Editor/LanternWardSetup.cs -> CreateBackdrop() (creates the
//    object, the two quads and the light, and wires the three references).
// =====================================================================================================
using UnityEngine;

public sealed class LanternBackdrop : MonoBehaviour
{
    // ---- Scene references (wired by the editor builder) ----------------------------------------------------

    [Tooltip("Additive quad behind the warden. Its warmth follows the lantern level.")]
    public Renderer glow;
    [Tooltip("Additive pool under the warden, as if its light fell on the ground.")]
    public Renderer pool;
    [Tooltip("Point light in front of the warden. It flickers like a wick and brightens with the level.")]
    public Light lanternLight;

    // ---- Look: the two ends of the ramp. HDR colours; above 1.0 means "push into bloom". -------------------
    [ColorUsage(true, true)] public Color dimGlow = new Color(0.22f, 0.04f, 0.01f);
    [ColorUsage(true, true)] public Color litGlow = new Color(1.25f, 0.46f, 0.12f);
    [ColorUsage(true, true)] public Color dimPool = new Color(0.18f, 0.04f, 0.01f);
    [ColorUsage(true, true)] public Color litPool = new Color(1.05f, 0.4f, 0.1f);
    public float dimLight = 0.3f;
    public float litLight = 1.2f;
    [Min(0.1f)] public float responseSpeed = 2.2f;
    [Range(0f, 0.6f)] public float flickerAmount = 0.24f;

    // ---- State (private) -------------------------------------------------------------------------------------

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    MaterialPropertyBlock block;
    float level;          // the value currently shown
    float targetLevel;    // the value asked for through SetLevel
    float noiseSeed;

    public float Level => level;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        noiseSeed = Random.value * 100f;
    }

    public void SetLevel(float value) => targetLevel = Mathf.Clamp01(value);

    // Per frame: ease toward the target level, compute a flicker factor, apply both to all three elements.
    void Update()
    {
        level = Mathf.MoveTowards(level, targetLevel, Time.unscaledDeltaTime * responseSpeed);
        float noise = Mathf.PerlinNoise(Time.time * 1.7f, noiseSeed) * 0.7f + Mathf.PerlinNoise(Time.time * 6.1f, noiseSeed + 31f) * 0.3f;
        float pulse = 1f + (noise - 0.5f) * 2f * flickerAmount;

        if (glow != null)
        {
            block.SetColor(BaseColorId, Color.Lerp(dimGlow, litGlow, level) * pulse);
            glow.SetPropertyBlock(block);
        }
        if (pool != null)
        {
            block.SetColor(BaseColorId, Color.Lerp(dimPool, litPool, level) * pulse);
            pool.SetPropertyBlock(block);
        }
        if (lanternLight != null)
            lanternLight.intensity = Mathf.Lerp(dimLight, litLight, level) * pulse;
    }
}
