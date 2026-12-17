// =====================================================================================================
//  LANTERN WARD - LanternWardSetup.cs  (editor-only: lives in the Editor folder, never in a build)
//  ---------------------------------------------------------------------------------------------------
//  WHAT THIS FILE IS
//    The generator of the whole game. The scene, the six gameplay prefabs, the two particle prefabs,
//    the level assets, the coverage asset, the materials, every UI sprite and the app icon are built
//    from this one file. Apart from the imported art kits, nothing in the demo is hand-placed.
//
//  HOW TO RUN IT
//    Unity menu: Tools > Lantern Ward > Rebuild Campaign Scene
//    (Tools > Knife Hit > Create MVP Scene, in KnifeHitSetup.cs, calls the very same method.)
//    It can be re-run: every asset found at its expected path is reused and only its settings are
//    rewritten. The scene, however, is REPLACED, so hand-made edits in SampleScene are lost. Tune
//    values here, or edit the saved scene and do not run the generator again.
//
//  THE PIPELINE (CreateScene, in order - each step is a method further down)
//      1. Folders, font and shaders
//      2. Data and generated textures ... GetOrCreateCoverage, GetTexture
//      3. Materials ................... GetCoverageMaterial, GetOrCreatePumpkinMaterial,
//                                        GetOrCreateMaterial, ConfigureTrailMaterial,
//                                        ConfigureAdditiveMaterial
//      4. Render pipelines ............ ConfigurePipelines
//      5. Wardens, swords, levels ..... CreateBossPrefab, CreateSwordPrefab, GetOrCreateLevel
//      6. Texture size caps ........... CapTextureSizes
//      7. Particle prefabs ............ CreateImpactPrefab, CreateVictoryPrefab
//      8. Post-processing profile ..... GetOrCreateVolumeProfile
//      9. The scene ................... CreateCamera, CreateLighting, CreateGlobalVolume,
//                                        CreateBackdrop, CreateAshDrift, the first warden, the
//                                        launcher, the impact light, CreateCanvas, BuildHud, the
//                                        controller and its button hooks, CreateInputEventSystem
//     10. Save ........................ AddSceneToBuildSettings, SaveScene, SaveAssets
//     11. Player settings ............. ApplyDemoSettings, WriteAppIcon
//
//  SECTIONS IN THIS FILE
//      A. Paths, constants, palette and the HUD reference bundle
//      B. Entry point and player-facing settings
//      C. Assets: coverage, boss prefab, sword prefab, level asset
//      D. Materials and render pipelines
//      E. Post-processing profile
//      F. Scene objects: camera, lights, volume, backdrop, particles
//      G. HUD: canvas and the five screens
//      H. UI layout helpers
//      I. Generated art: sprites, textures and signed-distance shapes
//      J. Small utilities
//
//  HOW THE HUD IS BUILT
//    No prefab and no hand layout: BuildHud creates every RectTransform, Image, TextMeshProUGUI and
//    Button from code, in draw order (first child is drawn first), and returns them in a HudReferences
//    bundle. The canvas scales a 1080 x 1920 design to any portrait screen (see CreateCanvas).
// =====================================================================================================
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class LanternWardSetup
{
    // =====================================================================================================
    //  A. PATHS, CONSTANTS, PALETTE AND THE HUD REFERENCE BUNDLE
    // =====================================================================================================

    // Every asset the generator reads or writes, by path.
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string PrefabFolder = "Assets/Prefabs";
    const string BossFolder = PrefabFolder + "/Bosses";
    const string WeaponFolder = PrefabFolder + "/Weapons";
    const string DataFolder = "Assets/Data/BossLevels";
    const string MaterialFolder = "Assets/KnifeHitMaterials";
    const string PumpkinMaterialPath = MaterialFolder + "/Lantern Rind.mat";
    const string SwordMaterialFolder = MaterialFolder + "/SwordURP";
    const string PumpkinFolder = "Assets/Scary Pumpkins Kit/Prefab";
    const string PumpkinAlbedoPath = "Assets/Scary Pumpkins Kit/Textures/T_PumpkinKit_BaseColor_Utility - sRGB - Texture.png";
    const string PumpkinNormalPath = "Assets/Scary Pumpkins Kit/Textures/T_PumpkinKit_Normal_Utility - Raw.png";
    const string PumpkinEmissivePath = "Assets/Scary Pumpkins Kit/Textures/T_PumpkinKit_Emissive_Utility - Raw.png";
    const string SwordFolder = "Assets/Blink/Art/Weapons/LowPoly/FreeSwords/Prefabs";
    const string CoveragePath = "Assets/Data/DefaultSphereCoverage.asset";
    const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
    const string VolumeProfilePath = "Assets/Settings/LanternWardProfile.asset";
    const string ImpactPath = PrefabFolder + "/ImpactBurst.prefab";
    const string VictoryPath = PrefabFolder + "/VictoryBurst.prefab";
    const string NodeSpritePath = MaterialFolder + "/UI_WardMark.png";
    const string SwordSpritePath = MaterialFolder + "/UI_SwordIcon.png";
    const string PauseSpritePath = MaterialFolder + "/UI_PauseIcon.png";
    const string SpeakerSpritePath = MaterialFolder + "/UI_SpeakerIcon.png";
    const string ScrimSpritePath = MaterialFolder + "/UI_Scrim.png";
    const string WhiteSpritePath = MaterialFolder + "/UI_White.png";
    const string GlowTexturePath = MaterialFolder + "/Glow_Radial.png";
    const string DotTexturePath = MaterialFolder + "/Particle_SoftDot.png";
    const string IconPath = "Assets/Art/LanternWard-AppIcon.png";

    const float BossRadius = 0.65f;
    const float SwordLength = 0.8f;

    // The palette of the whole game, shared by the 3D scene and the HUD. KnifeGameController keeps an
    // identical copy of the colours it needs at runtime (it cannot reference an editor class).
    static readonly Color Ink = Hex("180D08");
    static readonly Color ButtonInk = new Color(0.165f, 0.086f, 0.051f, 0.9f);
    static readonly Color Bone = Hex("F6E1BC");
    static readonly Color Ember = Hex("F0792B");
    static readonly Color Burnt = Hex("F04A2A");
    static readonly Color Muted = Hex("D9AB80");
    static readonly Color Faint = Hex("A87852");
    static readonly Color RailInk = Hex("4A2717");
    static readonly Color SealDim = Hex("613A24");
    static readonly Color TallyDim = Hex("5C3321");

    // Shorthand anchor and pivot points used by the HUD builders.
    static readonly Vector2 TopLeft = new Vector2(0f, 1f);
    static readonly Vector2 TopRight = new Vector2(1f, 1f);
    static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
    static readonly Vector2 BottomRight = new Vector2(1f, 0f);
    static readonly Vector2 TopCentre = new Vector2(0.5f, 1f);
    static readonly Vector2 BottomCentre = new Vector2(0.5f, 0f);
    static readonly Vector2 Centre = new Vector2(0.5f, 0.5f);

    // Everything BuildHud creates that the controller must find afterwards, collected in one object so
    // CreateScene can wire the controller field by field. A plain reference holder, no behaviour.
    sealed class HudReferences
    {
        public CanvasGroup playHud;
        public TMP_Text coverageCounter;
        public TMP_Text knivesCounter;
        public Image[] patchTally;
        public RectTransform pipContainer;
        public Image pipTemplate;
        public TMP_Text toastText;
        public TMP_Text hintText;
        public TMP_Text aimStatusText;
        public TMP_Text levelTitleText;
        public TMP_Text weaponReadoutText;
        public TMP_Text routeReadoutText;
        public Image campaignProgressFill;
        public Image[] campaignNodes;
        public CanvasGroup menuPanel;
        public Button startButton;
        public TMP_Text[] titleRecords = new TMP_Text[3];
        public CanvasGroup pausePanel;
        public Button pauseButton;
        public Button resumeButton;
        public Button pauseRestartButton;
        public Button pauseQuitButton;
        public CanvasGroup endPanel;
        public TMP_Text endKicker;
        public TMP_Text endTitle;
        public TMP_Text endSubtitle;
        public TMP_Text endStats;
        public Image[] endSeals;
        public TMP_Text endActionLabel;
        public Button restartButton;
        public Button endTitleButton;
        public CanvasGroup introBanner;
        public TMP_Text introKicker;
        public TMP_Text introTitle;
        public Image fadeImage;
        public Image damageFlash;
        public Button soundButton;
        public Image soundSlash;
    }

    // =====================================================================================================
    //  B. ENTRY POINT AND PLAYER-FACING SETTINGS
    // =====================================================================================================

    // The whole build in one call. The file header lists the stages; the numbered comments inside the
    // body mark each of them where it happens. Re-running reuses the assets but replaces the scene.
    [MenuItem("Tools/Lantern Ward/Rebuild Campaign Scene")]
    public static void CreateScene()
    {
        // 1. Folders for everything created below (no-op when they already exist).
        EnsureFolder("Assets", "Prefabs");
        EnsureFolder(PrefabFolder, "Bosses");
        EnsureFolder(PrefabFolder, "Weapons");
        EnsureFolder("Assets", "Data");
        EnsureFolder(DataFolder.Substring(0, DataFolder.LastIndexOf('/')), "BossLevels");
        EnsureFolder("Assets", "KnifeHitMaterials");
        EnsureFolder("Assets", "Scenes");

        // 2. Two hard requirements, checked before anything is created: the TextMesh Pro font (every
        //    label in the HUD uses it) and the three URP shaders the generated materials are built on.
        TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (font == null)
            throw new System.InvalidOperationException("TextMesh Pro essentials are missing. Import TMP Essential Resources, then rebuild the scene.");

        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (litShader == null || unlitShader == null || particleShader == null)
            throw new System.InvalidOperationException("Required URP Lit, Unlit, and Particles/Unlit shaders were not found.");

        // 2 + 3. Data and art. The coverage layout (12 patches, 15 swords), the two generated textures
        //    (halo and soft dot), then the five materials of the 3D scene. Each getter reuses an
        //    existing asset at its path and only rewrites its settings.
        SphereCoverageDefinition coverage = GetOrCreateCoverage();
        Texture2D glowTexture = GetTexture(GlowTexturePath, 256, 2f);
        Texture2D dotTexture = GetTexture(DotTexturePath, 64, 1.6f);
        Material cellMaterial = GetCoverageMaterial(unlitShader);
        Material pumpkinMaterial = GetOrCreatePumpkinMaterial(litShader);
        Material trailMaterial = GetOrCreateMaterial("WardTrail.mat", particleShader, Color.white, 0f, 0f);
        ConfigureTrailMaterial(trailMaterial);
        Material emberMaterial = GetOrCreateMaterial("Ember.mat", particleShader, Color.white, 0f, 0f);
        ConfigureAdditiveMaterial(emberMaterial, dotTexture, (int)RenderQueue.Transparent);
        Material glowMaterial = GetOrCreateMaterial("Lantern Glow.mat", unlitShader, Color.white, 0f, 0f);
        ConfigureAdditiveMaterial(glowMaterial, glowTexture, (int)RenderQueue.Transparent);
        // 4. Render pipeline assets (MSAA on both quality levels).
        ConfigurePipelines();

        // 5. Three wardens, three swords, three level assets. Ward i pairs kit pumpkin i with kit sword i
        //    and a BossLevelDefinition that names both. The arrays below are the only place the kit
        //    sources and the display names are listed.
        string[] pumpkinPaths =
        {
            PumpkinFolder + "/SM_Pumpkin02.prefab",
            PumpkinFolder + "/SM_Pumpkin03.prefab",
            PumpkinFolder + "/SM_Pumpkin04.prefab"
        };
        string[] swordPaths =
        {
            SwordFolder + "/Sword11_Bone.prefab",
            SwordFolder + "/Sword12_Red.prefab",
            SwordFolder + "/Sword15_Lava.prefab"
        };
        string[] bossNames = { "Wickjaw", "The Grinner", "Hollow Crown" };
        string[] weaponNames = { "Ivory Thorn", "Red Rook", "Cinder Brand" };

        var levels = new BossLevelDefinition[3];
        for (int i = 0; i < levels.Length; i++)
        {
            GameObject bossPrefab = CreateBossPrefab(pumpkinPaths[i],
                $"{BossFolder}/Ward{i + 1:00}_{bossNames[i].Replace(" ", "")}.prefab", coverage, cellMaterial, pumpkinMaterial);
            GameObject swordPrefab = CreateSwordPrefab(swordPaths[i],
                $"{WeaponFolder}/Ward{i + 1:00}_{weaponNames[i].Replace(" ", "")}.prefab", trailMaterial, litShader);
            levels[i] = GetOrCreateLevel(i, bossNames[i], weaponNames[i], bossPrefab, swordPrefab);
        }

        // 6. Texture size caps.
        // A warden is about 770 px tall on a phone and a sword a third of that. The kits ship 4K and 2K maps;
        // capping them keeps them oversampled for the screen at a quarter of the memory and download size.
        CapTextureSizes(new[] { levels[0].bossPrefab, levels[1].bossPrefab, levels[2].bossPrefab }, 2048);
        CapTextureSizes(new[] { levels[0].swordPrefab, levels[1].swordPrefab, levels[2].swordPrefab }, 1024);

        // 7. The two particle prefabs (contact spark and win burst).
        ParticleSystem impactBurst = CreateImpactPrefab(emberMaterial);
        ParticleSystem victoryBurst = CreateVictoryPrefab(emberMaterial);
        // 8. The post-processing profile (bloom, grade, vignette, tonemapping).
        VolumeProfile profile = GetOrCreateVolumeProfile();

        // 9. The scene, built from an empty one. Objects are created in draw-neutral order: camera,
        //    lights, global volume, backdrop, ash, then the gameplay actors, then the HUD, then the
        //    controller that ties everything together.
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        // 9a. Camera (with AudioListener and CameraFraming).
        Camera camera = CreateCamera();
        // 9b. Ambient light, warm key light, ember rim light.
        CreateLighting();
        // 9c. The global volume that applies the post-processing profile.
        CreateGlobalVolume(profile);
        // 9d. The lantern: halo, ground pool and wick light.
        LanternBackdrop backdrop = CreateBackdrop(glowMaterial);
        // 9e. Slow drifting embers.
        CreateAshDrift(emberMaterial);

        // 9f. The first warden, placed as an instance of its prefab (SwapWard exchanges it for the
        //     other two at run time). Its starting pose is only what the title screen shows first;
        //     RotatingTarget starts turning it the moment a run begins.
        GameObject targetObject = PrefabUtility.InstantiatePrefab(levels[0].bossPrefab) as GameObject;
        if (targetObject == null)
            throw new System.InvalidOperationException("Could not create the first pumpkin boss instance.");
        targetObject.name = "Ward 01 - Wickjaw";
        targetObject.transform.position = Vector3.zero;
        targetObject.transform.rotation = Quaternion.Euler(8f, 16f, -4f);
        RotatingTarget target = targetObject.GetComponent<RotatingTarget>();

        // 9g. The point swords are launched from, and the point light that flashes on every contact.
        GameObject launcher = new GameObject("Sword Throw Point");
        launcher.transform.position = new Vector3(0f, 0f, -3.05f);

        var impactLightObject = new GameObject("Impact Flash");
        impactLightObject.transform.position = Vector3.zero;
        Light impactLight = impactLightObject.AddComponent<Light>();
        impactLight.type = LightType.Point;
        impactLight.color = Ember;
        impactLight.intensity = 0f;
        impactLight.range = 3.2f;
        impactLight.shadows = LightShadows.None;

        // 9h. The HUD: canvas, generated sprites, every screen, and a bundle of references.
        Canvas canvas = CreateCanvas();
        HudReferences hud = BuildHud(canvas.transform, font);

        // 9i. The controller. One component plus two AudioSources (effects and music); every scene and
        //     HUD reference is assigned by hand below, and the eight buttons are hooked with persistent
        //     listeners so they survive as real serialized onClick entries in the scene file.
        GameObject controllerObject = new GameObject("Lantern Ward Campaign");
        KnifeGameController controller = controllerObject.AddComponent<KnifeGameController>();
        AudioSource audioSource = controllerObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;
        AudioSource musicSource = controllerObject.AddComponent<AudioSource>();
        musicSource.spatialBlend = 0f;
        musicSource.playOnAwake = false;
        controller.target = target;
        controller.knifePrefab = levels[0].swordPrefab;
        controller.launchPoint = launcher.transform;
        controller.gameplayCamera = camera;
        controller.cameraFraming = camera.GetComponent<CameraFraming>();
        controller.backdrop = backdrop;
        controller.campaignLevels = levels;
        controller.playHud = hud.playHud;
        controller.coverageCounter = hud.coverageCounter;
        controller.knivesCounter = hud.knivesCounter;
        controller.patchTally = hud.patchTally;
        controller.pipContainer = hud.pipContainer;
        controller.pipTemplate = hud.pipTemplate;
        controller.toastText = hud.toastText;
        controller.hintText = hud.hintText;
        controller.aimStatusText = hud.aimStatusText;
        controller.levelTitleText = hud.levelTitleText;
        controller.weaponReadoutText = hud.weaponReadoutText;
        controller.routeReadoutText = hud.routeReadoutText;
        controller.campaignProgressFill = hud.campaignProgressFill;
        controller.campaignNodes = hud.campaignNodes;
        controller.menuPanel = hud.menuPanel;
        controller.pausePanel = hud.pausePanel;
        controller.endPanel = hud.endPanel;
        controller.endKicker = hud.endKicker;
        controller.endTitle = hud.endTitle;
        controller.endSubtitle = hud.endSubtitle;
        controller.endStats = hud.endStats;
        controller.endSeals = hud.endSeals;
        controller.endActionLabel = hud.endActionLabel;
        controller.restartButton = hud.restartButton;
        controller.endTitleButton = hud.endTitleButton;
        controller.startButton = hud.startButton;
        controller.pauseButton = hud.pauseButton;
        controller.resumeButton = hud.resumeButton;
        controller.pauseRestartButton = hud.pauseRestartButton;
        controller.pauseQuitButton = hud.pauseQuitButton;
        controller.soundButton = hud.soundButton;
        controller.titleRecords = hud.titleRecords;
        controller.introBanner = hud.introBanner;
        controller.introKicker = hud.introKicker;
        controller.introTitle = hud.introTitle;
        controller.fadeImage = hud.fadeImage;
        controller.damageFlash = hud.damageFlash;
        controller.soundSlash = hud.soundSlash;
        controller.impactBurstPrefab = impactBurst;
        controller.victoryBurstPrefab = victoryBurst;
        controller.impactLight = impactLight;
        controller.audioSource = audioSource;
        controller.musicSource = musicSource;
        UnityEventTools.AddPersistentListener(hud.startButton.onClick, controller.BeginCampaign);
        UnityEventTools.AddPersistentListener(hud.pauseButton.onClick, controller.PauseGame);
        UnityEventTools.AddPersistentListener(hud.resumeButton.onClick, controller.ResumeGame);
        UnityEventTools.AddPersistentListener(hud.pauseRestartButton.onClick, controller.RestartWard);
        UnityEventTools.AddPersistentListener(hud.pauseQuitButton.onClick, controller.QuitToTitle);
        UnityEventTools.AddPersistentListener(hud.soundButton.onClick, controller.ToggleSound);
        UnityEventTools.AddPersistentListener(hud.restartButton.onClick, controller.HandleEndAction);
        UnityEventTools.AddPersistentListener(hud.endTitleButton.onClick, controller.QuitToTitle);

        // 10. Input (EventSystem + Input System UI module), build settings, save scene and assets.
        CreateInputEventSystem();
        AddSceneToBuildSettings(ScenePath);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        // 11. Product name, orientation, window shape, bundle id and icon.
        ApplyDemoSettings();
        Selection.activeGameObject = controllerObject;
    }

    // Everything a phone demo needs outside the scene: portrait lock, a phone-shaped desktop window,
    // a product name instead of the template's, and an icon drawn from the HUD's own seal.
    // Writes PlayerSettings: product name, portrait-only orientation, run in background, a resizable
    // 540 x 960 window on desktop, the bundle id "com.lanternward.demo" on Android, iOS and desktop,
    // and the generated icon for all three platforms.
    static void ApplyDemoSettings()
    {
        PlayerSettings.productName = "Lantern Ward";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.allowedAutorotateToPortrait = true;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = false;
        PlayerSettings.allowedAutorotateToLandscapeRight = false;
        PlayerSettings.runInBackground = true;

        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 540;
        PlayerSettings.defaultScreenHeight = 960;
        PlayerSettings.resizableWindow = true;

        const string bundleId = "com.lanternward.demo";
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, bundleId);
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.iOS, bundleId);
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, bundleId);

        Texture2D icon = WriteAppIcon(IconPath);
        Texture2D[] icons = { icon };
        PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Any);
        PlayerSettings.SetIcons(NamedBuildTarget.Android, icons, IconKind.Any);
        PlayerSettings.SetIcons(NamedBuildTarget.iOS, icons, IconKind.Any);
        AssetDatabase.SaveAssets();
    }

    // A bone blade through an ember seal on soot, the same diamond the route uses.
    // Draws a 256 x 256 image pixel by pixel from four signed-distance shapes (seal, its hole, blade,
    // guard), writes it as a PNG under Assets/Art and imports it.
    static Texture2D WriteAppIcon(string path)
    {
        const int size = 256;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f;
                float py = y + 0.5f;
                float seal = SdDiamond(px, py, size * 0.5f, size * 0.5f, size * 0.4f, size * 0.05f);
                float hole = SdDiamond(px, py, size * 0.5f, size * 0.5f, size * 0.22f, size * 0.03f);
                float blade = SdBox(px, py, size * 0.5f, size * 0.5f, size * 0.035f, size * 0.34f, size * 0.02f);
                float guard = SdBox(px, py, size * 0.5f, size * 0.36f, size * 0.14f, size * 0.02f, size * 0.015f);
                Color color = Ink;
                if (seal <= 0f)
                    color = Ember;
                if (hole <= 0f)
                    color = Ink;
                if (Mathf.Min(blade, guard) <= 0f)
                    color = Bone;
                pixels[y * size + x] = color;
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        // Android rejects compressed or mipmapped icons.
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Lowers the import size of every texture the given prefabs draw with. Only the import settings change;
    // the source files stay as shipped.
    static void CapTextureSizes(GameObject[] prefabs, int maxSize)
    {
        var paths = new HashSet<string>();
        foreach (GameObject prefab in prefabs)
        {
            if (prefab == null)
                continue;
            foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null)
                        continue;
                    Shader shader = material.shader;
                    for (int i = 0; i < shader.GetPropertyCount(); i++)
                    {
                        if (shader.GetPropertyType(i) != ShaderPropertyType.Texture)
                            continue;
                        Texture texture = material.GetTexture(shader.GetPropertyName(i));
                        if (texture != null)
                            paths.Add(AssetDatabase.GetAssetPath(texture));
                    }
                }
            }
        }

        string[] platforms = { "Standalone", "Android", "iPhone" };
        foreach (string path in paths)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                continue;
            bool changed = false;
            if (importer.maxTextureSize > maxSize)
            {
                importer.maxTextureSize = maxSize;
                changed = true;
            }
            // A platform override would quietly win over the default on that platform.
            foreach (string platform in platforms)
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(platform);
                if (settings.overridden && settings.maxTextureSize > maxSize)
                {
                    settings.maxTextureSize = maxSize;
                    importer.SetPlatformTextureSettings(settings);
                    changed = true;
                }
            }
            if (changed)
                importer.SaveAndReimport();
        }
    }

    // =====================================================================================================
    //  C. ASSETS: COVERAGE, BOSS PREFAB, SWORD PREFAB, LEVEL ASSET
    // =====================================================================================================

    // Loads Assets/Data/DefaultSphereCoverage.asset, or creates it with the default 12-cell layout and
    // 15 swords. An existing asset is kept and only repaired (EnsureDefaultLayout fills in anything
    // missing), so hand-tuned cell normals survive a re-run.
    static SphereCoverageDefinition GetOrCreateCoverage()
    {
        SphereCoverageDefinition coverage = AssetDatabase.LoadAssetAtPath<SphereCoverageDefinition>(CoveragePath);
        if (coverage == null)
        {
            coverage = ScriptableObject.CreateInstance<SphereCoverageDefinition>();
            coverage.SetCellNormals(SphereCoverageDefinition.CreateDefaultCellNormals());
            coverage.SetKnifeInventory(15);
            AssetDatabase.CreateAsset(coverage, CoveragePath);
        }
        else
        {
            coverage.EnsureDefaultLayout();
        }

        EditorUtility.SetDirty(coverage);
        return coverage;
    }

    // Builds one warden prefab (Assets/Prefabs/Bosses/WardNN_<Name>.prefab) from a kit pumpkin:
    //   1. A new empty root named after the save path; the kit model is nested under it and turned
    //      180 degrees so its carved face looks at the camera.
    //   2. Every renderer gets the one shared "Lantern Rind" material.
    //   3. The model is scaled so its largest half-extent equals BossRadius (0.65) and re-centred on
    //      the root. All three wardens therefore fill the same space and share one camera framing.
    //   4. A non-convex MeshCollider on every mesh that has one (allowed because the body is kinematic).
    //   5. A kinematic Rigidbody and a RotatingTarget (see the notes at those lines).
    //   6. Saved with SaveAsPrefabAsset; the temporary root is destroyed.
    static GameObject CreateBossPrefab(string sourcePath, string savePath,
        SphereCoverageDefinition coverage, Material coverageMaterial, Material pumpkinMaterial)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
            throw new System.InvalidOperationException($"Pumpkin prefab was not found: {sourcePath}");

        var root = new GameObject(Path.GetFileNameWithoutExtension(savePath));
        GameObject model = PrefabUtility.InstantiatePrefab(source) as GameObject;
        if (model == null)
        {
            Object.DestroyImmediate(root);
            throw new System.InvalidOperationException($"Could not instantiate pumpkin prefab: {sourcePath}");
        }

        model.transform.SetParent(root.transform, false);
        model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

        foreach (Renderer modelRenderer in model.GetComponentsInChildren<Renderer>(true))
            modelRenderer.sharedMaterial = pumpkinMaterial;

        // Every warden is scaled to the same reach so the camera frames all three alike.
        model.transform.localScale = Vector3.one * 1.32f;
        Bounds probe = CalculateLocalBounds(root.transform, model);
        float reach = Mathf.Max(0.1f, Mathf.Max(probe.extents.x, Mathf.Max(probe.extents.y, probe.extents.z)));
        model.transform.localScale = Vector3.one * (1.32f * BossRadius / reach);
        Bounds localBounds = CalculateLocalBounds(root.transform, model);
        model.transform.localPosition = -localBounds.center;

        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null)
                continue;
            MeshCollider meshCollider = filter.GetComponent<MeshCollider>();
            if (meshCollider == null)
                meshCollider = filter.gameObject.AddComponent<MeshCollider>();
            meshCollider.sharedMesh = filter.sharedMesh;
            meshCollider.convex = false;
        }

        // Kinematic because nothing may knock the warden away: RotatingTarget drives it with
        // MoveRotation. Interpolation keeps the rendered pose smooth between physics steps, and
        // speculative continuous collision lets the sword's sphere sweep hit a fast-turning surface.
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        // The brain of the warden: the patch layout, the patch material, the surface radius (the
        // model's largest half-extent), the look of the patch overlays, and the spin: top speed
        // (38, 57, 44) deg/s per axis, a floor of (9, 13, 8) so it never stalls, acceleration 105,
        // a new random target spin every 1 to 2.5 seconds, and at least 7.5 degrees between swords.
        RotatingTarget target = root.AddComponent<RotatingTarget>();
        target.coverageDefinition = coverage;
        target.coverageMaterial = coverageMaterial;
        target.localSurfaceRadius = Mathf.Max(0.1f, Mathf.Max(localBounds.extents.x, Mathf.Max(localBounds.extents.y, localBounds.extents.z)));
        target.surfaceOffset = 0.009f;
        target.outlineWidth = 0.009f;
        target.rotationDegreesPerSecond = new Vector3(38f, 57f, 44f);
        target.minimumRotationDegreesPerSecond = new Vector3(9f, 13f, 8f);
        target.angularAcceleration = 105f;
        target.minimumChangeInterval = 1f;
        target.maximumChangeInterval = 2.5f;
        target.minimumKnifeSeparationDegrees = 7.5f;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, savePath);
        Object.DestroyImmediate(root);
        return saved;
    }

    // Bounds of every mesh under 'model', expressed in the local space of 'reference'. Each mesh's
    // axis-aligned box is taken as 8 corners, each corner is transformed into that space, and the
    // corners are enclosed. This is what lets a kit model of any size be normalised to BossRadius
    // or SwordLength.
    static Bounds CalculateLocalBounds(Transform reference, GameObject model)
    {
        bool found = false;
        Bounds result = new Bounds(Vector3.zero, Vector3.zero);
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null)
                continue;
            Bounds bounds = mesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 local = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((corner & 1) == 0 ? -1f : 1f,
                        (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f));
                Vector3 point = reference.InverseTransformPoint(filter.transform.TransformPoint(local));
                if (!found)
                {
                    result = new Bounds(point, Vector3.zero);
                    found = true;
                }
                else
                {
                    result.Encapsulate(point);
                }
            }
        }

        return found ? result : new Bounds(Vector3.zero, Vector3.one);
    }

    // Builds one sword prefab (Assets/Prefabs/Weapons/WardNN_<Name>.prefab) from a kit sword:
    //   1. New root; the kit model nested under it, its Built-in pipeline materials swapped for URP
    //      Lit copies (GetOrCreateSwordMaterial writes them to KnifeHitMaterials/SwordURP).
    //   2. The model is turned upright (90 degrees about X) and scaled so its length is SwordLength
    //      (0.8). Its tip now points along the root's +Z.
    //   3. A "Sword Tip" child sits exactly at the point of the blade: the origin of the flight sweep.
    //   4. KnifeDefinition: collision radius 0.035, embed depth 0.06, footprint 9.5 degrees.
    //   5. A TrailRenderer: a 0.22 s streak that fades from hot orange to nothing.
    //   6. KnifeProjectile: speed 20, launched at 10 and accelerating over 0.12 s, rolling 420 deg/s.
    //   7. Saved with SaveAsPrefabAsset; the temporary root is destroyed.
    static GameObject CreateSwordPrefab(string sourcePath, string savePath, Material trailMaterial, Shader litShader)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
            throw new System.InvalidOperationException($"Sword prefab was not found: {sourcePath}");

        var root = new GameObject(Path.GetFileNameWithoutExtension(savePath));
        GameObject model = PrefabUtility.InstantiatePrefab(source) as GameObject;
        if (model == null)
        {
            Object.DestroyImmediate(root);
            throw new System.InvalidOperationException($"Could not instantiate sword prefab: {sourcePath}");
        }

        model.transform.SetParent(root.transform, false);
        var convertedMaterials = new Dictionary<Material, Material>();
        foreach (Renderer swordRenderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] sourceMaterials = swordRenderer.sharedMaterials;
            for (int i = 0; i < sourceMaterials.Length; i++)
            {
                Material sourceMaterial = sourceMaterials[i];
                if (sourceMaterial == null)
                    continue;

                if (!convertedMaterials.TryGetValue(sourceMaterial, out Material converted))
                {
                    converted = GetOrCreateSwordMaterial(sourceMaterial, litShader);
                    convertedMaterials.Add(sourceMaterial, converted);
                }
                sourceMaterials[i] = converted;
            }
            swordRenderer.sharedMaterials = sourceMaterials;
        }

        model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        Bounds swordBounds = CalculateLocalBounds(model.transform, model);
        float length = Mathf.Max(0.1f, swordBounds.size.y);
        float swordScale = SwordLength / length;
        model.transform.localScale = Vector3.one * swordScale;

        var tipObject = new GameObject("Sword Tip");
        tipObject.transform.SetParent(root.transform, false);
        tipObject.transform.localPosition = new Vector3(0f, 0f, swordBounds.max.y * swordScale);
        KnifeDefinition definition = root.AddComponent<KnifeDefinition>();
        definition.tip = tipObject.transform;
        definition.collisionRadius = 0.035f;
        definition.embedDepth = 0.06f;
        definition.surfaceFootprintDegrees = 9.5f;

        TrailRenderer trail = root.AddComponent<TrailRenderer>();
        trail.time = 0.22f;
        trail.startWidth = 0.05f;
        trail.endWidth = 0.002f;
        trail.minVertexDistance = 0.012f;
        trail.alignment = LineAlignment.View;
        trail.numCapVertices = 3;
        trail.sharedMaterial = trailMaterial;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.27f, 0.055f), 0f),
                new GradientColorKey(new Color(1f, 0.79f, 0.40f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.85f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        trail.colorGradient = gradient;

        KnifeProjectile projectile = root.AddComponent<KnifeProjectile>();
        projectile.speed = 20f;
        projectile.launchSpeed = 10f;
        projectile.accelerationTime = 0.12f;
        projectile.rollDegreesPerSecond = 420f;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, savePath);
        Object.DestroyImmediate(root);
        return saved;
    }

    // Loads or creates Assets/Data/BossLevels/WardNN_<Name>.asset and fills it in: the warden's name,
    // the sword's name, the one-line briefing, the two prefabs, the sword budget (15), and the two
    // glow colours of its patches. The colours are HDR: they are sent to the shader by
    // RotatingTarget through a MaterialPropertyBlock, where any channel above 1.0 is pushed into bloom.
    static BossLevelDefinition GetOrCreateLevel(int index, string bossName, string weaponName,
        GameObject bossPrefab, GameObject swordPrefab)
    {
        string path = $"{DataFolder}/Ward{index + 1:00}_{bossName.Replace(" ", "")}.asset";
        BossLevelDefinition level = AssetDatabase.LoadAssetAtPath<BossLevelDefinition>(path);
        if (level == null)
        {
            level = ScriptableObject.CreateInstance<BossLevelDefinition>();
            AssetDatabase.CreateAsset(level, path);
        }

        level.bossName = bossName;
        level.weaponName = weaponName;
        level.briefing = "Claim all twelve open patches. A hit on a claimed patch ends the run.";
        level.bossPrefab = bossPrefab;
        level.swordPrefab = swordPrefab;
        level.knifeInventory = 15;
        // Each warden burns its own ember: orange, then coral red, then gold.
        level.openPatchGlow = index == 0 ? new Color(0.8f, 0.21f, 0.016f, 0.6f)
            : index == 1 ? new Color(0.8f, 0.08f, 0.02f, 0.6f)
            : new Color(0.8f, 0.42f, 0.08f, 0.6f);
        level.claimedPatchGlow = index == 0 ? new Color(2.2f, 0.59f, 0.055f)
            : index == 1 ? new Color(2.2f, 0.24f, 0.066f)
            : new Color(2.2f, 1.21f, 0.264f);
        EditorUtility.SetDirty(level);
        return level;
    }

    // =====================================================================================================
    //  D. MATERIALS AND RENDER PIPELINES
    // =====================================================================================================

    // "Rind Ink.mat": the material of the twelve patch overlays on the warden. Transparent, no depth
    // write, drawn on both sides, in the Transparent queue. RotatingTarget colours each patch through a
    // MaterialPropertyBlock, so this one material serves open patches, claimed patches and the outline.
    static Material GetCoverageMaterial(Shader shader)
    {
        Material material = GetOrCreateMaterial("Rind Ink.mat", shader, Color.white, 0f, 0f);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        // Kept from an earlier revision. This material is on the URP Unlit shader, which has no
        // emission: the keyword is inert here (Unity files it under "invalid keywords"). The patch glow
        // really comes from HDR _BaseColor values that RotatingTarget pushes through a
        // MaterialPropertyBlock; anything above 1.0 is pushed into bloom by the post-processing.
        material.EnableKeyword("_EMISSION");
        material.renderQueue = (int)RenderQueue.Transparent;
        material.enableInstancing = false;
        EditorUtility.SetDirty(material);
        return material;
    }

    // The one material shared by all three wardens ("Lantern Rind.mat", URP Lit): the kit's albedo
    // tinted warm, its normal map at 0.55, smoothness 0.24, and the kit's emissive map meant to make
    // the carved face glow orange from inside. The emission keyword is switched on only while the kit's
    // emissive texture is found at PumpkinEmissivePath.
    // If the saved material ever loses that keyword (for instance after properties are copied into it
    // from another material), the glow silently turns off: check the Emission checkbox on the material.
    static Material GetOrCreatePumpkinMaterial(Shader shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(PumpkinMaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, PumpkinMaterialPath);
        }
        else
        {
            material.shader = shader;
        }

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(PumpkinAlbedoPath);
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(PumpkinNormalPath);
        Texture2D emissive = AssetDatabase.LoadAssetAtPath<Texture2D>(PumpkinEmissivePath);
        material.SetTexture("_BaseMap", albedo);
        material.SetColor("_BaseColor", new Color(1f, 0.56f, 0.28f, 1f));
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", 0.24f);
        if (normal != null)
        {
            material.SetTexture("_BumpMap", normal);
            material.SetFloat("_BumpScale", 0.55f);
            material.EnableKeyword("_NORMALMAP");
        }

        // The carved eyes and mouth glow from inside, as if a candle sat behind them.
        material.SetTexture("_EmissionMap", emissive);
        material.SetColor("_EmissionColor", new Color(2.2f, 0.52f, 0.07f));
        if (emissive != null)
            material.EnableKeyword("_EMISSION");
        else
            material.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(material);
        return material;
    }

    // Converts one kit sword material into a URP Lit copy named <original>_URP.mat. Copies albedo,
    // tint, metallic, smoothness (0.55 when the source has none), normal map, metallic map and
    // emission, switching the matching keywords on or off, and enables GPU instancing.
    static Material GetOrCreateSwordMaterial(Material source, Shader shader)
    {
        EnsureFolder(MaterialFolder, "SwordURP");
        string path = SwordMaterialFolder + "/" + source.name + "_URP.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        Texture albedo = source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : source.GetTexture("_BaseMap");
        Texture normal = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
        Texture metallic = source.HasProperty("_MetallicGlossMap") ? source.GetTexture("_MetallicGlossMap") : null;
        Texture emission = source.HasProperty("_EmissionMap") ? source.GetTexture("_EmissionMap") : null;
        Color tint = source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
        Color emissionColor = source.HasProperty("_EmissionColor") ? source.GetColor("_EmissionColor") : Color.black;

        material.SetTexture("_BaseMap", albedo);
        material.SetColor("_BaseColor", tint);
        material.SetFloat("_Metallic", source.HasProperty("_Metallic") ? source.GetFloat("_Metallic") : 0f);
        material.SetFloat("_Smoothness", source.HasProperty("_Glossiness") ? source.GetFloat("_Glossiness") : 0.55f);

        material.SetTexture("_BumpMap", normal);
        if (normal != null)
        {
            material.SetFloat("_BumpScale", source.HasProperty("_BumpScale") ? source.GetFloat("_BumpScale") : 1f);
            material.EnableKeyword("_NORMALMAP");
        }
        else
        {
            material.DisableKeyword("_NORMALMAP");
        }

        material.SetTexture("_MetallicGlossMap", metallic);
        if (metallic != null)
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
        else
            material.DisableKeyword("_METALLICSPECGLOSSMAP");

        material.SetTexture("_EmissionMap", emission);
        material.SetColor("_EmissionColor", emissionColor);
        if (emission != null || emissionColor.maxColorComponent > 0.001f)
            material.EnableKeyword("_EMISSION");
        else
            material.DisableKeyword("_EMISSION");

        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        return material;
    }

    // Loads KnifeHitMaterials/<name> or creates it with the given shader, then re-applies the shader,
    // the colour and, when the shader has them, metallic and smoothness. The four callers: Rind Ink,
    // WardTrail, Ember and Lantern Glow.
    static Material GetOrCreateMaterial(string name, Shader shader, Color color, float metallic, float smoothness)
    {
        string path = MaterialFolder + "/" + name;
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        else
            material.color = color;
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness"))
            material.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }

    // "WardTrail.mat" for the swords' TrailRenderer: transparent, no depth write, Transparent queue,
    // so the streak blends over whatever is behind it.
    static void ConfigureTrailMaterial(Material material)
    {
        if (material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend"))
            material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_ZWrite"))
            material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
    }

    // Additive: the layer only adds light, so dark parts of the sprite vanish into the night.
    // Blend set to One/One, no depth write, the given texture as the base map. Used by "Ember.mat"
    // (soft dot, for every particle) and "Lantern Glow.mat" (radial halo, for the backdrop quads).
    static void ConfigureAdditiveMaterial(Material material, Texture texture, int queue)
    {
        if (material.HasProperty("_Surface"))
            material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_SrcBlend"))
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", (float)BlendMode.One);
        if (material.HasProperty("_ZWrite"))
            material.SetFloat("_ZWrite", 0f);
        material.SetTexture("_BaseMap", texture);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = queue;
        EditorUtility.SetDirty(material);
    }

    // Both pipeline assets in Assets/Settings (PC_RPAsset for the "PC" quality level, Mobile_RPAsset for
    // "Mobile") get 4x MSAA; the mobile one also gets a render scale of exactly 1.
    static void ConfigurePipelines()
    {
        string[] paths = { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" };
        foreach (string path in paths)
        {
            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (pipeline == null)
                continue;
            pipeline.msaaSampleCount = 4;
            if (path.Contains("Mobile"))
                pipeline.renderScale = 1f;
            EditorUtility.SetDirty(pipeline);
        }
    }

    // =====================================================================================================
    //  E. POST-PROCESSING PROFILE
    // =====================================================================================================

    // Loads or creates Assets/Settings/LanternWardProfile.asset and sets its four overrides:
    //   Bloom             threshold 0.9, intensity 0.5, scatter 0.55, warm tint  -> the ember glow
    //   ColorAdjustments  contrast +6, saturation +4                             -> the warm grade
    //   Vignette          intensity 0.34, smoothness 0.42                         -> dark corners
    //   Tonemapping       Neutral                                              -> nothing clips to white
    // The profile is applied by the global volume created in CreateGlobalVolume.
    static VolumeProfile GetOrCreateVolumeProfile()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }

        Bloom bloom = GetVolumeComponent<Bloom>(profile);
        bloom.threshold.value = 0.9f;
        bloom.intensity.value = 0.5f;
        bloom.scatter.value = 0.55f;
        bloom.tint.value = new Color(1f, 0.72f, 0.46f);

        ColorAdjustments grade = GetVolumeComponent<ColorAdjustments>(profile);
        grade.postExposure.value = 0f;
        grade.contrast.value = 6f;
        grade.saturation.value = 4f;

        Vignette vignette = GetVolumeComponent<Vignette>(profile);
        vignette.intensity.value = 0.34f;
        vignette.smoothness.value = 0.42f;

        Tonemapping tonemapping = GetVolumeComponent<Tonemapping>(profile);
        tonemapping.mode.value = TonemappingMode.Neutral;

        EditorUtility.SetDirty(profile);
        return profile;
    }

    // Finds a VolumeComponent of type T in the profile, or adds one as a sub-asset of it. Every
    // parameter is then marked as overridden, so the profile really drives the global volume.
    static T GetVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = null;
        foreach (VolumeComponent existing in profile.components)
        {
            if (existing is T)
            {
                component = (T)existing;
                break;
            }
        }

        if (component == null)
        {
            component = ScriptableObject.CreateInstance<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            profile.components.Add(component);
        }

        foreach (VolumeParameter parameter in component.parameters)
            parameter.overrideState = true;
        return component;
    }

    // =====================================================================================================
    //  F. SCENE OBJECTS: CAMERA, LIGHTS, VOLUME, BACKDROP, PARTICLES
    //  Everything in this section is created once and saved into the scene (or, for the two particle
    //  systems, into a prefab).
    // =====================================================================================================

    // "Main Camera": perspective lens (33.5 degrees, near 0.1, far 80), solid soot background, HDR and
    // MSAA on, URP post-processing enabled, plus CameraFraming which owns its transform from now on.
    static Camera CreateCamera()
    {
        var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.fieldOfView = 33.5f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 80f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Ink;
        camera.allowHDR = true;
        camera.allowMSAA = true;
        UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderPostProcessing = true;
        cameraObject.AddComponent<CameraFraming>();
        return camera;
    }

    // Scene ambient (three browns: sky, equator, ground) and two directional lights:
    //   "Lantern Key Light"  warm (1, 0.76, 0.52), intensity 1.3, soft shadows, from above, from the
    //                        camera's side and slightly from the right: lights the carved face
    //   "Ember Rim Light"    orange (1, 0.32, 0.1), intensity 0.5, no shadows, from behind the warden:
    //                        a thin hot edge around its silhouette
    static void CreateLighting()
    {
        // Keep the key gentle: the rind's carved texture disappears the moment red clips to white.
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.1f, 0.045f, 0.022f);
        RenderSettings.ambientEquatorColor = new Color(0.05f, 0.022f, 0.014f);
        RenderSettings.ambientGroundColor = new Color(0.02f, 0.01f, 0.006f);

        var keyObject = new GameObject("Lantern Key Light");
        Light key = keyObject.AddComponent<Light>();
        key.type = LightType.Directional;
        key.color = new Color(1f, 0.76f, 0.52f);
        key.intensity = 1.3f;
        key.shadows = LightShadows.Soft;
        keyObject.transform.rotation = Quaternion.Euler(30f, -28f, 0f);

        var rimObject = new GameObject("Ember Rim Light");
        Light rim = rimObject.AddComponent<Light>();
        rim.type = LightType.Directional;
        rim.color = new Color(1f, 0.32f, 0.1f);
        rim.intensity = 0.5f;
        rim.shadows = LightShadows.None;
        rimObject.transform.rotation = Quaternion.Euler(-18f, 148f, 10f);
    }

    // "Warm Film Grade": one global Volume (priority 1) that applies the profile from section E.
    static void CreateGlobalVolume(VolumeProfile profile)
    {
        GameObject volumeObject = new GameObject("Warm Film Grade", typeof(Volume));
        Volume volume = volumeObject.GetComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.sharedProfile = profile;
    }

    // "Lantern Backdrop" with the LanternBackdrop script and its three parts:
    //   "Ward Glow"    a 12 x 12 additive quad far behind the warden (the halo)
    //   "Ground Pool"  a wide, short additive quad standing upright under the warden, which the almost
    //                  horizontal camera sees as a pool of light on the ground
    //   "Wick Light"   a point light in front of and below the warden, warm, range 7
    // Both quads share "Lantern Glow.mat"; the script only changes their colour at run time.
    static LanternBackdrop CreateBackdrop(Material glowMaterial)
    {
        var holder = new GameObject("Lantern Backdrop");
        LanternBackdrop backdrop = holder.AddComponent<LanternBackdrop>();
        // Sized to the framed view, not the whole screen: the halo falls off before the HUD, so type stays on soot.
        backdrop.glow = Quad("Ward Glow", glowMaterial, new Vector3(0f, 0.1f, 7f), new Vector3(12f, 12f, 1f)).GetComponent<Renderer>();
        backdrop.pool = Quad("Ground Pool", glowMaterial, new Vector3(0f, -1.06f, -0.3f), new Vector3(3f, 0.62f, 1f)).GetComponent<Renderer>();

        var wickObject = new GameObject("Wick Light");
        wickObject.transform.position = new Vector3(0f, -1f, -2.8f);
        Light wick = wickObject.AddComponent<Light>();
        wick.type = LightType.Point;
        wick.color = new Color(1f, 0.6f, 0.32f);
        wick.intensity = 0.3f;
        wick.range = 7f;
        wick.shadows = LightShadows.None;
        backdrop.lanternLight = wick;
        return backdrop;
    }

    // A built-in Quad primitive without its collider, placed and scaled. Quads face -Z, which is the
    // camera's side, so no rotation is needed.
    static GameObject Quad(string name, Material material, Vector3 position, Vector3 scale)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.position = position;
        quad.transform.localScale = scale;
        quad.GetComponent<MeshRenderer>().sharedMaterial = material;
        return quad;
    }

    // "Slow Lantern Ash": the ambience. A looping ParticleSystem around the warden that releases about
    // six embers per second (at most 56 alive), each drifting slowly upward for 6 to 11 seconds, in
    // world space so they do not follow anything. Uses the additive "Ember.mat" soft dot.
    static void CreateAshDrift(Material particleMaterial)
    {
        GameObject ashObject = new GameObject("Slow Lantern Ash");
        ashObject.transform.position = new Vector3(0f, -0.4f, -0.6f);
        ParticleSystem particles = ashObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.duration = 12f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.034f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.42f, 0.1f, 0.2f), new Color(1f, 0.8f, 0.45f, 0.75f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 56;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 6f;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 2.6f;
        ParticleSystem.VelocityOverLifetimeModule drift = particles.velocityOverLifetime;
        drift.enabled = true;
        // All three axes must share one curve mode, or the system logs an error every frame.
        drift.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        drift.y = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
        drift.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        ParticleSystemRenderer renderer = ashObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = particleMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
    }

    // "Assets/Prefabs/ImpactBurst.prefab": the spark at a contact point. One shot of 28 embers in a
    // 34 degree cone, gone in 0.42 seconds, with a touch of gravity. KnifeGameController.PlayImpact
    // instantiates it on every hit and clash, tinted by the outcome, and it destroys itself when done.
    static ParticleSystem CreateImpactPrefab(Material particleMaterial)
    {
        var burstObject = new GameObject("ImpactBurst");
        ParticleSystem burst = burstObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = burst.main;
        main.loop = false;
        main.duration = 0.42f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.44f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.06f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.67f, 0.2f));
        main.gravityModifier = 0.12f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule emission = burst.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        ParticleSystem.ShapeModule shape = burst.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 34f;
        shape.radius = 0.02f;
        ParticleSystemRenderer renderer = burstObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = particleMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(burstObject, ImpactPath);
        Object.DestroyImmediate(burstObject);
        return saved.GetComponent<ParticleSystem>();
    }

    // "Assets/Prefabs/VictoryBurst.prefab": the win flourish. 170 embers explode from a small sphere
    // around the warden's centre (110 at once, 60 a fifth of a second later), rise, shrink and fade
    // over 1.4 seconds. Spawned by KnifeGameController.PlayVictory; destroys itself when done.
    static ParticleSystem CreateVictoryPrefab(Material particleMaterial)
    {
        var burstObject = new GameObject("VictoryBurst");
        ParticleSystem burst = burstObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = burst.main;
        main.loop = false;
        main.duration = 1.4f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.24f));
        main.gravityModifier = -0.15f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;
        ParticleSystem.EmissionModule emission = burst.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 110), new ParticleSystem.Burst(0.2f, 60) });
        ParticleSystem.ShapeModule shape = burst.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;
        ParticleSystem.VelocityOverLifetimeModule rise = burst.velocityOverLifetime;
        rise.enabled = true;
        rise.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        rise.y = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
        rise.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        ParticleSystem.SizeOverLifetimeModule shrink = burst.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(1f, 1f, 1f, 0f));
        ParticleSystemRenderer renderer = burstObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = particleMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(burstObject, VictoryPath);
        Object.DestroyImmediate(burstObject);
        return saved.GetComponent<ParticleSystem>();
    }

    // =====================================================================================================
    //  G. HUD: CANVAS AND THE FIVE SCREENS
    //  The HUD is one Canvas. Children are drawn in order, so the list below is also the layer order:
    //    HUD (Canvas + CanvasScaler + GraphicRaycaster)
    //      Top Scrim, Bottom Scrim           dark gradients that keep small type readable
    //      Safe Area (SafeAreaFitter)        everything the player must be able to see and touch
    //        Play HUD                        counters, route, pips, toasts (during a run)
    //        Intro Banner                    "WARD 02 / 03 - THE GRINNER"
    //        Title Screen                    wordmark, route with records, Begin button
    //        Cutting Report                  the end-of-run card
    //        Pause Menu
    //      Damage Flash                      red veil, on top of all screens
    //      Fade Veil                         black veil used by the scene transitions, on top of all
    //  Every screen except the scrims is a CanvasGroup so it can be shown and hidden as a unit.
    // =====================================================================================================

    // "HUD": drawn on top of everything (Screen Space Overlay), scaled from a 1080 x 1920 design. The
    // scale follows the WIDTH only (matchWidthOrHeight = 0), so portrait phones of any tallness get the
    // same horizontal layout and simply gain height at the top and bottom.
    static Canvas CreateCanvas()
    {
        GameObject canvasObject = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        // Portrait phones share a width, not a height: fix the width and let tall screens gain height.
        scaler.matchWidthOrHeight = 0f;
        return canvas;
    }

    // Draws the six UI sprites from code (seal mark, plain white, sword pip, pause bars, speaker,
    // scrim gradient), lays the scrims and the Safe Area, then calls one builder per screen and finally
    // puts the Damage Flash and the Fade Veil on top. Returns every reference the controller needs.
    // The plain white 8 x 8 sprite exists for one reason: an Image without a sprite ignores fillAmount.
    static HudReferences BuildHud(Transform canvas, TMP_FontAsset font)
    {
        var hud = new HudReferences();
        Sprite mark = GetSprite(NodeSpritePath, 96, 96, (x, y) => SdDiamond(x, y, 48f, 48f, 36f, 4f));
        Sprite white = GetSprite(WhiteSpritePath, 8, 8, (x, y) => -1f);
        Sprite sword = GetSprite(SwordSpritePath, 48, 112, SwordShape);
        Sprite pauseIcon = GetSprite(PauseSpritePath, 96, 96, (x, y) => Mathf.Min(
            SdBox(x, y, 35f, 48f, 8f, 27f, 5f), SdBox(x, y, 61f, 48f, 8f, 27f, 5f)));
        Sprite speakerIcon = GetSprite(SpeakerSpritePath, 112, 96, SpeakerShape);
        // The ramp lives in the top third of the strip. Stretched across a whole screen, a longer ramp shows 8-bit bands.
        Sprite scrim = GetGradientSprite(ScrimSpritePath, 8, 256, v => 1f - Mathf.SmoothStep(0.7f, 1f, v));

        Color scrimInk = new Color(Ink.r, Ink.g, Ink.b, 0.95f);

        // Scrims keep small type readable when a sword tip swings behind it.
        RectTransform topScrim = Panel(canvas, "Top Scrim", scrimInk, TopCentre, TopCentre, Vector2.zero, Vector2.zero, scrim).rectTransform;
        Strip(topScrim, true, 440f);
        topScrim.localEulerAngles = new Vector3(0f, 0f, 180f);
        RectTransform bottomScrim = Panel(canvas, "Bottom Scrim", scrimInk, BottomCentre, BottomCentre, Vector2.zero, Vector2.zero, scrim).rectTransform;
        Strip(bottomScrim, false, 720f);

        var safeObject = new GameObject("Safe Area", typeof(RectTransform));
        safeObject.transform.SetParent(canvas, false);
        RectTransform safe = safeObject.GetComponent<RectTransform>();
        Stretch(safe, Vector2.zero, Vector2.zero);
        safeObject.AddComponent<SafeAreaFitter>();

        BuildPlayHud(hud, safe, font, mark, sword, pauseIcon, speakerIcon, white);
        BuildIntroBanner(hud, safe, font);
        BuildTitleScreen(hud, safe, font, scrim, mark);
        BuildReport(hud, safe, font, mark);
        BuildPause(hud, safe, font);

        hud.damageFlash = Panel(canvas, "Damage Flash", new Color(Burnt.r, Burnt.g, Burnt.b, 0f), Centre, Centre, Vector2.zero, Vector2.zero);
        Stretch(hud.damageFlash.rectTransform, Vector2.zero, Vector2.zero);
        hud.fadeImage = Panel(canvas, "Fade Veil", new Color(Ink.r, Ink.g, Ink.b, 0f), Centre, Centre, Vector2.zero, Vector2.zero);
        Stretch(hud.fadeImage.rectTransform, Vector2.zero, Vector2.zero);
        return hud;
    }

    // Everything on screen during a run, top to bottom (design pixels, 1080 x 1920):
    //   wordmark (top left)                         pause and sound buttons (top right, 96 x 96)
    //   warden name (large, left)     ward index (right, on the steel line)
    //   route: a thin rail across the screen, an ember fill that grows left to right, three seals
    //   steel name (left)                            objective line (above the bottom scrim)
    //   PATCHES label + big counter + twelve tally segments (bottom left)
    //   THROWS label + big counter + sword pips, right-aligned in a layout group (bottom right)
    //   tally rule, then the action toast, the aim status and the throw hint above the counters
    // Names given here are the GameObject names you see in the hierarchy.
    static void BuildPlayHud(HudReferences hud, Transform safe, TMP_FontAsset font, Sprite mark, Sprite sword, Sprite pauseIcon, Sprite speakerIcon,
        Sprite white)
    {
        var playObject = new GameObject("Play HUD", typeof(RectTransform), typeof(CanvasGroup));
        playObject.transform.SetParent(safe, false);
        RectTransform play = playObject.GetComponent<RectTransform>();
        Stretch(play, Vector2.zero, Vector2.zero);
        hud.playHud = playObject.GetComponent<CanvasGroup>();

        Text(play, "Wordmark", "LANTERN WARD", 25, Bone, TextAlignmentOptions.Left, font, 7, TopLeft, TopLeft, new Vector2(76, -34), new Vector2(520, 60));
        hud.pauseButton = IconButton(play, "Pause Button", pauseIcon, TopRight, new Vector2(-76, -24), new Vector2(96, 96));
        hud.soundButton = IconButton(play, "Sound Button", speakerIcon, TopRight, new Vector2(-184, -24), new Vector2(96, 96));
        hud.soundSlash = Slash(hud.soundButton.transform);

        // The name runs the full width so every warden keeps the same size; the ward index sits on the steel line.
        hud.levelTitleText = Text(play, "Warden Name", "WICKJAW", 64, Bone, TextAlignmentOptions.Left, font, 3,
            TopLeft, TopLeft, new Vector2(70, -108), new Vector2(940, 92));
        hud.levelTitleText.fontSizeMin = 40;
        hud.routeReadoutText = Text(play, "Ward Index", "WARD 01  /  03", 17, Ember, TextAlignmentOptions.Right, font, 3,
            TopRight, TopRight, new Vector2(-76, -240), new Vector2(300, 30));

        Panel(play, "Route Rail", RailInk, TopCentre, TopCentre, new Vector2(0, -220), new Vector2(928, 3));
        Image routeInk = Panel(play, "Route Ink", Ember, TopCentre, TopCentre, new Vector2(0, -220), new Vector2(928, 3));
        Place(routeInk.rectTransform, TopCentre, new Vector2(0f, 0.5f), new Vector2(-464, -220), new Vector2(928, 3));
        SetHorizontalFill(routeInk, white);
        hud.campaignProgressFill = routeInk;
        hud.campaignNodes = new Image[3];
        for (int i = 0; i < hud.campaignNodes.Length; i++)
            hud.campaignNodes[i] = Panel(play, $"Ward Seal {i + 1}", SealDim, TopCentre, TopCentre, new Vector2(-464 + i * 464, -220), new Vector2(28, 28), mark);

        hud.weaponReadoutText = Text(play, "Steel Name", "STEEL  /  IVORY THORN", 17, Muted, TextAlignmentOptions.Left, font, 2.4f,
            TopLeft, TopLeft, new Vector2(76, -240), new Vector2(700, 30));

        Text(play, "Objective", "CLAIM ALL 12      A REPEAT HIT ENDS THE RUN", 16, Faint, TextAlignmentOptions.Center, font, 3,
            BottomCentre, BottomCentre, new Vector2(0, 486), new Vector2(960, 28));
        Text(play, "Patches Label", "PATCHES", 15, Faint, TextAlignmentOptions.Left, font, 4,
            BottomLeft, BottomLeft, new Vector2(72, 444), new Vector2(300, 26));
        hud.coverageCounter = Text(play, "Patches Counter", "00  /  12", 62, Bone, TextAlignmentOptions.Left, font, 1,
            BottomLeft, Centre, new Vector2(280, 400), new Vector2(420, 88));
        hud.coverageCounter.fontSizeMin = 40;
        hud.patchTally = new Image[12];
        for (int i = 0; i < hud.patchTally.Length; i++)
            hud.patchTally[i] = Panel(play, $"Patch Tally {i + 1:00}", TallyDim, BottomLeft, BottomLeft, new Vector2(72 + i * 40, 300), new Vector2(36, 22));

        Text(play, "Throws Label", "THROWS", 15, Faint, TextAlignmentOptions.Right, font, 4,
            BottomRight, BottomRight, new Vector2(-72, 444), new Vector2(300, 26));
        hud.knivesCounter = Text(play, "Throws Counter", "15", 62, Ember, TextAlignmentOptions.Right, font, 1,
            BottomRight, Centre, new Vector2(-180, 400), new Vector2(220, 88));
        hud.knivesCounter.fontSizeMin = 40;

        var pipObject = new GameObject("Sword Pips", typeof(RectTransform));
        pipObject.transform.SetParent(play, false);
        hud.pipContainer = pipObject.GetComponent<RectTransform>();
        Place(hud.pipContainer, BottomRight, BottomRight, new Vector2(-72, 300), new Vector2(412, 48));
        HorizontalLayoutGroup pipLayout = pipObject.AddComponent<HorizontalLayoutGroup>();
        pipLayout.spacing = 8f;
        pipLayout.childAlignment = TextAnchor.MiddleRight;
        pipLayout.childForceExpandWidth = false;
        pipLayout.childForceExpandHeight = false;
        pipLayout.childControlWidth = false;
        pipLayout.childControlHeight = false;
        pipLayout.reverseArrangement = true;
        hud.pipTemplate = Panel(hud.pipContainer, "Pip Template", new Color(1f, 0.62f, 0.26f), Centre, Centre, Vector2.zero, new Vector2(20, 46), sword);
        hud.pipTemplate.preserveAspect = true;
        hud.pipTemplate.gameObject.SetActive(false);

        Panel(play, "Tally Rule", RailInk, BottomCentre, BottomCentre, new Vector2(0, 480), new Vector2(928, 2));
        hud.toastText = Text(play, "Action Toast", string.Empty, 30, Bone, TextAlignmentOptions.Center, font, 3,
            BottomCentre, Centre, new Vector2(0, 240), new Vector2(920, 56));
        hud.aimStatusText = Text(play, "Aim Status", "FIND AN OPEN PATCH", 21, Muted, TextAlignmentOptions.Center, font, 3,
            BottomCentre, BottomCentre, new Vector2(0, 158), new Vector2(920, 38));
        hud.hintText = Text(play, "Throw Hint", "TAP TO THROW      SPACE OR ENTER: AIM CENTRE", 16, Faint, TextAlignmentOptions.Center, font, 2,
            BottomCentre, BottomCentre, new Vector2(0, 100), new Vector2(940, 30));
    }

    // The plate shown for about 1.6 seconds at the start of every ward: a dark band at 56% of the
    // height with "WARD nn / total" above the warden's name. Starts invisible and untouchable.
    static void BuildIntroBanner(HudReferences hud, Transform safe, TMP_FontAsset font)
    {
        var introObject = new GameObject("Intro Banner", typeof(RectTransform), typeof(CanvasGroup));
        introObject.transform.SetParent(safe, false);
        RectTransform intro = introObject.GetComponent<RectTransform>();
        Stretch(intro, Vector2.zero, Vector2.zero);
        hud.introBanner = introObject.GetComponent<CanvasGroup>();
        hud.introBanner.alpha = 0f;
        hud.introBanner.interactable = false;
        hud.introBanner.blocksRaycasts = false;

        RectTransform plate = Panel(intro, "Intro Plate", new Color(Ink.r, Ink.g, Ink.b, 0.72f), Centre, Centre, Vector2.zero, Vector2.zero).rectTransform;
        Place(plate, new Vector2(0.5f, 0.56f), Centre, Vector2.zero, new Vector2(1080, 168));
        hud.introKicker = Text(intro, "Intro Kicker", "WARD 01  /  03", 17, Ember, TextAlignmentOptions.Center, font, 6,
            new Vector2(0.5f, 0.56f), BottomCentre, new Vector2(0, 30), new Vector2(760, 30));
        hud.introTitle = Text(intro, "Intro Title", "WICKJAW", 70, Bone, TextAlignmentOptions.Center, font, 4,
            new Vector2(0.5f, 0.56f), BottomCentre, new Vector2(0, -66), new Vector2(940, 100));
    }

    // The menu. The wordmark is split and set vertically down the left and right edges ("LANTERN" and
    // "WARD") because a portrait screen has no room above the hero. Lower half: a kicker line, the
    // route with a seal, a name and a stored record for each warden, two lines of how-to, and the
    // single Begin button. This is the only screen visible when the scene starts.
    static void BuildTitleScreen(HudReferences hud, Transform safe, TMP_FontAsset font, Sprite scrim, Sprite mark)
    {
        var menuObject = new GameObject("Title Screen", typeof(RectTransform), typeof(CanvasGroup));
        menuObject.transform.SetParent(safe, false);
        RectTransform menu = menuObject.GetComponent<RectTransform>();
        Stretch(menu, Vector2.zero, Vector2.zero);
        hud.menuPanel = menuObject.GetComponent<CanvasGroup>();

        RectTransform veil = Panel(menu, "Title Veil", new Color(Ink.r, Ink.g, Ink.b, 0.97f), BottomCentre, BottomCentre, Vector2.zero, Vector2.zero, scrim).rectTransform;
        Strip(veil, false, 1120f);

        // The wordmark stands on either side of the hero instead of across it: a portrait screen has no room above.
        RectTransform lantern = Text(menu, "Wordmark Left", "LANTERN", 124, Bone, TextAlignmentOptions.Center, font, 12,
            new Vector2(0f, 0.5f), Centre, new Vector2(96, 250), new Vector2(760, 200)).rectTransform;
        lantern.localEulerAngles = new Vector3(0f, 0f, 90f);
        RectTransform ward = Text(menu, "Wordmark Right", "WARD", 124, Bone, TextAlignmentOptions.Center, font, 12,
            new Vector2(1f, 0.5f), Centre, new Vector2(-96, 250), new Vector2(520, 200)).rectTransform;
        ward.localEulerAngles = new Vector3(0f, 0f, 90f);

        Text(menu, "Title Kicker", "A CUTTING TRIAL IN THREE WARDS", 17, Ember, TextAlignmentOptions.Center, font, 5,
            BottomCentre, BottomCentre, new Vector2(0, 790), new Vector2(800, 32));
        Panel(menu, "Title Route", RailInk, BottomCentre, BottomCentre, new Vector2(0, 742), new Vector2(800, 2));
        string[] wardens = { "WICKJAW", "THE GRINNER", "HOLLOW CROWN" };
        for (int i = 0; i < wardens.Length; i++)
        {
            Panel(menu, $"Title Seal {i + 1}", Bone, BottomCentre, BottomCentre, new Vector2(-400 + i * 400, 742), new Vector2(28, 28), mark);
            Text(menu, $"Title Warden {i + 1}", wardens[i], 15, Muted, TextAlignmentOptions.Center, font, 3,
                BottomCentre, BottomCentre, new Vector2(-400 + i * 400, 700), new Vector2(280, 28));
            hud.titleRecords[i] = Text(menu, $"Title Record {i + 1}", "UNSEALED", 14, Faint, TextAlignmentOptions.Center, font, 3,
                BottomCentre, BottomCentre, new Vector2(-400 + i * 400, 666), new Vector2(280, 24));
        }

        Text(menu, "Title How To", "Tap to throw. Claim all twelve patches.\nA hit on a lit patch ends the run.", 21, Muted,
            TextAlignmentOptions.Center, font, 0.5f, BottomCentre, BottomCentre, new Vector2(0, 560), new Vector2(820, 104), false);
        hud.startButton = LabelButton(menu, "Begin Button", "BEGIN THE WARD", BottomCentre, new Vector2(0, 430), new Vector2(720, 116), Ember, Ink, font, 24);
    }

    // The end-of-run card: a full-screen veil so the warden with its swords shows as a silhouette behind
    // it, then (top to bottom) an ember rule, "CUTTING REPORT / WARD nn", the headline, the subtitle,
    // up to three seals (one per sword left on a win), the stats line, the main button (its label is
    // rewritten by EndGame) and the "BACK TO TITLE" button. Starts invisible and untouchable.
    static void BuildReport(HudReferences hud, Transform safe, TMP_FontAsset font, Sprite mark)
    {
        var reportObject = new GameObject("Cutting Report", typeof(RectTransform), typeof(CanvasGroup));
        reportObject.transform.SetParent(safe, false);
        RectTransform report = reportObject.GetComponent<RectTransform>();
        Stretch(report, Vector2.zero, Vector2.zero);
        hud.endPanel = reportObject.GetComponent<CanvasGroup>();
        hud.endPanel.alpha = 0f;
        hud.endPanel.interactable = false;
        hud.endPanel.blocksRaycasts = false;

        // A veil built at zero size never draws; stretch it or the report floats on the lantern glare.
        Stretch(Panel(report, "Report Veil", new Color(Ink.r, Ink.g, Ink.b, 0.93f), Centre, Centre, Vector2.zero, Vector2.zero).rectTransform,
            Vector2.zero, Vector2.zero);
        Panel(report, "Report Rule", Ember, Centre, Centre, new Vector2(0, 330), new Vector2(720, 3));
        hud.endKicker = Text(report, "Report Kicker", "CUTTING REPORT  /  WARD 01", 15, Ember, TextAlignmentOptions.Center, font, 5,
            Centre, TopCentre, new Vector2(0, 316), new Vector2(800, 30));
        hud.endTitle = Text(report, "End Title", string.Empty, 56, Bone, TextAlignmentOptions.Center, font, 4,
            Centre, Centre, new Vector2(0, 224), new Vector2(940, 104));
        hud.endTitle.fontSizeMin = 36;
        hud.endSubtitle = Text(report, "End Subtitle", string.Empty, 18, Muted, TextAlignmentOptions.Center, font, 0.5f,
            Centre, TopCentre, new Vector2(0, 160), new Vector2(860, 76), false);
        hud.endSeals = new Image[3];
        for (int i = 0; i < hud.endSeals.Length; i++)
            hud.endSeals[i] = Panel(report, $"Report Seal {i + 1}", SealDim, Centre, Centre, new Vector2(-76 + i * 76, 112), new Vector2(40, 40), mark);
        hud.endStats = Text(report, "End Stats", string.Empty, 17, Bone, TextAlignmentOptions.Center, font, 2,
            Centre, TopCentre, new Vector2(0, 84), new Vector2(860, 32));
        hud.restartButton = LabelButton(report, "Report Button", "TRY THIS WARD AGAIN", Centre, new Vector2(0, -88), new Vector2(720, 116), Ember, Ink, font, 23);
        hud.endActionLabel = hud.restartButton.GetComponentInChildren<TMP_Text>();
        hud.endTitleButton = LabelButton(report, "Title Button", "BACK TO TITLE", Centre, new Vector2(0, -204), new Vector2(520, 64), Color.clear, Muted, font, 16);
    }

    // "PAUSED" over a veil, with Resume, Restart Ward and Quit to Title. Starts invisible and untouchable.
    static void BuildPause(HudReferences hud, Transform safe, TMP_FontAsset font)
    {
        var pauseObject = new GameObject("Pause Menu", typeof(RectTransform), typeof(CanvasGroup));
        pauseObject.transform.SetParent(safe, false);
        RectTransform pause = pauseObject.GetComponent<RectTransform>();
        Stretch(pause, Vector2.zero, Vector2.zero);
        hud.pausePanel = pauseObject.GetComponent<CanvasGroup>();
        hud.pausePanel.alpha = 0f;
        hud.pausePanel.interactable = false;
        hud.pausePanel.blocksRaycasts = false;

        Stretch(Panel(pause, "Pause Veil", new Color(Ink.r, Ink.g, Ink.b, 0.9f), Centre, Centre, Vector2.zero, Vector2.zero).rectTransform,
            Vector2.zero, Vector2.zero);
        Text(pause, "Pause Title", "PAUSED", 62, Bone, TextAlignmentOptions.Center, font, 10, Centre, Centre, new Vector2(0, 300), new Vector2(800, 110));
        hud.resumeButton = LabelButton(pause, "Resume Button", "RESUME", Centre, new Vector2(0, 110), new Vector2(680, 108), Ember, Ink, font, 24);
        hud.pauseRestartButton = LabelButton(pause, "Pause Restart Button", "RESTART WARD", Centre, new Vector2(0, -22), new Vector2(680, 100), ButtonInk, Bone, font, 22);
        hud.pauseQuitButton = LabelButton(pause, "Pause Quit Button", "QUIT TO TITLE", Centre, new Vector2(0, -150), new Vector2(680, 84), Color.clear, Muted, font, 17);
    }

    // =====================================================================================================
    //  H. UI LAYOUT HELPERS
    //  Small building blocks. All sizes and positions are in reference pixels of the 1080 x 1920 design.
    // =====================================================================================================

    // Pins a RectTransform to a single anchor point: both anchors become 'anchor', the pivot becomes
    // 'pivot', then 'position' is the offset from the anchor and 'size' the width and height.
    static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    // Makes a RectTransform fill its parent. offsetMin is the left/bottom margin, offsetMax is the
    // right/top margin with the sign reversed (so (-24, -24) leaves 24 pixels on the right and top).
    // A rect left at size zero never draws: every full-screen veil goes through this.
    static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    // A band across the full width of its parent, attached to the top or the bottom edge, 'height'
    // pixels tall. Used for the scrims and the title veil.
    static void Strip(RectTransform rect, bool top, float height)
    {
        rect.anchorMin = new Vector2(0f, top ? 1f : 0f);
        rect.anchorMax = new Vector2(1f, top ? 1f : 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, top ? -height * 0.5f : height * 0.5f);
        rect.sizeDelta = new Vector2(0f, height);
    }

    // One TextMeshPro label. Bold unless asked otherwise, letter-spaced, auto-sized between 72% and
    // 100% of the requested size (so long names still fit), wrapping normally, truncated on overflow,
    // and never a raycast target (labels must not eat taps meant for buttons).
    static TMP_Text Text(Transform parent, string name, string value, float fontSize, Color color, TextAlignmentOptions alignment,
        TMP_FontAsset font, float characterSpacing, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, bool bold = true)
    {
        var textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        Place(textObject.GetComponent<RectTransform>(), anchor, pivot, position, size);

        TMP_Text text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        text.alignment = alignment;
        text.color = color;
        text.characterSpacing = characterSpacing;
        text.enableAutoSizing = true;
        text.fontSizeMin = Mathf.Max(10f, fontSize * 0.72f);
        text.fontSizeMax = fontSize;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.overflowMode = TextOverflowModes.Truncate;
        text.raycastTarget = false;
        return text;
    }

    // A plain coloured Image, or a sprite when one is given. Not a raycast target. Used for scrims,
    // veils, rules, rails, seals, tally segments, pips and button icons.
    static Image Panel(Transform parent, string name, Color color, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, Sprite sprite = null)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Place(imageObject.GetComponent<RectTransform>(), anchor, pivot, position, size);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    // A square button without a label: the ink background is the button, and one icon child fills it
    // with a 24 pixel margin (pause and sound).
    static Button IconButton(Transform parent, string name, Sprite icon, Vector2 anchor, Vector2 position, Vector2 size)
    {
        Button button = LabelButton(parent, name, string.Empty, anchor, position, size, ButtonInk, Bone, null, 1f);
        Image image = Panel(button.transform, name + " Icon", Bone, Centre, Centre, Vector2.zero, new Vector2(100, 100), icon);
        image.preserveAspect = true;
        Stretch(image.rectTransform, new Vector2(24, 24), new Vector2(-24, -24));
        return button;
    }

    // The one button builder. An Image (the only raycast target the HUD has) with a Button on the same
    // object; when a label is given, a TMP child is stretched inside it with a 48/12 pixel margin.
    // Pressed feedback is a grey tint multiplier on the background (see the note further down).
    static Button LabelButton(Transform parent, string name, string label, Vector2 anchor, Vector2 position, Vector2 size,
        Color background, Color foreground, TMP_FontAsset font, float fontSize)
    {
        var buttonObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        Place(buttonObject.GetComponent<RectTransform>(), anchor, anchor, position, size);
        Image image = buttonObject.GetComponent<Image>();
        image.color = background;
        image.raycastTarget = true;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        // The tint multiplies the image colour, so it stays near white. Tinting with the background squared it.
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.72f, 0.72f, 0.72f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;

        if (!string.IsNullOrEmpty(label) && font != null)
        {
            TMP_Text text = Text(buttonObject.transform, name + " Label", label, fontSize, foreground, TextAlignmentOptions.Center, font, 1.8f,
                Centre, Centre, Vector2.zero, new Vector2(100f, 40f));
            Stretch(text.rectTransform, new Vector2(48, 12), new Vector2(-48, -12));
        }
        return button;
    }

    // The short diagonal bar that crosses the speaker icon while sound is off. Starts disabled;
    // KnifeGameController.ApplySoundState switches it.
    static Image Slash(Transform parent)
    {
        Image slash = Panel(parent, "Sound Slash", Burnt, Centre, Centre, Vector2.zero, new Vector2(88, 8));
        slash.rectTransform.localEulerAngles = new Vector3(0f, 0f, -45f);
        slash.enabled = false;
        return slash;
    }

    // Turns an Image into a left-to-right progress bar. Used once, for "Route Ink": the controller sets
    // fillAmount to the share of wards already sealed.
    static void SetHorizontalFill(Image image, Sprite fill)
    {
        // A sprite-less Image draws as Simple and ignores fillAmount, so the fill needs any white sprite.
        image.sprite = fill;
        image.type = Image.Type.Filled;
        image.fillMethod = Image.FillMethod.Horizontal;
        image.fillOrigin = (int)Image.OriginHorizontal.Left;
        image.fillAmount = 0f;
        image.raycastTarget = false;
    }

    // =====================================================================================================
    //  I. GENERATED ART: SPRITES, TEXTURES AND SIGNED-DISTANCE SHAPES
    //  No image files are authored by hand. Each PNG below is computed pixel by pixel, written into
    //  Assets/KnifeHitMaterials and imported by Unity. Shapes are signed distance fields (SDF):
    //  a function returns a number per pixel, negative inside the shape and positive outside, and
    //  WriteShape turns it into anti-aliased alpha.
    // =====================================================================================================

    // Generated art is always rewritten: every asset is a pure function of the code below, and a stale file
    // silently keeps the old shape after a tweak.
    static Sprite GetSprite(string path, int width, int height, System.Func<float, float, float> shape)
    {
        WriteShape(path, width, height, shape);
        return ImportSprite(path);
    }

    // A white texture whose alpha varies with height (used as a sprite for the scrims).
    static Sprite GetGradientSprite(string path, int width, int height, System.Func<float, float> alpha)
    {
        WriteGradient(path, width, height, alpha);
        return ImportSprite(path);
    }

    // Radial falloff: alpha runs from 1 at the centre to 0 at the edge, shaped by the exponent.
    static Texture2D GetTexture(string path, int size, float exponent)
    {
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            Vector2 centre = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), centre) / (size * 0.5f);
                    byte a = (byte)(Mathf.Pow(Mathf.Clamp01(1f - distance), exponent) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Makes sure a generated PNG is imported as one sprite: single mode, alpha kept, no mipmaps,
    // clamped edges, bilinear filtering. Only touches the importer when the type is not Sprite yet.
    static Sprite ImportSprite(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Rasterises a signed distance field with 4x4 supersampling: negative inside, positive outside.
    static void WriteShape(string path, int width, int height, System.Func<float, float, float> shape)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        const int samples = 4;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        if (shape(x + (sx + 0.5f) / samples, y + (sy + 0.5f) / samples) <= 0f)
                            inside++;
                    }
                }
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(inside * 255 / (samples * samples)));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    // Writes a white texture whose alpha column by column follows the function of height
    // (0 at the bottom row, 1 at the top row).
    static void WriteGradient(string path, int width, int height, System.Func<float, float> alpha)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            byte a = (byte)(Mathf.Clamp01(alpha(y / (height - 1f)) * 255f));
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = new Color32(255, 255, 255, a);
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    // The sword pip icon, drawn on a 48 x 112 canvas: a pointed blade, a guard, a grip and a round
    // pommel. Min of several distances is the union of the shapes.
    static float SwordShape(float x, float y)
    {
        float blade = SdPolygon(x, y, new[] { new Vector2(24f, 110f), new Vector2(15f, 46f), new Vector2(33f, 46f) });
        float guard = SdBox(x, y, 24f, 42f, 19f, 3.5f, 2f);
        float grip = SdBox(x, y, 24f, 26f, 5f, 11f, 3f);
        float pommel = SdCircle(x, y, 24f, 8f, 6f);
        return Mathf.Min(Mathf.Min(blade, guard), Mathf.Min(grip, pommel));
    }

    // The speaker icon, drawn on a 112 x 96 canvas: the cabinet and cone as one polygon, plus two arcs
    // of sound. (The pause icon is two rounded bars, defined inline in BuildHud.)
    static float SpeakerShape(float x, float y)
    {
        float body = SdPolygon(x, y, new[]
        {
            new Vector2(14f, 36f), new Vector2(38f, 36f), new Vector2(60f, 16f), new Vector2(60f, 80f), new Vector2(38f, 60f), new Vector2(14f, 60f)
        });
        float innerWave = SdArc(x, y, 64f, 48f, 19f, 3.5f, -40f, 40f);
        float outerWave = SdArc(x, y, 64f, 48f, 33f, 3.5f, -36f, 36f);
        return Mathf.Min(body, Mathf.Min(innerWave, outerWave));
    }

    // Signed distance to a rounded box: centre, half width, half height, corner radius.
    static float SdBox(float x, float y, float cx, float cy, float halfWidth, float halfHeight, float radius)
    {
        float dx = Mathf.Abs(x - cx) - halfWidth + radius;
        float dy = Mathf.Abs(y - cy) - halfHeight + radius;
        float ox = Mathf.Max(dx, 0f);
        float oy = Mathf.Max(dy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
    }

    // Signed distance to a circle.
    static float SdCircle(float x, float y, float cx, float cy, float radius)
    {
        return Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - radius;
    }

    // A seal: a rounded square turned 45 degrees. `reach` is roughly the half-diagonal.
    static float SdDiamond(float x, float y, float cx, float cy, float reach, float corner)
    {
        const float c = 0.70710678f;
        float half = reach * c;
        float dx = Mathf.Abs((x - cx) * c + (y - cy) * c) - half + corner;
        float dy = Mathf.Abs((y - cy) * c - (x - cx) * c) - half + corner;
        float ox = Mathf.Max(dx, 0f);
        float oy = Mathf.Max(dy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - corner;
    }

    // Signed distance to a ring of the given thickness, limited to the arc between two angles in
    // degrees (0 = +X, growing counter-clockwise). Pixels outside the arc return 1, i.e. "outside".
    static float SdArc(float x, float y, float cx, float cy, float radius, float thickness, float fromDegrees, float toDegrees)
    {
        float angle = Mathf.Atan2(y - cy, x - cx) * Mathf.Rad2Deg;
        if (angle < fromDegrees || angle > toDegrees)
            return 1f;
        return Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - radius) - thickness;
    }

    // Signed distance to a convex polygon given by its corner points, in any winding order (the sign
    // of the signed area decides which side is the inside).
    static float SdPolygon(float x, float y, Vector2[] points)
    {
        float area = 0f;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            area += a.x * b.y - b.x * a.y;
        }
        float winding = area >= 0f ? 1f : -1f;

        float distance = float.NegativeInfinity;
        for (int i = 0; i < points.Length; i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[(i + 1) % points.Length];
            Vector2 edge = b - a;
            float cross = edge.x * (y - a.y) - edge.y * (x - a.x);
            distance = Mathf.Max(distance, -winding * cross / edge.magnitude);
        }
        return distance;
    }

    // =====================================================================================================
    //  J. SMALL UTILITIES
    // =====================================================================================================

    // "EventSystem" with the Input System UI module and its default actions, which is what makes the
    // buttons react to mouse and touch. Keyboard navigation events are switched off, so the arrow keys
    // never move a UI selection while the player aims.
    static void CreateInputEventSystem()
    {
        var eventSystemObject = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        EventSystem eventSystem = eventSystemObject.GetComponent<EventSystem>();
        eventSystem.sendNavigationEvents = false;
        eventSystemObject.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    // Adds the scene to the build settings, or re-enables it if it is already in the list.
    static void AddSceneToBuildSettings(string scenePath)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path != scenePath)
                continue;
            scenes[i] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = scenes.ToArray();
            return;
        }
        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // Creates parent/folder in the AssetDatabase when it does not exist yet.
    static void EnsureFolder(string parent, string folder)
    {
        string path = parent + "/" + folder;
        if (!AssetDatabase.IsValidFolder(path))
            AssetDatabase.CreateFolder(parent, folder);
    }

    // "F0792B" -> Color. The value is taken as authored (sRGB), which is what inspector and uGUI
    // colours expect; shaders that want linear values convert it themselves.
    static Color Hex(string value)
    {
        ColorUtility.TryParseHtmlString("#" + value, out Color color);
        return color;
    }
}
