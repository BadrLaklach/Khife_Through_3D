// =====================================================================================================
//  LANTERN WARD - BossLevelDefinition.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    One "ward": a small ScriptableObject that says which warden and which sword a level uses, how
//    many throws it allows, and which ember colour its patches burn. Three instances form the whole
//    campaign and live in Assets/Data/BossLevels:
//        Ward01_Wickjaw.asset      + Ward02_TheGrinner.asset      + Ward03_HollowCrown.asset
//    They are listed, in play order, on KnifeGameController.campaignLevels.
//
//  HOW IT IS USED
//    - KnifeGameController reads bossName / weaponName for the HUD, the intro banner and the report.
//    - SwapWard() instantiates bossPrefab and swaps knifePrefab to swordPrefab when a ward starts.
//    - ApplyWardColors() copies openPatchGlow / claimedPatchGlow onto the warden's RotatingTarget,
//      so each warden burns its own colour: orange, then coral red, then gold.
//    - knifeInventory is the number of swords for that ward (15 for 12 patches: three spare).
//    - briefing is flavour text kept with the data; the HUD shows its own fixed objective line.
//
//  COLOUR NOTE
//    The glow colours are HDR (ColorUsage shows an intensity slider). Values above 1.0 are intentional:
//    they only read as "brighter than white" to the bloom post-effect.
//
//  WHO WRITES IT
//    Assets/Editor/LanternWardSetup.cs -> GetOrCreateLevel() rewrites these fields on every rebuild.
// =====================================================================================================
using UnityEngine;

[CreateAssetMenu(fileName = "BossLevelDefinition", menuName = "Lantern Ward/Boss Level")]
public sealed class BossLevelDefinition : ScriptableObject
{
    [Header("Identity")]
    // Display names. bossName is upper-cased by the HUD; weaponName appears after "STEEL /".
    public string bossName = "Wickjaw";
    public string weaponName = "Ivory Thorn";
    [TextArea(1, 2)] public string briefing = "Claim every open patch. A repeat hit ends the run.";

    [Header("Assets")]
    // bossPrefab must have a RotatingTarget on its root; swordPrefab needs KnifeDefinition + KnifeProjectile.
    public GameObject bossPrefab;
    public GameObject swordPrefab;

    [Header("Run tuning")]
    [Min(1)] public int knifeInventory = 15;
    [Tooltip("Ember rim drawn around patches that are still open.")]
    [ColorUsage(true, true)] public Color openPatchGlow = new Color(1f, 0.26f, 0.02f, 0.6f) * 0.8f;
    [Tooltip("Ember a claimed patch keeps after it is charred. Each warden burns its own colour.")]
    [ColorUsage(true, true)] public Color claimedPatchGlow = new Color(1f, 0.27f, 0.025f) * 2.2f;
}
