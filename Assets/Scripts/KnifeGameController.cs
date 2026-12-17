// =====================================================================================================
//  LANTERN WARD - KnifeGameController.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    The game brain. ONE component, on the scene object "Lantern Ward Campaign", that
//      - owns the run's state machine  (Menu -> Playing -> Paused / Won / Lost -> ...),
//      - turns input into sword throws,
//      - receives every throw's outcome and decides win / lose,
//      - drives the whole HUD (counters, route line, toasts, report card),
//      - runs the screen transitions (fade to black, swap warden, intro banner),
//      - triggers all feedback (camera shake, impact light, particles, damage flash),
//      - and synthesises every sound effect and the music loop in code, so no audio files are needed.
//
//  COLLABORATORS (all wired by Assets/Editor/LanternWardSetup.cs)
//    RotatingTarget          the warden: spun, reset, queried, coloured
//    KnifeProjectile         the sword in flight; reports back through RegisterHit / RegisterCollision /
//                            RegisterMiss
//    BossLevelDefinition[]   the three wards, in play order (campaignLevels)
//    CameraFraming           camera poses + shake offset
//    LanternBackdrop         the "light grows with progress" backdrop
//    UGUI CanvasGroups, TMP_Text, Image   every HUD element, referenced by name in the Inspector
//    AudioSource x2          one for effects, one for music
//    Light + 2 ParticleSystem prefabs    impact flash / burst, and the victory burst
//
//  RULES OF THE HOUSE (keep these when changing the file)
//    - State changes only through the dedicated methods: ResetGame (-> Playing), ShowMenu (-> Menu),
//      PauseGame (-> Paused), ResumeGame (-> Playing), EndGame (-> Won / Lost).
//    - At most one sword is in flight: 'activeProjectile' is set on throw and cleared when it resolves.
//    - A throw consumes a sword when it is LAUNCHED, not when it lands.
//    - All UI animation uses Time.unscaledDeltaTime, because Pause sets Time.timeScale to 0.
//    - HUD text is only written through RefreshHud / UpdateCampaignHud / the EndGame block.
//    - Each fade, banner and flash owns one Coroutine field, so a new one can always stop the old one.
//    - Awake resets every runtime field by hand: Play mode may start without a domain reload.
//
//  SECTION MAP
//     1. Constants, preference keys, palette
//     2. Inspector fields (grouped by panel)
//     3. Public state (State, CurrentLevelIndex, RemainingKnives ...)
//     4. Runtime state (coroutines, clips, flags)
//     5. Unity lifecycle (Awake, Start, OnDestroy, OnApplicationPause)
//     6. Input and aiming (Update, TryThrowAt, TryThrowAlongRay, UpdateAimPreview)
//     7. Outcomes (ConsumeKnife, RegisterHit, RegisterMiss, RegisterCollision)
//     8. Flow (ResetGame, ShowMenu, BeginCampaign, Pause, Resume, Restart, Quit, transitions, SwapWard)
//     9. Records (best throws per warden)
//    10. HUD (UpdateCampaignHud, EndGame, RefreshHud, RebuildPips)
//    11. Feedback (toasts, banner, fades, flashes, pulses, shake, impact, victory)
//    12. Audio (sound state, clip synthesis, music loop)
// =====================================================================================================
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class KnifeGameController : MonoBehaviour
{
    // =====================================================================================================
    //  1. CONSTANTS, PREFERENCE KEYS, PALETTE
    // =====================================================================================================

    // The five places the game can be. Every method that cares checks State before doing anything.
    public enum RunState { Menu, Playing, Won, Lost, Paused }

    // PlayerPrefs keys. PlayerPrefs is saved in OnDestroy and whenever the sound toggle or a record changes.
    const string SoundPrefKey = "LanternWard.Sound";
    const string RecordPrefKey = "LanternWard.Best.";
    // Phones have no keyboard; only a desktop build owes the player the aiming keys.
    static readonly string ThrowHint = Application.isMobilePlatform
        ? "TAP TO THROW"
        : "TAP TO THROW      SPACE OR ENTER: AIM CENTRE";
    const float Tau = Mathf.PI * 2f;

    // The UI palette, matching the art direction (ember orange and burnt red on soot, bone for priority).
    // These are plain sRGB-style values: UGUI colours are NOT sent through the linear shader path.
    static readonly Color Bone = new Color(0.965f, 0.882f, 0.737f);
    static readonly Color Ember = new Color(0.965f, 0.49f, 0.17f);
    static readonly Color Burnt = new Color(1f, 0.33f, 0.16f);
    static readonly Color Muted = new Color(0.85f, 0.67f, 0.5f);
    static readonly Color Faint = new Color(0.66f, 0.47f, 0.32f);
    static readonly Color PipFull = new Color(1f, 0.62f, 0.26f);
    static readonly Color PipEmpty = new Color(0.36f, 0.21f, 0.14f, 0.7f);
    static readonly Color TallyLit = new Color(1f, 0.56f, 0.16f);
    static readonly Color TallyDim = new Color(0.36f, 0.2f, 0.13f);
    static readonly Color SealDim = new Color(0.38f, 0.22f, 0.14f, 0.9f);

    // =====================================================================================================
    //  2. INSPECTOR FIELDS - every reference the controller needs. Nothing is found by name at runtime;
    //     Assets/Editor/LanternWardSetup.cs assigns all of them when it builds the scene.
    // =====================================================================================================

    [Header("Gameplay")]
    public RotatingTarget target;
    public GameObject knifePrefab;
    public Transform launchPoint;
    public Camera gameplayCamera;
    public CameraFraming cameraFraming;
    public LanternBackdrop backdrop;
    [Tooltip("Bosses are loaded in order from the three reusable level definitions.")]
    public BossLevelDefinition[] campaignLevels = new BossLevelDefinition[0];

    // Shown only while Playing. Hidden by EndGame (report) and ShowMenu (title).
    [Header("Play HUD")]
    public CanvasGroup playHud;
    public TMP_Text coverageCounter;
    public TMP_Text knivesCounter;
    public Image[] patchTally = new Image[0];
    public RectTransform pipContainer;
    public Image pipTemplate;
    public TMP_Text toastText;
    public TMP_Text hintText;
    public TMP_Text aimStatusText;
    public TMP_Text levelTitleText;
    public TMP_Text weaponReadoutText;
    public TMP_Text routeReadoutText;
    public Image campaignProgressFill;
    public Image[] campaignNodes = new Image[0];

    // The title screen. 'titleRecords' shows the best result under each warden's name.
    [Header("Title")]
    public CanvasGroup menuPanel;
    public Button startButton;
    [Tooltip("One per warden, under its name on the title route. Shows the fewest throws the warden was sealed in.")]
    public TMP_Text[] titleRecords = new TMP_Text[0];

    // The pause menu. pauseButton lives in the Play HUD; the other three live inside the menu itself.
    [Header("Pause")]
    public CanvasGroup pausePanel;
    public Button pauseButton;
    public Button resumeButton;
    public Button pauseRestartButton;
    public Button pauseQuitButton;

    // The "cutting report" shown after every win or loss. endSeals are the three rank diamonds;
    // endActionLabel is the text of restartButton; endTitleButton is the secondary "BACK TO TITLE".
    [Header("Cutting report")]
    public CanvasGroup endPanel;
    public TMP_Text endKicker;
    public TMP_Text endTitle;
    public TMP_Text endSubtitle;
    public TMP_Text endStats;
    public Image[] endSeals = new Image[0];
    public TMP_Text endActionLabel;
    public Button restartButton;
    public Button endTitleButton;

    // Overlays and sound: the intro name plate, the full-screen fade, the red damage flash, and the
    // sound toggle ('soundSlash' is the line drawn across the speaker icon when muted).
    [Header("Transition and sound")]
    public CanvasGroup introBanner;
    public TMP_Text introKicker;
    public TMP_Text introTitle;
    public Image fadeImage;
    public Image damageFlash;
    public Button soundButton;
    public Image soundSlash;

    // Feel: how strong the impact light is, how bright and how fast the warden turns on the title
    // screen, and how hard the camera shakes on a hit versus a collision.
    [Header("Feedback")]
    public AudioSource audioSource;
    public AudioSource musicSource;
    public Light impactLight;
    public ParticleSystem impactBurstPrefab;
    public ParticleSystem victoryBurstPrefab;
    public float impactLightIntensity = 6f;
    [Range(0f, 1f)] public float titleGlowLevel = 0.6f;
    [Range(0f, 1f)] public float titleSpinScale = 0.22f;
    [Min(0f)] public float hitShake = 0.022f;
    [Min(0f)] public float collisionShake = 0.06f;

    // =====================================================================================================
    //  3. PUBLIC STATE - read by the HUD, the projectile and the tests; written only inside this class.
    // =====================================================================================================

    public RunState State { get; private set; } = RunState.Playing;
    public int CurrentLevelIndex { get; private set; }
    public int RemainingKnives { get; private set; }
    public bool ProjectileInFlight => activeProjectile != null;
    public int CoveredCount => target != null ? target.CoveredCount : 0;

    // The ward being played, or null in a test scene that has no campaign data.
    BossLevelDefinition CurrentLevel => campaignLevels != null
        && CurrentLevelIndex >= 0
        && CurrentLevelIndex < campaignLevels.Length
        ? campaignLevels[CurrentLevelIndex]
        : null;
    // Swords for this run: the level asset's inventory, else the coverage asset's, else 15.
    int KnifeBudget => CurrentLevel != null
        ? Mathf.Max(1, CurrentLevel.knifeInventory)
        : target != null && target.coverageDefinition != null
            ? target.coverageDefinition.KnifeInventory
            : 15;

    // =====================================================================================================
    //  4. RUNTIME STATE (private) - rebuilt from scratch in Awake on every Play.
    // =====================================================================================================

    readonly List<Image> pips = new List<Image>();   // one sword icon per remaining throw (see RebuildPips)
    GameObject activeProjectile;                     // the sword currently in flight, or null
    ParticleSystem victoryBurst;
    Vector3 cameraRestLocalPosition;
    Quaternion firstWardRotation = Quaternion.Euler(8f, 16f, -4f);   // pose every warden starts from

    // One handle per animated thing, so starting a new one can stop the old one (see StopFeedback).
    Coroutine cameraShakeRoutine;
    Coroutine toastRoutine;
    Coroutine hintRoutine;
    Coroutine flashRoutine;
    Coroutine bannerRoutine;
    Coroutine reportRoutine;
    Coroutine fadeRoutine;
    Coroutine transitionRoutine;                    // the fade-to-ward / fade-to-menu sequence

    // All clips are generated in Awake and destroyed in OnDestroy. There are no audio files.
    AudioClip hitClip;
    AudioClip collisionClip;
    AudioClip cutClip;
    AudioClip rejectClip;
    AudioClip winClip;
    AudioClip loseClip;
    AudioClip throwClip;
    AudioClip uiClip;
    AudioClip musicClip;
    bool soundEnabled = true;
    bool hintSeen;                                   // the "TAP TO THROW" hint is shown only until the first throw

    // =====================================================================================================
    //  5. UNITY LIFECYCLE
    // =====================================================================================================

    // Sets up everything that has to exist before the first frame: frame rate, audio sources and the
    // synthesized clips, the saved sound preference, and fallback lookups for the camera and backdrop
    // (useful in the tests, which build a controller by hand instead of through the scene).
    void Awake()
    {
        // Play mode can start without a domain reload, so every runtime field is reset here.
        pips.Clear();
        activeProjectile = null;
        victoryBurst = null;
        hintSeen = false;
        cameraShakeRoutine = null;
        toastRoutine = null;
        hintRoutine = null;
        flashRoutine = null;
        bannerRoutine = null;
        reportRoutine = null;
        fadeRoutine = null;
        transitionRoutine = null;
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        if (gameplayCamera == null)
            gameplayCamera = Camera.main;
        if (gameplayCamera != null)
        {
            cameraRestLocalPosition = gameplayCamera.transform.localPosition;
            if (cameraFraming == null)
                cameraFraming = gameplayCamera.GetComponent<CameraFraming>();
        }
        if (backdrop == null)
            backdrop = FindAnyObjectByType<LanternBackdrop>();

        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0f;
        audioSource.playOnAwake = false;
        if (musicSource == null)
            musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.spatialBlend = 0f;
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.volume = 0.6f;

        CreateFeedbackClips();
        musicClip = CreateMusicLoop();
        musicSource.clip = musicClip;
        soundEnabled = PlayerPrefs.GetInt(SoundPrefKey, 1) != 0;
        ApplySoundState();
        musicSource.Play();
    }

    // First frame: adopt the warden placed in the scene, sync with the first ward's sword, prepare a
    // run (ResetGame) and then, if a title screen exists, show it. Test scenes have no menuPanel and
    // therefore start directly in the Playing state.
    void Start()
    {
        if (target == null)
            target = FindAnyObjectByType<RotatingTarget>();
        if (target != null)
            firstWardRotation = target.transform.rotation;
        CurrentLevelIndex = Mathf.Clamp(CurrentLevelIndex, 0,
            Mathf.Max(0, campaignLevels != null ? campaignLevels.Length - 1 : 0));
        if (CurrentLevel != null && CurrentLevel.swordPrefab != null)
            knifePrefab = CurrentLevel.swordPrefab;
        ResetGame();
        if (menuPanel != null)
            ShowMenu();
    }

    // Frees the generated clips (they are Unity objects, not assets) and flushes PlayerPrefs to disk.
    void OnDestroy()
    {
        DestroyClip(hitClip);
        DestroyClip(collisionClip);
        DestroyClip(cutClip);
        DestroyClip(rejectClip);
        DestroyClip(winClip);
        DestroyClip(loseClip);
        DestroyClip(throwClip);
        DestroyClip(uiClip);
        DestroyClip(musicClip);
        PlayerPrefs.Save();
    }

    // Sent by Unity when the app is sent to the background (phone home button, alt-tab). A run that
    // is in progress pauses itself so the warden cannot keep turning unseen.
    void OnApplicationPause(bool paused)
    {
        if (paused && State == RunState.Playing)
            PauseGame();
    }

    // =====================================================================================================
    //  6. INPUT AND AIMING
    // =====================================================================================================

    // Once per frame, in this order:
    //   1. Let the impact light cool down.
    //   2. Esc / P toggles pause (only while Playing or Paused).
    //   3. Unless Playing: hide the aim reticle and do nothing else. This is what makes every other
    //      state ignore input.
    //   4. Update the aim reticle and status line under the pointer.
    //   5. Only one sword may be in the air: stop here while one is.
    //   6. A new press throws: touch first (phones), then mouse (desktop), then Space / Enter aimed at
    //      the centre of the screen. Pointer presses over a UI button are ignored, so tapping the pause
    //      button does not also throw a sword.
    // Input is read through the Input System (UnityEngine.InputSystem), not the old Input class.
    void Update()
    {
        if (impactLight != null && impactLight.intensity > 0f)
            impactLight.intensity = Mathf.MoveTowards(impactLight.intensity, 0f, Time.unscaledDeltaTime * impactLightIntensity * 5f);

        if (State == RunState.Paused || State == RunState.Playing)
        {
            if (Keyboard.current != null
                && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame))
            {
                if (State == RunState.Paused)
                    ResumeGame();
                else
                    PauseGame();
                return;
            }
        }

        if (State != RunState.Playing)
        {
            if (target != null)
                target.HideAimPreview();
            return;
        }

        UpdateAimPreview();
        if (ProjectileInFlight)
            return;

        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            Vector2 position = Touchscreen.current.primaryTouch.position.ReadValue();
            int pointerId = Touchscreen.current.primaryTouch.touchId.ReadValue();
            TryThrowAt(position, pointerId, true);
            return;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryThrowAt(Mouse.current.position.ReadValue(), -1, true);
            return;
        }

        if (Keyboard.current != null
            && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
        {
            TryThrowAt(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), -1, false);
        }
    }

    // Screen position -> camera ray -> TryThrowAlongRay. 'checkUI' rejects presses that land on a
    // button; 'pointerId' tells the EventSystem which pointer to test (touch id, or -1 for a mouse).
    public bool TryThrowAt(Vector2 screenPosition, int pointerId = -1, bool checkUI = true)
    {
        if (gameplayCamera == null)
            return false;
        if (checkUI && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId))
            return false;

        return TryThrowAlongRay(gameplayCamera.ScreenPointToRay(screenPosition));
    }

    // The single entry point for every throw (input, tests and scripts all come through here).
    //  1. Refuse unless Playing with a target, camera, launch point, sword prefab and at least one sword.
    //  2. Cast the ray at the warden. If it misses, say so with a toast and consume nothing.
    //  3. Note which patch the aim point is in, purely to choose the toast ("CLAIMED PATCH" warns the
    //     player before the sword lands; it does not stop the throw).
    //  4. Spawn a sword at the launch point, aim its tip at the hit point, hand it its target.
    //  5. Consume one sword. From here on the sword flies on its own (KnifeProjectile) and the result
    //     comes back through RegisterHit / RegisterCollision / RegisterMiss.
    // Returns true if a sword was actually launched.
    public bool TryThrowAlongRay(Ray ray)
    {
        if (State != RunState.Playing
            || target == null || gameplayCamera == null || launchPoint == null || knifePrefab == null || RemainingKnives <= 0)
            return false;

        if (target.TargetCollider == null || !target.RaycastTarget(ray, gameplayCamera.farClipPlane, out RaycastHit aimHit))
        {
            ShowToast("AIM AT THE PUMPKIN", rejectClip, Burnt);
            return false;
        }

        int intendedCell = target.FindCell(target.ToLocalSurfaceDirection(aimHit.point));
        bool occupiedAtAim = target.IsCellCovered(intendedCell);

        Vector3 direction = aimHit.point - launchPoint.position;
        if (direction.sqrMagnitude < 0.0001f)
            direction = target.ColliderCenter - launchPoint.position;

        GameObject knife = Instantiate(knifePrefab, launchPoint.position, Quaternion.identity);
        knife.SetActive(true);
        KnifeDefinition definition = knife.GetComponent<KnifeDefinition>();
        if (definition == null)
            definition = knife.AddComponent<KnifeDefinition>();
        definition.AlignTipForward(direction);

        KnifeProjectile projectile = knife.GetComponent<KnifeProjectile>();
        if (projectile == null)
            projectile = knife.AddComponent<KnifeProjectile>();
        projectile.Initialize(target, this, direction);

        activeProjectile = knife;
        if (!ConsumeKnife())
        {
            activeProjectile = null;
            Destroy(knife);
            return false;
        }

        PlayClip(throwClip, 0.5f);
        DismissHint();
        ShowToast(occupiedAtAim ? "CLAIMED PATCH" : "SWORD AWAY",
            null,
            occupiedAtAim ? Burnt : Ember,
            0.5f, false);
        return true;
    }

    // Every frame while Playing: where is the pointer, which patch is under it, is that patch still
    // open? Drives the 3D reticle (on the warden) and the status line at the bottom of the screen.
    // Sources, in order: a finger that is down; the mouse on desktop; otherwise (a phone with no
    // finger on the screen) nothing, so a stale virtual pointer can never leave a reticle behind.
    void UpdateAimPreview()
    {
        if (target == null || gameplayCamera == null || target.TargetCollider == null)
            return;

        Vector2 pointerPosition;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            pointerPosition = Touchscreen.current.primaryTouch.position.ReadValue();
        else if (Mouse.current != null && !Application.isMobilePlatform)
            pointerPosition = Mouse.current.position.ReadValue();
        else
        {
            // A phone has no hover: the reticle only appears under a finger, never at a stale virtual pointer.
            target.HideAimPreview();
            SetAimStatus("TAP AN OPEN PATCH", Muted);
            return;
        }

        Ray ray = gameplayCamera.ScreenPointToRay(pointerPosition);
        if (!target.RaycastTarget(ray, gameplayCamera.farClipPlane, out RaycastHit hit))
        {
            target.HideAimPreview();
            SetAimStatus("FIND AN OPEN PATCH", Muted);
            return;
        }

        Vector3 localNormal = target.ToLocalSurfaceDirection(hit.point);
        bool occupied = target.IsCellCovered(target.FindCell(localNormal));
        target.ShowAimPreview(localNormal, occupied);
        SetAimStatus(
            occupied ? "CLAIMED PATCH  /  A HIT ENDS THE RUN" : "OPEN PATCH  /  READY TO CUT",
            occupied ? Burnt : Bone);
    }

    // Writes the status line only when it actually changes, so it is not dirtied every frame.
    void SetAimStatus(string value, Color color)
    {
        if (aimStatusText == null)
            return;
        if (aimStatusText.text != value)
            aimStatusText.text = value;
        if (aimStatusText.color != color)
            aimStatusText.color = color;
    }

    // =====================================================================================================
    //  7. OUTCOMES - the sword economy and the three ways a throw can end
    // =====================================================================================================

    // Spends one sword and pulses the throw counter. Returns false (and spends nothing) when the run
    // is not Playing or the rack is already empty. Called by TryThrowAlongRay at launch.
    public bool ConsumeKnife()
    {
        if (State != RunState.Playing || RemainingKnives <= 0)
            return false;

        RemainingKnives--;
        RefreshHud(true);
        return true;
    }

    // Convenience overload used by the tests: a hit with no recorded contact point (feedback is then
    // placed at the warden's centre with an "up" normal).
    public void RegisterHit(int cellIndex)
    {
        Vector3 point = target != null ? target.ColliderCenter : transform.position;
        RegisterHit(cellIndex, point, Vector3.up);
    }

    // OUTCOME 1 - a sword landed in an open patch. Called by KnifeProjectile after the warden accepted
    // the sword. In order:
    //   - clear the in-flight flag, then stop if the run already ended while the sword was flying,
    //   - claim the patch on the warden (ignored if it was claimed meanwhile),
    //   - feedback: counters, sound, impact burst + light, a small camera shake, a toast,
    //   - raise the backdrop light one step (CoverageLevel),
    //   - WIN  if every patch is claimed: title "HEAD SEALED", or "THE WARD IS LIT" on the last warden,
    //   - LOSE if the swords left can no longer cover the patches still open ("OUT OF THROWS").
    public void RegisterHit(int cellIndex, Vector3 hitPoint, Vector3 hitNormal)
    {
        activeProjectile = null;
        if (State != RunState.Playing || target == null)
            return;

        if (!target.IsCellCovered(cellIndex) && !target.MarkCellCovered(cellIndex))
            return;

        RefreshHud(true);
        PlayClip(hitClip, 0.9f);
        PlayImpact(hitPoint, hitNormal, Ember);
        ShakeCamera(hitShake, 0.08f);
        ShowToast("PATCH CLAIMED", null, Bone, 0.45f, false);
        if (backdrop != null && target.CellCount > 0)
            backdrop.SetLevel(CoverageLevel);

        if (target.CoveredCount >= target.CellCount)
        {
            bool finalBoss = campaignLevels == null || CurrentLevelIndex >= campaignLevels.Length - 1;
            string title = finalBoss ? "THE WARD IS LIT" : "HEAD SEALED";
            string subtitle = finalBoss
                ? "All three wardens are down. The lantern holds."
                : $"Next warden: {campaignLevels[CurrentLevelIndex + 1].bossName}.";
            EndGame(RunState.Won, title, subtitle);
            return;
        }

        if (RemainingKnives < target.UncoveredCount)
            EndGame(RunState.Lost, "OUT OF THROWS", "More open patches than throws left.");
    }

    // OUTCOME 2 - the sword flew past the warden without touching it. The sword was already paid for
    // at launch, so this only decides whether the run can continue: it ends if the remaining swords
    // can no longer cover the open patches, otherwise a "MISSED" toast invites the next throw.
    // (Taps that miss the warden outright never get here: TryThrowAlongRay refuses them for free.)
    public void RegisterMiss()
    {
        activeProjectile = null;
        if (State != RunState.Playing)
            return;

        PlayClip(rejectClip, 0.4f);
        if (RemainingKnives < target.UncoveredCount)
        {
            EndGame(RunState.Lost, "OUT OF THROWS", "More open patches than throws left.");
            return;
        }

        ShowToast("MISSED  /  TRY AGAIN", rejectClip, Burnt, 0.7f, false);
    }

    // OUTCOME 3 - the sword touched the warden where it was not allowed to land: an already claimed
    // patch ("BAD CUT") or a spot too close to a sword already in the rind ("STEEL COLLISION").
    // Either way the run ends immediately: sound, impact, a harder shake, the red damage flash.
    // 'hitOccupiedRegion' is decided by the projectile from the patch under the hit point.
    public void RegisterCollision(bool hitOccupiedRegion = false, Vector3 hitPoint = default, Vector3 hitNormal = default)
    {
        activeProjectile = null;
        if (State != RunState.Playing)
            return;

        PlayClip(hitOccupiedRegion ? cutClip : collisionClip, 0.7f);
        if (hitNormal.sqrMagnitude > 0.0001f)
            PlayImpact(hitPoint, hitNormal, hitOccupiedRegion ? Burnt : new Color(1f, 0.82f, 0.6f));
        ShakeCamera(collisionShake, 0.2f);
        FlashDamage();
        EndGame(
            RunState.Lost,
            hitOccupiedRegion ? "BAD CUT" : "STEEL COLLISION",
            hitOccupiedRegion
                ? "That patch was already claimed. One repeat hit ends the run."
                : "Your sword struck steel already on the pumpkin.");
    }

    // =====================================================================================================
    //  8. FLOW - starting, pausing, ending and switching screens
    // =====================================================================================================

    // Starts (or restarts) a ward from zero. Callers: Start (first run), BeginCampaign, and
    // TransitionToWard at its black point. In order:
    //   restore time, stop every animated feedback, remove the victory burst and any sword in flight,
    //   reset the camera shake and leave the report pose, push the ward's colours onto the warden, set
    //   full spin speed and reset the warden (clears patches and stuck swords), set the backdrop dark,
    //   State = Playing, refill the sword rack (RemainingKnives + RebuildPips), refresh the HUD, reset
    //   hint / toast / damage flash / impact light, show the Play HUD, hide report / pause / title, and
    //   hide the intro banner (a caller may show it again right after).
    public void ResetGame()
    {
        Time.timeScale = 1f;
        StopFeedback();
        ClearVictory();
        if (activeProjectile != null)
            Destroy(activeProjectile);
        activeProjectile = null;
        SetCameraOffset(Vector3.zero);
        if (cameraFraming != null)
            cameraFraming.ShowReport(false);

        if (target != null)
        {
            ApplyWardColors();
            target.SpeedScale = 1f;
            target.ResetTarget();
            target.HideAimPreview();
        }
        if (backdrop != null)
            backdrop.SetLevel(0f);

        State = RunState.Playing;
        RemainingKnives = KnifeBudget;
        RebuildPips();
        UpdateCampaignHud();
        RefreshHud(false);

        if (hintText != null)
        {
            hintText.text = ThrowHint;
            hintText.alpha = hintSeen ? 0f : 1f;
        }
        SetAimStatus("FIND AN OPEN PATCH", Muted);
        if (toastText != null)
        {
            toastText.text = string.Empty;
            toastText.color = Color.white;
            toastText.transform.localScale = Vector3.one;
        }
        if (damageFlash != null)
            damageFlash.color = new Color(Burnt.r, Burnt.g, Burnt.b, 0f);
        if (impactLight != null)
            impactLight.intensity = 0f;

        ShowPanel(playHud, true);
        ShowPanel(endPanel, false);
        ShowPanel(pausePanel, false);
        ShowPanel(menuPanel, false);
        if (introBanner != null)
            introBanner.alpha = 0f;
    }

    // Returns to the title screen. Stops feedback, clears the victory burst and any sword in flight,
    // restarts the music if it was stopped, makes sure warden 1 is the one on display (SwapWard(0)),
    // applies ward colours with the slow title spin and a reset, sets the backdrop to the title glow
    // level, eases the camera to the title pose, State = Menu, refreshes HUD and records, shows only
    // the menu panel, clears the damage flash and the intro banner, and fades the screen back in.
    public void ShowMenu()
    {
        Time.timeScale = 1f;
        StopFeedback();
        ClearVictory();
        if (activeProjectile != null)
            Destroy(activeProjectile);
        activeProjectile = null;
        SetCameraOffset(Vector3.zero);
        if (musicSource != null && !musicSource.isPlaying)
            musicSource.Play();

        if (campaignLevels != null && campaignLevels.Length > 0 && CurrentLevelIndex != 0)
            SwapWard(0);

        if (target != null)
        {
            ApplyWardColors();
            target.SpeedScale = titleSpinScale;
            target.ResetTarget();
            target.HideAimPreview();
        }
        if (backdrop != null)
            backdrop.SetLevel(titleGlowLevel);
        if (cameraFraming != null)
        {
            cameraFraming.ShowReport(false);
            cameraFraming.ShowTitle(true);
        }

        State = RunState.Menu;
        RemainingKnives = KnifeBudget;
        if (introBanner != null)
            introBanner.alpha = 0f;
        RebuildPips();
        UpdateCampaignHud();
        RefreshTitleRecords();
        RefreshHud(false);
        ShowPanel(playHud, false);
        ShowPanel(endPanel, false);
        ShowPanel(pausePanel, false);
        ShowPanel(menuPanel, true);
        if (damageFlash != null)
            damageFlash.color = new Color(Burnt.r, Burnt.g, Burnt.b, 0f);
        FadeTo(0f, 0.8f);
    }

    // Title -> first ward. Only accepted in Menu. Plays the UI sound, resets the warden, eases the
    // camera from the title pose to gameplay, calls ResetGame, then shows the intro name plate.
    public void BeginCampaign()
    {
        if (State != RunState.Menu)
            return;

        PlayClip(uiClip, 0.6f);
        Time.timeScale = 1f;
        if (target != null)
        {
            target.ResetTarget();
            target.HideAimPreview();
        }
        if (cameraFraming != null)
            cameraFraming.ShowTitle(false);
        ResetGame();
        ShowIntroBanner();
    }

    // Pause: only while Playing. State = Paused and Time.timeScale = 0, so the warden and every
    // time-scaled effect freeze in place (the UI animates on unscaled time and keeps working). Hides
    // the reticle, shows the pause menu and pauses the music. Backgrounding the app lands here too.
    public void PauseGame()
    {
        if (State != RunState.Playing)
            return;

        State = RunState.Paused;
        Time.timeScale = 0f;
        if (target != null)
            target.HideAimPreview();
        ShowPanel(pausePanel, true);
        if (musicSource != null)
            musicSource.Pause();
        PlayClip(uiClip, 0.5f);
    }

    // The inverse of PauseGame: State = Playing, time flows again, menu hidden, music resumed.
    public void ResumeGame()
    {
        if (State != RunState.Paused)
            return;

        State = RunState.Playing;
        Time.timeScale = 1f;
        ShowPanel(pausePanel, false);
        if (musicSource != null)
            musicSource.UnPause();
        PlayClip(uiClip, 0.5f);
    }

    // Pause menu "RESTART WARD" and the report's "TRY THIS WARD AGAIN": fade out, rebuild the same
    // ward, fade back in. Accepted from every state except the title.
    public void RestartWard()
    {
        if (State == RunState.Menu)
            return;

        PlayClip(uiClip, 0.6f);
        Time.timeScale = 1f;
        if (musicSource != null)
            musicSource.UnPause();
        RunTransition(TransitionToWard(CurrentLevelIndex));
    }

    // Pause menu "QUIT TO TITLE" and the report's "BACK TO TITLE": fade out, show the title screen.
    public void QuitToTitle()
    {
        if (State == RunState.Menu)
            return;

        PlayClip(uiClip, 0.6f);
        Time.timeScale = 1f;
        if (musicSource != null)
            musicSource.UnPause();
        RunTransition(TransitionToMenu());
    }

    // ---- Screen transitions (coroutines) --------------------------------------------------------------

    void RunTransition(IEnumerator routine)
    {
        // One scene change at a time: a second tap supersedes the first instead of racing it mid-fade.
        if (transitionRoutine != null)
            StopCoroutine(transitionRoutine);
        transitionRoutine = StartCoroutine(routine);
    }

    // The speaker button. Flips the preference, stores it, mutes or unmutes both sources, shows or
    // hides the slash across the icon, and confirms with a click when turning sound back on.
    public void ToggleSound()
    {
        soundEnabled = !soundEnabled;
        PlayerPrefs.SetInt(SoundPrefKey, soundEnabled ? 1 : 0);
        ApplySoundState();
        if (soundEnabled)
            PlayClip(uiClip, 0.5f);
    }

    // The report card's main button. After a loss: retry the same ward. After a win: the next ward,
    // or back to ward 1 after the last one (so the campaign can be replayed without a detour via the
    // title). Ignored in every other state.
    // Be aware that on the last warden EndGame labels this button "RETURN TO TITLE": there the label
    // and the behaviour disagree.
    public void HandleEndAction()
    {
        if (State == RunState.Lost)
        {
            RestartWard();
            return;
        }
        if (State != RunState.Won)
            return;

        int levelCount = campaignLevels != null ? campaignLevels.Length : 0;
        PlayClip(uiClip, 0.6f);
        RunTransition(TransitionToWard(levelCount > 0 ? (CurrentLevelIndex + 1 < levelCount ? CurrentLevelIndex + 1 : 0) : 0));
    }

    // Fade to black (0.26 s) -> hide report and pause -> swap the warden -> ResetGame -> intro name
    // plate -> fade back in (0.5 s). The fade runs as a nested coroutine: 'yield return FadeRoutine'
    // waits for it to finish before the next line.
    IEnumerator TransitionToWard(int levelIndex)
    {
        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);
        if (fadeImage != null)
        {
            yield return FadeRoutine(1f, 0.26f);
            ShowPanel(endPanel, false);
            ShowPanel(pausePanel, false);
            if (campaignLevels != null && campaignLevels.Length > 0)
                SwapWard(levelIndex);
        }
        ResetGame();
        ShowIntroBanner();
        if (fadeImage != null)
            yield return FadeRoutine(0f, 0.5f);
        transitionRoutine = null;
    }

    // Fade to black (0.26 s), then ShowMenu (which fades back in on its own).
    IEnumerator TransitionToMenu()
    {
        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);
        if (fadeImage != null)
            yield return FadeRoutine(1f, 0.26f);
        ShowMenu();
        transitionRoutine = null;
    }

    // Replaces the warden on stage with the one at campaignLevels[levelIndex]:
    //   validate the level data (log an error and keep the current warden if it is incomplete),
    //   destroy any sword still in flight, instantiate bossPrefab at the same position and the
    //   standard start rotation, adopt it as 'target', switch knifePrefab to the ward's sword, name
    //   the object "Ward NN - Name", and destroy the previous warden (its stuck swords go with it).
    // Also sets CurrentLevelIndex, which every other lookup (name, colours, sword, HUD) depends on.
    void SwapWard(int levelIndex)
    {
        if (campaignLevels == null || levelIndex < 0 || levelIndex >= campaignLevels.Length)
            return;

        BossLevelDefinition definition = campaignLevels[levelIndex];
        if (definition == null || definition.bossPrefab == null || definition.swordPrefab == null)
        {
            Debug.LogError($"Campaign level {levelIndex + 1} is missing its boss or sword prefab.", this);
            return;
        }

        if (activeProjectile != null)
            Destroy(activeProjectile);
        activeProjectile = null;

        RotatingTarget previousTarget = target;
        Vector3 position = previousTarget != null ? previousTarget.transform.position : Vector3.zero;
        GameObject boss = Instantiate(definition.bossPrefab, position, firstWardRotation);
        RotatingTarget nextTarget = boss.GetComponent<RotatingTarget>();
        if (nextTarget == null)
        {
            Debug.LogError($"Boss prefab '{definition.bossPrefab.name}' has no RotatingTarget component.", boss);
            Destroy(boss);
            return;
        }

        CurrentLevelIndex = levelIndex;
        target = nextTarget;
        target.gameObject.name = $"Ward {levelIndex + 1:00} - {definition.bossName}";
        knifePrefab = definition.swordPrefab;
        if (previousTarget != null)
            Destroy(previousTarget.gameObject);
    }

    // Copies the ward's two ember colours onto the warden: orange, coral red or gold.
    void ApplyWardColors()
    {
        BossLevelDefinition level = CurrentLevel;
        if (target == null || level == null)
            return;
        target.openPatchGlow = level.openPatchGlow;
        target.claimedPatchGlow = level.claimedPatchGlow;
    }

    // The lantern stays dark through the first cuts and flares over the last ones: growth you can feel,
    // instead of a ramp that is halfway bright by the third patch.
    float CoverageLevel => target == null || target.CellCount == 0 ? 0f : Mathf.Pow(target.CoveredCount / (float)target.CellCount, 1.6f);

    // Fewest throws a warden has been sealed in. Zero means it never has been.
    public static int BestThrowCount(int levelIndex) => PlayerPrefs.GetInt(RecordPrefKey + levelIndex, 0);

    // =====================================================================================================
    //  9. RECORDS - the fewest throws each warden has been sealed in, kept between sessions
    // =====================================================================================================

    // Called on a win. 'used' = swords taken from the rack. Stored when it is the first seal of that
    // warden or a better one than before.
    void RecordBest()
    {
        int used = KnifeBudget - RemainingKnives;
        int best = BestThrowCount(CurrentLevelIndex);
        if (best == 0 || used < best)
        {
            PlayerPrefs.SetInt(RecordPrefKey + CurrentLevelIndex, used);
            PlayerPrefs.Save();
        }
    }

    // Writes "SEALED IN NN" (ember) or "UNSEALED" (faint) under each warden on the title route.
    void RefreshTitleRecords()
    {
        if (titleRecords == null)
            return;
        for (int i = 0; i < titleRecords.Length; i++)
        {
            if (titleRecords[i] == null)
                continue;
            int best = BestThrowCount(i);
            titleRecords[i].text = best > 0 ? $"SEALED IN {best:00}" : "UNSEALED";
            titleRecords[i].color = best > 0 ? Ember : Faint;
        }
    }

    // Phones only: a losing hit is the one moment worth a jolt in the hand.
    static void Jolt()
    {
#if UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#endif
    }

    // =====================================================================================================
    //  10. HUD - the header, the route line, the report card, counters and pips
    // =====================================================================================================

    // Writes the three header lines (warden name, "STEEL / weapon", "WARD NN / 03") and the route:
    //   fill  = completed wards / (ward count - 1)  ->  0 in ward 1, half in ward 2, full in ward 3
    //   seals = bone for a completed ward, ember for the current one, dim for a future one.
    // Called from ResetGame, ShowMenu and EndGame (a win lights the current seal).
    void UpdateCampaignHud()
    {
        int count = campaignLevels != null ? campaignLevels.Length : 0;
        BossLevelDefinition level = CurrentLevel;
        if (levelTitleText != null)
            levelTitleText.text = level != null ? level.bossName.ToUpperInvariant() : "PUMPKIN WARDEN";
        if (weaponReadoutText != null)
            weaponReadoutText.text = level != null ? $"STEEL  /  {level.weaponName.ToUpperInvariant()}" : "STEEL  /  READY";
        if (routeReadoutText != null)
            routeReadoutText.text = $"WARD {CurrentLevelIndex + 1:00}  /  {Mathf.Max(1, count):00}";

        int completed = CurrentLevelIndex + (State == RunState.Won ? 1 : 0);
        if (campaignProgressFill != null)
            campaignProgressFill.fillAmount = count < 2 ? (State == RunState.Won ? 1f : 0f)
                : Mathf.Clamp01(completed / (float)(count - 1));

        if (campaignNodes == null)
            return;
        for (int i = 0; i < campaignNodes.Length; i++)
        {
            if (campaignNodes[i] == null)
                continue;
            if (i < completed)
                campaignNodes[i].color = Bone;
            else if (i == CurrentLevelIndex && State != RunState.Won)
                campaignNodes[i].color = Ember;
            else
                campaignNodes[i].color = SealDim;
        }
    }

    // The only way a run ends. Accepted only from Playing. 'result' is Won or Lost; 'title' and
    // 'subtitle' are optional overrides (the callers pass the specific headline for each outcome).
    // In order:
    //   1. State = result, forget the in-flight sword, freeze the warden, hide the reticle.
    //   2. Refresh the route line (a win lights the current seal).
    //   3. Fill the report card: kicker, title, subtitle and the "PATCHES / THROWS LEFT" line.
    //   4. Rank seals: on a win one seal per sword left (clamped to 1..3, so a perfect 12-throw run
    //      earns three); none on a loss.
    //   5. Pick the main button's label, and hide the secondary "BACK TO TITLE" after the final win.
    //      Note: that main button is labelled "RETURN TO TITLE", but its handler (HandleEndAction)
    //      actually starts the campaign again at ward 1.
    //   6. Sound. On a win: store the record, victory burst + full backdrop light, a shake. On a loss:
    //      the red damage flash and (on phones) a short vibration.
    //   7. Camera eases to the report pose; Play HUD and pause menu are hidden.
    //   8. The report fades in AFTER a short beat (0.9 s win / 0.55 s loss) so the last hit is seen first.
    //   9. The headline pops once.
    void EndGame(RunState result, string title = null, string subtitle = null)
    {
        if (State != RunState.Playing)
            return;

        State = result;
        activeProjectile = null;
        if (target != null)
        {
            target.Stop();
            target.HideAimPreview();
        }

        bool won = result == RunState.Won;
        UpdateCampaignHud();
        if (endTitle != null)
            endTitle.text = title ?? (won ? "LEVEL COMPLETE" : "GAME OVER");
        if (endSubtitle != null)
            endSubtitle.text = subtitle ?? (won
                ? $"All {target.CellCount} patches claimed."
                : $"{target.CoveredCount} of {target.CellCount} patches claimed.");
        if (endKicker != null)
            endKicker.text = $"CUTTING REPORT  /  WARD {CurrentLevelIndex + 1:00}";
        if (endStats != null && target != null)
            endStats.text = $"PATCHES  {target.CoveredCount:00} / {target.CellCount:00}        THROWS LEFT  {RemainingKnives:00}";

        int rank = won ? Mathf.Clamp(RemainingKnives, 1, 3) : 0;
        for (int i = 0; i < endSeals.Length; i++)
        {
            if (endSeals[i] != null)
                endSeals[i].color = i < rank ? Bone : SealDim;
        }
        bool finalLevel = campaignLevels == null || CurrentLevelIndex >= campaignLevels.Length - 1;
        if (endActionLabel != null)
            endActionLabel.text = won
                ? finalLevel ? "RETURN TO TITLE" : "FACE THE NEXT WARDEN"
                : "TRY THIS WARD AGAIN";
        if (endTitleButton != null)
            // After the last ward only the main button is kept. Its label promises the title screen, but
            // HandleEndAction restarts the campaign at ward 1 (see the note on that method).
            endTitleButton.gameObject.SetActive(!(won && finalLevel));

        PlayClip(won ? winClip : loseClip, 0.6f);
        if (won)
        {
            RecordBest();
            PlayVictory();
            ShakeCamera(collisionShake, 0.3f);
        }
        else
        {
            FlashDamage();
            Jolt();
        }
        if (cameraFraming != null)
            cameraFraming.ShowReport(true);

        ShowPanel(playHud, false);
        ShowPanel(pausePanel, false);
        if (endPanel != null)
        {
            if (reportRoutine != null)
                StopCoroutine(reportRoutine);
            endPanel.alpha = 0f;
            reportRoutine = StartCoroutine(FadeEndPanel(won ? 0.9f : 0.55f));
        }
        if (endTitle != null)
            Pulse(endTitle.transform, 0.1f, 0.34f);
    }

    // Waits 'delay' seconds (the beat the last hit gets to itself), then fades the cutting report in
    // over 0.3 s. Aborts if the state left Won/Lost meanwhile, so a stale report can never land on top
    // of a fresh run. ShowPanel(endPanel, true) at the end is what makes the report clickable;
    // ResetGame and ShowMenu are what make it unclickable again.
    IEnumerator FadeEndPanel(float delay)
    {
        // The last hit gets the screen to itself for a beat: burst, flare and push-in before the report.
        float waited = 0f;
        while (waited < delay && endPanel != null)
        {
            waited += Time.unscaledDeltaTime;
            if (State != RunState.Won && State != RunState.Lost)
            {
                reportRoutine = null;
                yield break;
            }
            yield return null;
        }

        float elapsed = 0f;
        const float duration = 0.3f;
        while (elapsed < duration && endPanel != null)
        {
            elapsed += Time.unscaledDeltaTime;
            endPanel.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        // A retry that lands during the fade has already moved on; never bring the report back over it.
        if (State == RunState.Won || State == RunState.Lost)
            ShowPanel(endPanel, true);
        reportRoutine = null;
    }

    // Updates the two counters, the twelve tally segments and the sword pips from current state.
    // 'animate' adds the small pop to the counters (when a value changed, not on a plain reset).
    void RefreshHud(bool animate)
    {
        if (coverageCounter != null && target != null)
        {
            coverageCounter.text = $"{target.CoveredCount:00}  /  {target.CellCount:00}";
            if (animate)
                Pulse(coverageCounter.transform, 0.09f, 0.2f);
        }
        if (knivesCounter != null)
        {
            knivesCounter.text = RemainingKnives.ToString("00");
            if (animate)
                Pulse(knivesCounter.transform, 0.07f, 0.16f);
        }

        int covered = target != null ? target.CoveredCount : 0;
        for (int i = 0; i < patchTally.Length; i++)
        {
            if (patchTally[i] != null)
                patchTally[i].color = i < covered ? TallyLit : TallyDim;
        }
        for (int i = 0; i < pips.Count; i++)
        {
            if (pips[i] != null)
                pips[i].color = i < RemainingKnives ? PipFull : PipEmpty;
        }
    }

    // The sword icons in the HUD are clones of 'pipTemplate' (built inactive by the editor script).
    // They are dimmed, not removed, as swords are spent: see RefreshHud (PipFull / PipEmpty).
    void RebuildPips()
    {
        if (pipContainer == null || pipTemplate == null)
            return;

        // Wipe and recreate. Fifteen small images cost nothing, and this cannot drift out of step with the list.
        for (int i = pipContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = pipContainer.GetChild(i);
            if (child == pipTemplate.transform)
                continue;
            // Hide first so the layout group drops it this frame; Destroy only takes effect at the end of the frame.
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        pips.Clear();

        int wanted = KnifeBudget;
        while (pips.Count < wanted)
        {
            Image pip = Instantiate(pipTemplate, pipContainer);
            pip.name = $"Throw {pips.Count + 1:00}";
            pip.gameObject.SetActive(true);
            pips.Add(pip);
        }
        pipTemplate.gameObject.SetActive(false);
    }

    // =====================================================================================================
    //  11. FEEDBACK - toasts, the intro plate, fades, flashes, pops, shake, impact and victory
    //  Every routine here runs on unscaled time. Each one stores itself in a Coroutine field so a new
    //  call can stop it (see StopFeedback); only the small pops are fire-and-forget.
    // =====================================================================================================

    // Short line of text above the status line ("PATCH CLAIMED", "MISSED / TRY AGAIN", ...). Pops in,
    // holds, fades out; optionally plays a sound.
    void ShowToast(string value, AudioClip clip, Color color, float duration = 0.7f, bool playAudio = true)
    {
        if (toastText == null)
            return;
        if (toastRoutine != null)
            StopCoroutine(toastRoutine);
        toastText.text = value;
        toastText.color = color;
        toastText.transform.localScale = Vector3.one * 0.92f;
        toastRoutine = StartCoroutine(ToastAnimation(duration));
        if (playAudio)
            PlayClip(clip, 0.3f);
    }

    // After the first real throw the "TAP TO THROW" hint fades out for the rest of the Play session
    // ('hintSeen' is reset in Awake), so it never comes back on a retry.
    void DismissHint()
    {
        if (hintSeen || hintText == null)
            return;
        hintSeen = true;
        if (hintRoutine != null)
            StopCoroutine(hintRoutine);
        hintRoutine = StartCoroutine(HintFade());
    }

    // Stops every feedback coroutine at once (a reset must not leave a toast or flash from the
    // previous run running). Transitions are NOT stopped here on purpose.
    void StopFeedback()
    {
        if (toastRoutine != null)
            StopCoroutine(toastRoutine);
        if (cameraShakeRoutine != null)
            StopCoroutine(cameraShakeRoutine);
        if (hintRoutine != null)
            StopCoroutine(hintRoutine);
        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        if (bannerRoutine != null)
            StopCoroutine(bannerRoutine);
        if (reportRoutine != null)
            StopCoroutine(reportRoutine);
        toastRoutine = null;
        cameraShakeRoutine = null;
        hintRoutine = null;
        flashRoutine = null;
        bannerRoutine = null;
        reportRoutine = null;
    }

    // Removes the victory particles of an earlier win (called on reset, and before spawning a new one).
    void ClearVictory()
    {
        if (victoryBurst != null)
            Destroy(victoryBurst.gameObject);
        victoryBurst = null;
    }

    // Shows or hides a screen as one unit: alpha plus both raycast flags of its CanvasGroup. Alpha
    // alone would leave invisible buttons clickable, so this is the only way screens are switched.
    static void ShowPanel(CanvasGroup group, bool visible)
    {
        if (group == null)
            return;
        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    // Starts the "WARD 02 / 03 - THE GRINNER" plate shown at the start of every ward.
    void ShowIntroBanner()
    {
        if (introBanner == null)
            return;
        if (bannerRoutine != null)
            StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(IntroBannerRoutine());
    }

    // Fills the plate from the level asset (kicker "WARD nn / total", title = the warden's name) and
    // runs a 0.28 s fade in, a 0.95 s hold and a 0.4 s fade out on unscaled time. StopFeedback kills it
    // the moment the player leaves for a menu, which is why the plate never lingers over the title.
    IEnumerator IntroBannerRoutine()
    {
        BossLevelDefinition level = CurrentLevel;
        int count = campaignLevels != null ? campaignLevels.Length : 0;
        if (introKicker != null)
            introKicker.text = count > 0 ? $"WARD {CurrentLevelIndex + 1:00}  /  {count:00}" : "THE WARD";
        if (introTitle != null)
            introTitle.text = level != null ? level.bossName.ToUpperInvariant() : "PUMPKIN WARDEN";

        const float fadeIn = 0.28f;
        const float hold = 0.95f;
        const float fadeOut = 0.4f;
        float elapsed = 0f;
        while (elapsed < fadeIn)
        {
            elapsed += Time.unscaledDeltaTime;
            introBanner.alpha = Mathf.SmoothStep(0f, 1f, elapsed / fadeIn);
            yield return null;
        }
        introBanner.alpha = 1f;

        float wait = hold;
        while (wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < fadeOut)
        {
            elapsed += Time.unscaledDeltaTime;
            introBanner.alpha = 1f - Mathf.SmoothStep(0f, 1f, elapsed / fadeOut);
            yield return null;
        }
        introBanner.alpha = 0f;
        bannerRoutine = null;
    }

    // Eases the full-screen "Fade Veil" to an alpha over 'duration' seconds. The transitions use it to
    // fade to black, swap the scene contents behind the veil, then fade back in.
    void FadeTo(float target, float duration)
    {
        if (fadeImage == null)
            return;
        if (fadeRoutine != null)
            StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(target, duration));
    }

    // The coroutine behind FadeTo: a smoothstep from the current alpha to the target, always landing
    // exactly on the target value.
    IEnumerator FadeRoutine(float target, float duration)
    {
        if (fadeImage == null)
            yield break;
        float start = fadeImage.color.a;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            fadeImage.color = new Color(fadeImage.color.r, fadeImage.color.g, fadeImage.color.b, alpha);
            yield return null;
        }
        fadeImage.color = new Color(fadeImage.color.r, fadeImage.color.g, fadeImage.color.b, target);
        fadeRoutine = null;
    }

    // The red edge flash used for every losing outcome (Jolt adds the phone vibration).
    void FlashDamage()
    {
        if (damageFlash == null)
            return;
        if (flashRoutine != null)
            StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(DamageFlashRoutine());
    }

    // 0.6 s burn: the "Damage Flash" veil starts at half-opacity Burnt and fades along a squared curve
    // (fast at first, then trailing off), ending fully transparent.
    IEnumerator DamageFlashRoutine()
    {
        const float duration = 0.6f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            damageFlash.color = new Color(Burnt.r, Burnt.g, Burnt.b, 0.5f * (1f - t) * (1f - t));
            yield return null;
        }
        damageFlash.color = new Color(Burnt.r, Burnt.g, Burnt.b, 0f);
        flashRoutine = null;
    }

    // 0.6 s fade of the "TAP TO THROW" hint to zero (started by DismissHint).
    IEnumerator HintFade()
    {
        float alpha = hintText.alpha;
        float elapsed = 0f;
        const float duration = 0.6f;
        while (elapsed < duration && hintText != null)
        {
            elapsed += Time.unscaledDeltaTime;
            hintText.alpha = Mathf.Lerp(alpha, 0f, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        hintRoutine = null;
    }

    // The motion of one toast: scale 0.92 -> 1 during the first fifth of the duration, fully opaque
    // until 72% of the duration, then fading out; the text is cleared at the end.
    IEnumerator ToastAnimation(float duration)
    {
        Transform item = toastText != null ? toastText.transform : null;
        if (item == null)
            yield break;
        float elapsed = 0f;
        while (elapsed < duration && item != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            item.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 5f)));
            if (toastText != null)
            {
                Color color = toastText.color;
                color.a = t > 0.72f ? 1f - Mathf.InverseLerp(0.72f, 1f, t) : 1f;
                toastText.color = color;
            }
            yield return null;
        }
        if (toastText != null)
            toastText.text = string.Empty;
        toastRoutine = null;
    }

    // Fire-and-forget scale pop on a HUD element ('amount' is the relative overshoot: 0.09 = +9%).
    // Used by RefreshHud on the two counters and by EndGame on the headline.
    void Pulse(Transform item, float amount, float duration)
    {
        if (item != null)
            StartCoroutine(Pop(item, amount, duration));
    }

    // The coroutine behind Pulse: a decaying half-sine bump that always returns the item to unit scale.
    static IEnumerator Pop(Transform item, float amount, float duration)
    {
        // HUD marks rest at unit scale. Taking the baseline from the item let overlapping pulses stack and grow it.
        float elapsed = 0f;
        while (elapsed < duration && item != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            item.localScale = Vector3.one * (1f + amount * Mathf.Sin(t * Mathf.PI) * (1f - t));
            yield return null;
        }
        if (item != null)
            item.localScale = Vector3.one;
    }

    // Starts a camera shake that weakens steadily to zero over 'duration' seconds and always ends at
    // offset zero. A new shake replaces the running one, so shakes can never stack or drift.
    void ShakeCamera(float strength, float duration)
    {
        if (cameraShakeRoutine != null)
            StopCoroutine(cameraShakeRoutine);
        cameraShakeRoutine = StartCoroutine(CameraShake(strength, duration));
    }

    // Per frame: a random point in the unit circle, scaled by strength x remaining time.
    IEnumerator CameraShake(float strength, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float remaining = 1f - Mathf.Clamp01(elapsed / duration);
            Vector2 offset = Random.insideUnitCircle * (strength * remaining);
            SetCameraOffset(new Vector3(offset.x, offset.y, 0f));
            yield return null;
        }
        SetCameraOffset(Vector3.zero);
        cameraShakeRoutine = null;
    }

    // Hands the offset to CameraFraming (preferred). If that component is missing, the camera is moved
    // directly from its rest position instead, so the shake still works without the framing script.
    void SetCameraOffset(Vector3 offset)
    {
        if (cameraFraming != null)
            cameraFraming.ShakeOffset = offset;
        else if (gameplayCamera != null)
            gameplayCamera.transform.localPosition = cameraRestLocalPosition + offset;
    }

    // The punch at a contact point when a sword lands or clashes:
    //   - a short particle burst (ImpactBurst prefab) placed just off the surface, turned to fire along
    //     the surface normal, and tinted with 'color';
    //   - the "Impact Flash" point light, moved just in front of the contact point and set to its peak
    //     intensity (Update fades it back to zero).
    void PlayImpact(Vector3 position, Vector3 normal, Color color)
    {
        Vector3 direction = normal.sqrMagnitude > 0.0001f ? normal.normalized : Vector3.back;
        if (impactBurstPrefab != null)
        {
            ParticleSystem burst = Instantiate(impactBurstPrefab, position + direction * 0.018f, Quaternion.LookRotation(direction));
            ParticleSystem.MainModule main = burst.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color);
            burst.Play(true);
        }
        if (impactLight != null)
        {
            impactLight.transform.position = position + direction * 0.22f;
            impactLight.color = color;
            impactLight.intensity = impactLightIntensity;
        }
    }

    // The win flourish: the backdrop goes to full lantern level and the VictoryBurst prefab (a sphere
    // of embers) is spawned at the warden's centre.
    void PlayVictory()
    {
        if (backdrop != null)
            backdrop.SetLevel(1f);
        if (victoryBurstPrefab != null && target != null)
        {
            ClearVictory();
            victoryBurst = Instantiate(victoryBurstPrefab, target.ColliderCenter, Quaternion.identity);
            victoryBurst.Play(true);
        }
    }

    // =====================================================================================================
    //  12. AUDIO - every sound in the game is synthesised in code at start-up
    //  There are no audio files. Start() calls CreateFeedbackClips() and CreateMusicLoop() once and
    //  OnDestroy releases the clips. Two AudioSources live on the controller: 'audioSource' plays the
    //  one-shot effects (PlayOneShot), 'musicSource' plays the looping bed (paused with the game).
    //  The sound toggle mutes both.
    // =====================================================================================================

    // Applies the sound preference: mutes or unmutes both sources and shows or hides the slash over
    // the speaker button.
    void ApplySoundState()
    {
        if (audioSource != null)
            audioSource.mute = !soundEnabled;
        if (musicSource != null)
            musicSource.mute = !soundEnabled;
        if (soundSlash != null)
            soundSlash.enabled = !soundEnabled;
    }

    // Plays a one-shot effect at a volume. Null-safe, so callers may pass a missing clip.
    void PlayClip(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip, volume);
    }

    // Releases a generated clip (OnDestroy calls it for the eight effects and the music loop).
    static void DestroyClip(AudioClip clip)
    {
        if (clip != null)
            Destroy(clip);
    }

    // A sound recipe: given the time in seconds, a white-noise sample and a smoothed-noise sample,
    // return the waveform value for that moment (-1..1). Synthesize() calls it once per sample.
    delegate float SynthSample(float time, float noise, float softNoise);

    // The eight effect clips. Each is a short lambda recipe handed to Synthesize():
    //   throwClip      0.20 s  airy whoosh: smoothed noise giving way to raw noise under a sine envelope
    //   hitClip        0.26 s  rind hit: a sine whose pitch falls (the "thock") plus a soft noise tick
    //   collisionClip  0.55 s  steel clash: four inharmonic ringing partials over a 230 Hz fundamental
    //   cutClip        0.50 s  bad cut: a low ring plus a "rip" of pulsing smoothed noise
    //   rejectClip     0.14 s  aim rejected: two short pings (C4 + G4)
    //   winClip        1.20 s  ward sealed: rising arpeggio A4 - C#5 - E5 - A5 with a shimmer on top
    //   loseClip       1.00 s  run lost: three falling notes (A3 - F#3 - D3) over a low thud
    //   uiClip         0.07 s  UI tap: a tiny high ping
    // Ping(f) is a sine at frequency f decaying exponentially; Note(t0, f) is a Ping that starts at t0.
    void CreateFeedbackClips()
    {
        throwClip = Synthesize("Sword Throw", 0.2f, (t, noise, soft) =>
        {
            float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.2f));
            return Mathf.Lerp(soft * 1.8f, noise * 0.4f, t / 0.2f) * envelope * envelope;
        });
        hitClip = Synthesize("Rind Hit", 0.26f, (t, noise, soft) =>
        {
            float body = Mathf.Sin(Tau * (150f * t + 520f / 30f * (1f - Mathf.Exp(-30f * t)))) * Mathf.Exp(-14f * t);
            return body * 0.9f + soft * Mathf.Exp(-55f * t) * 1.4f;
        });
        collisionClip = Synthesize("Steel Collision", 0.55f, (t, noise, soft) =>
        {
            float ring = Ping(t, 230f, 13f) + Ping(t, 230f * 2.76f, 18f) * 0.6f
                + Ping(t, 230f * 5.4f, 26f) * 0.4f + Ping(t, 230f * 8.93f, 36f) * 0.25f;
            return ring * 0.7f + soft * Mathf.Exp(-90f * t) * 0.9f;
        });
        cutClip = Synthesize("Bad Cut", 0.5f, (t, noise, soft) =>
        {
            float ring = Ping(t, 120f, 12f) + Ping(t, 120f * 2.76f, 17f) * 0.5f + Ping(t, 120f * 5.4f, 24f) * 0.3f;
            float rip = soft * Mathf.Exp(-7f * t) * (0.6f + 0.4f * Mathf.Sin(Tau * 48f * t));
            return ring * 0.6f + rip * 0.9f;
        });
        rejectClip = Synthesize("Reject", 0.14f, (t, noise, soft) => Ping(t, 262f, 26f) * 0.8f + Ping(t, 392f, 34f) * 0.2f);
        winClip = Synthesize("Ward Sealed", 1.2f, (t, noise, soft) =>
        {
            float value = Note(t, 0f, 440f) + Note(t, 0.1f, 554f) + Note(t, 0.22f, 659f) + Note(t, 0.34f, 880f);
            return value * 0.4f + Note(t, 0.34f, 1319f) * 0.12f;
        });
        loseClip = Synthesize("Run Lost", 1f, (t, noise, soft) =>
            (Note(t, 0f, 220f) + Note(t, 0.28f, 185f) + Note(t, 0.56f, 147f)) * 0.45f + Ping(t, 70f, 9f) * 0.6f);
        uiClip = Synthesize("UI Tap", 0.07f, (t, noise, soft) => Ping(t, 1175f, 60f) * 0.35f + soft * Mathf.Exp(-120f * t) * 0.2f);
    }

    // One ringing tone: a sine at 'frequency' Hz that decays exponentially at 'decay' per second.
    static float Ping(float time, float frequency, float decay)
    {
        return Mathf.Sin(Tau * frequency * time) * Mathf.Exp(-decay * time);
    }

    // A Ping that begins at 'start' seconds, with a 6 ms fade-in so it does not click.
    static float Note(float time, float start, float frequency)
    {
        return time < start ? 0f : Ping(time - start, frequency, 5.5f) * Mathf.Min(1f, (time - start) / 0.006f);
    }

    // Renders a recipe into a real AudioClip: mono, 22,050 Hz, generated sample by sample. For each
    // sample it draws white noise and pushes it through a one-pole low-pass (coefficient 0.08) to make
    // the 'softNoise' input, clamps the recipe's result to -1..1 and writes it with AudioClip.Create
    // and SetData. The random seed is derived from the clip NAME, so the clips all differ while each
    // one sounds exactly the same on every launch.
    static AudioClip Synthesize(string clipName, float duration, SynthSample sample)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        var rng = new System.Random(4177 + clipName.Length * 29);
        var samples = new float[sampleCount];
        float soft = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            soft += (noise - soft) * 0.08f;
            samples[i] = Mathf.Clamp(sample(i / (float)sampleRate, noise, soft), -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    // Layers, mixed into one mono buffer:
    //   drone    three sines (55 / 110 / 165 Hz), the top one swelling slowly; always on
    //   chords   four three-note chords (A minor, F major, G major, E-A-B), one per 4 s, each with a
    //            0.9 s fade in and out, so the harmony changes without a seam
    //   plucks   16 bell-like plucks on a 0.1 s grid, each 2.2 s long, wrapped around the loop end
    //   crackle  110 tiny filtered-noise pops (fire crackle) at random positions, also wrapped
    //   hiss     a very quiet constant noise floor
    // Fixed seed, so the loop is identical on every launch.
    //
    // A 16 second bed: a low drone, one chord every four seconds, sparse plucks and fire crackle.
    // Every tone completes a whole number of cycles inside the loop, so the seam is silent.
    static AudioClip CreateMusicLoop()
    {
        const int sampleRate = 22050;
        const float loopLength = 16f;
        int sampleCount = Mathf.RoundToInt(sampleRate * loopLength);
        var samples = new float[sampleCount];
        var rng = new System.Random(20261126);
        int[][] chords =
        {
            new[] { 220, 262, 330 }, new[] { 175, 220, 262 }, new[] { 196, 247, 294 }, new[] { 165, 220, 247 }
        };

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float sample = Mathf.Sin(Tau * 55f * t) * 0.12f
                + Mathf.Sin(Tau * 110f * t + 1.3f) * 0.06f
                + Mathf.Sin(Tau * 165f * t) * 0.03f * (1f + 0.5f * Mathf.Sin(Tau * 0.125f * t));
            float beat = t % 4f;
            int chord = Mathf.Min(chords.Length - 1, (int)(t / 4f));
            float envelope = Mathf.SmoothStep(0f, 1f, beat / 0.9f) * Mathf.SmoothStep(0f, 1f, (4f - beat) / 0.9f);
            for (int voice = 0; voice < 3; voice++)
            {
                float frequency = chords[chord][voice];
                sample += (Mathf.Sin(Tau * frequency * t)
                    + 0.3f * Mathf.Sin(Tau * 2f * frequency * t)
                    + 0.12f * Mathf.Sin(Tau * 3f * frequency * t)) * 0.026f * envelope;
            }
            samples[i] = sample + (float)(rng.NextDouble() * 2.0 - 1.0) * 0.0035f;
        }

        int[,] plucks =
        {
            { 5, 440 }, { 13, 523 }, { 20, 659 }, { 30, 587 },
            { 45, 523 }, { 55, 440 }, { 63, 392 }, { 70, 330 },
            { 85, 659 }, { 93, 784 }, { 105, 659 }, { 115, 587 },
            { 125, 523 }, { 133, 440 }, { 140, 392 }, { 150, 330 }
        };
        int pluckSamples = Mathf.RoundToInt(sampleRate * 2.2f);
        for (int n = 0; n < plucks.GetLength(0); n++)
        {
            int start = Mathf.RoundToInt(plucks[n, 0] * 0.1f * sampleRate);
            float frequency = plucks[n, 1];
            for (int k = 0; k < pluckSamples; k++)
            {
                float time = k / (float)sampleRate;
                float value = (Mathf.Sin(Tau * frequency * time) * Mathf.Exp(-5f * time)
                    + 0.4f * Mathf.Sin(Tau * 2f * frequency * time) * Mathf.Exp(-8f * time)
                    + 0.15f * Mathf.Sin(Tau * 3f * frequency * time) * Mathf.Exp(-11f * time))
                    * 0.085f * Mathf.Min(1f, time / 0.004f);
                samples[(start + k) % sampleCount] += value;
            }
        }

        for (int pop = 0; pop < 110; pop++)
        {
            int start = rng.Next(sampleCount);
            int length = Mathf.RoundToInt(sampleRate * (0.004f + 0.006f * (float)rng.NextDouble()));
            float amplitude = 0.012f + 0.05f * (float)rng.NextDouble();
            float state = 0f;
            for (int k = 0; k < length; k++)
            {
                state += ((float)(rng.NextDouble() * 2.0 - 1.0) - state) * 0.35f;
                samples[(start + k) % sampleCount] += state * amplitude * (1f - k / (float)length);
            }
        }

        for (int i = 0; i < sampleCount; i++)
            samples[i] = Mathf.Clamp(samples[i] * 0.9f, -1f, 1f);

        AudioClip clip = AudioClip.Create("Lantern Ward Loop", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
