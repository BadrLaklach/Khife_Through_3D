# Lantern Ward - Full Project Guide

A complete, illustrated walkthrough of the **Lantern Ward** Unity project: every file, every prefab, every
scene object, what each one is for, and how the important parts work.

| | |
|---|---|
| Project folder | `Khife_Through_3D/` |
| Engine | Unity **6000.6.5f1** with the **Universal Render Pipeline 17.6.0** |
| Scene | `Assets/Scenes/SampleScene.unity` |
| Code | 9 runtime scripts, 2 editor scripts, 1 test file (all commented) |
| Guide written | 2026-12-17 |

---

## Table of contents

1. [The game in one page](#1-the-game-in-one-page)
2. [Tech stack and project settings](#2-tech-stack-and-project-settings)
3. [Folder map and assemblies](#3-folder-map-and-assemblies)
4. [File-by-file inventory](#4-file-by-file-inventory)
5. [Hierarchies: scene, prefabs, HUD](#5-hierarchies-scene-prefabs-hud)
6. [Architecture overview](#6-architecture-overview)
7. [Deep dives](#7-deep-dives)
8. [Timing reference](#8-timing-reference)
9. [Tuning cheat sheet](#9-tuning-cheat-sheet)
10. [Known state and notes](#10-known-state-and-notes)
11. [Glossary](#11-glossary)

**About the diagrams.** Every diagram is a Mermaid code block. Copy the text inside a block into any
Mermaid renderer to draw it: [mermaid.live](https://mermaid.live), VS Code with a Mermaid preview
extension, GitHub or GitLab (they render `mermaid` blocks in Markdown by themselves), Obsidian, or Notion.
The diagram types used are flowchart, state diagram, sequence diagram, class diagram and ER diagram.

---

## 1. The game in one page

**Lantern Ward** is a one-touch arcade game made for portrait phones. A carved pumpkin, the *warden*,
spins on three axes at speeds that change without warning. You throw swords at it. The rind is divided
into **12 patches**. A sword that lands in an open patch *claims* it. Claim all twelve and the warden is
sealed. There are three wardens, fought one after another, each with its own sword.

### The rules

| Event | Result |
|---|---|
| Tap anywhere on the warden | A sword is thrown at that point. **One sword is in the air at a time.** |
| Sword lands in an **open** patch | Patch claimed. Its rim turns from ember to a bright charred glow. |
| Sword lands on a **claimed** patch | **BAD CUT** - the run is lost immediately. |
| Sword lands too close to a sword already in the rind | **STEEL COLLISION** - the run is lost immediately. |
| Sword flies past the warden | A miss. The sword is gone. |
| More open patches than swords left | **OUT OF THROWS** - the run is lost. |
| All 12 patches claimed | **Win.** One rank seal per sword still left (1 to 3). |

Each ward gives **15 swords for 12 patches**: three spare, and a perfect run uses exactly 12.

### The three wards

| Ward | Warden | Pumpkin model | Sword | Sword model | Patch ember (open / claimed) |
|---|---|---|---|---|---|
| 01 | **Wickjaw** | `SM_Pumpkin02` | **Ivory Thorn** | `Sword11_Bone` | orange / ember |
| 02 | **The Grinner** | `SM_Pumpkin03` | **Red Rook** | `Sword12_Red` | coral red / ember |
| 03 | **Hollow Crown** | `SM_Pumpkin04` | **Cinder Brand** | `Sword15_Lava` | gold / pale gold |

### What a session looks like

```mermaid
flowchart LR
    T["Title screen<br/>wordmark, route, records, BEGIN"] --> W1["Ward 01 - Wickjaw<br/>12 patches, 15 swords"]
    W1 -->|sealed| W2["Ward 02 - The Grinner<br/>12 patches, 15 swords"]
    W2 -->|sealed| W3["Ward 03 - Hollow Crown<br/>12 patches, 15 swords"]
    W3 -->|sealed| E["Cutting report<br/>THE WARD IS LIT"]
    E -->|main button starts the campaign again| W1
    L["Any loss<br/>BAD CUT / STEEL COLLISION / OUT OF THROWS"] -->|TRY THIS WARD AGAIN| R["Same ward restarted"]
    L -->|BACK TO TITLE| T
    W1 -.-> L
    W2 -.-> L
    W3 -.-> L
```

After the last warden the report shows a single button labelled **RETURN TO TITLE**. What it actually
does is start the campaign again at ward 1 (see [10. Known state and notes](#10-known-state-and-notes)).

### What is on screen during a run

- **Top:** wordmark, pause and sound buttons, the warden's name, "WARD 01 / 03", the *route* (a thin line
  with three diamond seals and an ember fill that grows with each sealed warden) and the sword's name.
- **Middle:** the warden itself, spinning, with twelve glowing patch outlines; a small ring under the
  finger shows where a sword would land (bone on an open patch, red on a claimed one).
- **Bottom:** "PATCHES 00 / 12" with twelve tally segments on the left, "THROWS 15" with fifteen sword
  icons on the right, the aim status line, a short toast for every throw, and the throw hint.

---

## 2. Tech stack and project settings

### Packages

| Package | Version | Used for |
|---|---|---|
| `com.unity.render-pipelines.universal` | 17.6.0 | Rendering (URP), bloom, colour grading |
| `com.unity.inputsystem` | 1.20.0 | Touch, mouse and keyboard input |
| `com.unity.ugui` | 2.6.0 | Canvas, Image, Button, layout groups |
| TextMesh Pro (bundled with uGUI) | - | Every text label (font: LiberationSans SDF) |
| `com.unity.test-framework` | 1.8.0 | The eight Play Mode tests |
| `com.coplaydev.unity-mcp` | 10.3.0 | Editor tooling only (MCP for Unity). Not part of the game. |

Other entries in `Packages/manifest.json` (AI assistant, navigation, timeline, visual scripting, collab,
IDE integrations and the built-in modules) come with the Unity template. The game does not use them.

### Player and quality settings (`ProjectSettings/`)

| Setting | Value | Where |
|---|---|---|
| Product name | Lantern Ward | `ProjectSettings.asset` |
| Company / version | DefaultCompany / 0.1.0 | `ProjectSettings.asset` |
| Orientation | Portrait only (no auto-rotate) | `ProjectSettings.asset` |
| Default window | 540 x 960, windowed, resizable (a phone-shaped window on desktop) | `ProjectSettings.asset` |
| Run in background | On | `ProjectSettings.asset` |
| Bundle identifier | `com.lanternward.demo` (Android, iOS, Standalone) | `ProjectSettings.asset` |
| Colour space | Linear | `ProjectSettings.asset` |
| Fixed physics step | 0.02 s (50 Hz), maximum 0.333 s | `TimeManager.asset` |
| Scripting backend | Mono (Standalone), IL2CPP ARM64 (Android, Vulkan, min API 26) | `ProjectSettings.asset` |
| Quality levels | `Mobile` -> `Mobile_RPAsset`, `PC` -> `PC_RPAsset`; **PC is the current level** | `QualitySettings.asset` |
| MSAA | 4x on both pipeline assets | `Assets/Settings/*_RPAsset.asset` |
| VSync | Off (the game asks for 60 fps itself in `Awake`) | `QualitySettings.asset` |
| Scenes in build | `Assets/Scenes/SampleScene.unity` (index 0, enabled) | `EditorBuildSettings.asset` |

---

## 3. Folder map and assemblies

### Top level

```
Khife_Through_3D/
├─ Assets/                     everything Unity imports
│  ├─ Scenes/                  SampleScene.unity  (the one and only scene)
│  ├─ Scripts/                 9 runtime scripts + KnifeHit.Runtime.asmdef
│  ├─ Editor/                  LanternWardSetup.cs, KnifeHitSetup.cs (editor-only)
│  ├─ Tests/                   CoverageGameplayTests.cs + KnifeHit.PlayModeTests.asmdef
│  ├─ Prefabs/
│  │  ├─ Bosses/               Ward01_Wickjaw, Ward02_TheGrinner, Ward03_HollowCrown
│  │  ├─ Weapons/              Ward01_IvoryThorn, Ward02_RedRook, Ward03_CinderBrand
│  │  └─                      ImpactBurst, VictoryBurst, Knife*, SphereTarget*
│  ├─ Data/
│  │  ├─ DefaultSphereCoverage.asset      the 12-patch layout + sword budget
│  │  └─ BossLevels/           Ward01_Wickjaw.asset, Ward02_TheGrinner.asset, Ward03_HollowCrown.asset
│  ├─ KnifeHitMaterials/       materials, generated textures and UI sprites
│  │  └─ SwordURP/             URP conversions of the sword kit materials
│  ├─ Settings/                URP pipeline assets, renderer data, volume profiles
│  ├─ Art/                     LanternWard-AppIcon.png, LanternWard-ArtDirection.md
│  ├─ Screenshots/             older preview captures (reference only)
│  ├─ Scary Pumpkins Kit/      imported art: pumpkin meshes, maps, materials, prefabs
│  ├─ Blink/Art/Weapons/       imported art: free low-poly swords
│  ├─ TextMesh Pro/            TMP essentials (font, shaders)
│  ├─ TutorialInfo/            Unity template leftovers (Readme scripts)
│  ├─ InputSystem_Actions.inputactions   default actions used by the UI input module
│  └─ Readme.asset             template readme
├─ ProjectSettings/            player, quality, physics, graphics, build settings
├─ Packages/manifest.json      package list
├─ Builds/Windows/LanternWard/ the demo build (Lantern Ward.exe)
├─ Backups/                    lantern-ward-pre-demo-2026-12-16.tar.gz
├─ Docs/                       this guide
├─ Library/, Temp/, Logs/, UserSettings/   Unity-generated, do not edit
└─ *.csproj, *.sln             IDE project files generated by Unity
```

Items marked `*` are leftovers from the prototype and are not used by the game (see
[10. Known state and notes](#10-known-state-and-notes)).

### Assemblies

Code is split into four compiled assemblies. The split matters: it is what keeps editor code out of the
build and lets the tests reach the game's public methods.

| Assembly | Contains | Referenced by | In a build? |
|---|---|---|---|
| **KnifeHit.Runtime** | `Assets/Scripts/*` | editor assembly, tests | yes |
| **Assembly-CSharp-Editor** | `Assets/Editor/*`, `Assets/TutorialInfo/Editor/*` | - | no |
| **KnifeHit.PlayModeTests** | `Assets/Tests/*` | - | no |
| **Assembly-CSharp** | `Assets/TutorialInfo/Readme.cs` only | - | yes (harmless) |

```mermaid
flowchart TB
    subgraph RUNTIME["KnifeHit.Runtime  (Assets/Scripts)"]
        KGC["KnifeGameController"]
        RT["RotatingTarget"]
        KP["KnifeProjectile"]
        KD["KnifeDefinition"]
        SCD["SphereCoverageDefinition"]
        BLD["BossLevelDefinition"]
        CF["CameraFraming"]
        LB["LanternBackdrop"]
        SAF["SafeAreaFitter"]
    end
    subgraph EDITOR["Assembly-CSharp-Editor  (editor only)"]
        LWS["LanternWardSetup<br/>the generator"]
        KHS["KnifeHitSetup<br/>menu shim"]
    end
    subgraph TESTS["KnifeHit.PlayModeTests  (editor only)"]
        T["CoverageGameplayTests"]
    end
    PKG1["Unity.InputSystem"] --> RUNTIME
    PKG2["Unity.ugui"] --> RUNTIME
    PKG3["Unity.TextMeshPro"] --> RUNTIME
    EDITOR -->|builds scene, prefabs, assets| RUNTIME
    TESTS -->|calls public API| RUNTIME
```

---

## 4. File-by-file inventory

Line counts include the explanatory comments added for this guide.

### 4.1 Runtime scripts (`Assets/Scripts/`, assembly `KnifeHit.Runtime`)

| File | Lines | One-line purpose |
|---|---|---|
| `KnifeGameController.cs` | 1725 | The game brain: state machine, input, outcomes, HUD, transitions, feedback, audio. |
| `RotatingTarget.cs` | 782 | The warden: random three-axis spin, patch claiming, generated patch visuals, sword seating. |
| `KnifeProjectile.cs` | 124 | The sword in flight: moves, sweeps for the surface, reports hit / collision / miss. |
| `SphereCoverageDefinition.cs` | 187 | Data: the 12 patch normals and the sword budget, plus geometric queries. |
| `KnifeDefinition.cs` | 90 | Data: where a sword's tip is, its collision radius, embed depth and blade width. |
| `CameraFraming.cs` | 112 | Owns the camera transform: three poses, smooth blends, lens fit, shake offset. |
| `LanternBackdrop.cs` | 92 | The lantern: brightens halo, ground pool and wick light as patches are claimed. |
| `SafeAreaFitter.cs` | 79 | Keeps the HUD inside the phone's safe area. |
| `BossLevelDefinition.cs` | 49 | Data: one ward's names, prefabs, sword budget and ember colours. |
| `KnifeHit.Runtime.asmdef` | - | Assembly definition: name and the three package references. |

#### `KnifeGameController.cs` - the game brain

One `sealed` MonoBehaviour on the scene object **Lantern Ward Campaign**. It owns everything that is not
the warden or the sword in flight.

| Section | Members | What it does |
|---|---|---|
| 1. Constants | `enum RunState { Menu, Playing, Won, Lost, Paused }`, pref keys, palette | The five states, the two `PlayerPrefs` keys, UI colours. |
| 2. Inspector fields | `target`, `knifePrefab`, `launchPoint`, `campaignLevels`, ~40 HUD references, 2 `AudioSource`, impact light, 2 particle prefabs | Every reference it needs; all assigned by the generator. |
| 3. Public state | `State`, `CurrentLevelIndex`, `RemainingKnives`, `ProjectileInFlight`, `CoveredCount` | Read by the HUD, the projectile and the tests. |
| 4. Runtime state | `activeProjectile`, `pips`, 8 coroutine handles, 9 audio clips, `soundEnabled`, `hintSeen` | Rebuilt from scratch in `Awake`. |
| 5. Lifecycle | `Awake`, `Start`, `OnDestroy`, `OnApplicationPause` | Sets 60 fps, synthesises audio, shows the title, frees clips, auto-pauses. |
| 6. Input | `Update`, `TryThrowAt`, `TryThrowAlongRay`, `UpdateAimPreview`, `SetAimStatus` | Turns a tap into a throw; draws the aim reticle. |
| 7. Outcomes | `ConsumeKnife`, `RegisterHit` (x2), `RegisterMiss`, `RegisterCollision` | The sword economy and the three ways a throw can end. |
| 8. Flow | `ResetGame`, `ShowMenu`, `BeginCampaign`, `PauseGame`, `ResumeGame`, `RestartWard`, `QuitToTitle`, `RunTransition`, `ToggleSound`, `HandleEndAction`, `TransitionToWard`, `TransitionToMenu`, `SwapWard`, `ApplyWardColors`, `CoverageLevel`, `BestThrowCount` | Every state change goes through one of these. |
| 9. Records | `RecordBest`, `RefreshTitleRecords`, `Jolt` | Fewest throws per warden, saved between sessions. |
| 10. HUD | `UpdateCampaignHud`, `EndGame`, `FadeEndPanel`, `RefreshHud`, `RebuildPips` | Writes the header, the route, the report card and the counters. |
| 11. Feedback | `ShowToast`, `DismissHint`, `StopFeedback`, `ClearVictory`, `ShowPanel`, `ShowIntroBanner`, `IntroBannerRoutine`, `FadeTo`, `FadeRoutine`, `FlashDamage`, `DamageFlashRoutine`, `HintFade`, `ToastAnimation`, `Pulse`, `Pop`, `ShakeCamera`, `CameraShake`, `SetCameraOffset`, `PlayImpact`, `PlayVictory` | Everything that moves, flashes or shakes. |
| 12. Audio | `ApplySoundState`, `PlayClip`, `DestroyClip`, `SynthSample`, `CreateFeedbackClips`, `Ping`, `Note`, `Synthesize`, `CreateMusicLoop` | Synthesises all sound effects and the music loop in code. |

#### `RotatingTarget.cs` - the warden

One component with four jobs: motion, coverage, visuals and knives. Its central idea is the **local
normal**: a position on the warden is a unit vector in the warden's own space (the direction from the
centre out to the surface point). Because everything is stored in local space, the warden can spin
freely while patches, rims and stuck swords turn with it.

| Group | Members |
|---|---|
| State | `TargetCollider`, `ColliderCenter`, `CellCount`, `CoveredCount`, `UncoveredCount`, `IsSpinning`, `SpeedScale` |
| Lifecycle | `Awake` (builds everything), `FixedUpdate` (the spin), `OnDestroy` (frees meshes) |
| Coordinates | `ToLocalSurfaceNormal(worldNormal)`, `ToLocalSurfaceDirection(worldPoint)` |
| Colliders | `OwnsCollider`, `RaycastTarget`, `TryProjectDirection`, `GetCombinedColliderBounds`, `ProjectedColliderExtent` |
| Cell queries | `FindCell`, `IsCellCovered`, `IsBlocked` |
| Knives | `TryAttachKnife` |
| Coverage state | `MarkCellCovered`, `ResetTarget`, `Stop`, `EnsureCoverageState` |
| Aim preview | `ShowAimPreview`, `HideAimPreview` |
| Visual construction | `SurfacePoint`, `BuildCellVisuals`, `BuildCellRing`, `BuildAimReticle`, `BuildCellMesh` |
| Visual state | `SetCellVisual`, `PulseCell` |
| Motion | `ChooseNewMotionTarget`, `RandomAngularVelocity`, `RandomSignedSpeed` |

#### `KnifeProjectile.cs` - the sword in flight

Lives on the root of each sword prefab. One `Update` per frame while flying:

1. Speed: starts at `launchSpeed`, eases to `speed` over `accelerationTime`.
2. Sweep: `Physics.SphereCast` from the **tip** along the flight direction for this frame's distance.
3. Only a collider the warden **owns** counts (`target.OwnsCollider`); anything else is flown through.
4. On contact: `target.TryAttachKnife(...)`; success -> `game.RegisterHit(cell, point, normal)`, refusal
   -> `game.RegisterCollision(...)` and the sword destroys itself.
5. No contact: move, roll about the long axis, and after `maximumTravelDistance` give up: `game.RegisterMiss()`.

#### `KnifeDefinition.cs` - a sword's geometry

| Member | Value on the prefabs | Meaning |
|---|---|---|
| `tip` | child **Sword Tip** at z = 0.678 / 0.694 / 0.692 | The sharp point. Its forward axis points out of the tip. |
| `fallbackTipPosition`, `fallbackTipForward` | (0, 0, 0.46), +Z | Used only when no marker is assigned. |
| `collisionRadius` | 0.035 | Radius of the sphere swept in front of the point. |
| `embedDepth` | 0.06 | How far the point sinks into the rind. |
| `surfaceFootprintDegrees` | 9.5 | Angular half-width of the blade, used to space swords. |

Methods: `TipPosition`, `TipForward`, `LocalTipForward` (accessors), `AlignTipForward(direction)`
(rotates the sword so the point looks along a direction) and `PlaceTipAtSurface(point, normal)` (seats the
sword into the surface).

#### `SphereCoverageDefinition.cs` - the patch layout (ScriptableObject)

| Member | Meaning |
|---|---|
| `cellNormals` (private) | 12 unit vectors: the centres of the patches. |
| `knifeInventory` (private) | 15. Fallback sword budget for scenes without a level asset. |
| `CellCount`, `KnifeInventory` | Accessors. |
| `SetCellNormals`, `SetKnifeInventory` | Setters used by the generator and the tests. |
| `GetCellNormal(i)` | Patch centre, clamped to a valid index. |
| `FindNearestCell(localDirection)` | The patch a direction points at (largest dot product). |
| `GetCellPolygon(i)` | The ordered corners of the patch (its spherical Voronoi region). |
| `EnsureDefaultLayout()`, `CreateDefaultCellNormals()` | The default icosahedron layout. |

#### `BossLevelDefinition.cs` - one ward (ScriptableObject)

`bossName`, `weaponName`, `briefing`, `bossPrefab`, `swordPrefab`, `knifeInventory` (15),
`openPatchGlow`, `claimedPatchGlow`.

#### `CameraFraming.cs` - the camera

| Member | Value | Meaning |
|---|---|---|
| `gameplayPosition` / `gameplayLookAt` | (0, 0.12, -5.4) -> (0, -0.21, 0) | Pose during a run. |
| `titlePosition` / `titleLookAt` / `titleVerticalFov` | (0, 0.12, -5.4) -> (0, -0.68, 0), 31 deg | Close-up behind the wordmark. |
| `reportPosition` / `reportLookAt` / `reportVerticalFov` | (0, 0.05, -6.6) -> (0, -0.05, 0), 34 deg | A step back for the cutting report. |
| `verticalFov` | 33.5 | Vertical field of view on a 9:16 screen. |
| `minimumHorizontalFov` | 19.5 | Never narrower than this, whatever the aspect ratio. |
| `blendSpeed` | 3 | Blend units per second (0 -> 1 in a third of a second). |
| `ShowTitle(bool)`, `ShowReport(bool)`, `ShakeOffset` | | The only things other scripts touch. |

#### `LanternBackdrop.cs` - the lantern

| Member | Meaning |
|---|---|
| `glow`, `pool`, `lanternLight` | The three scene objects it drives (**Ward Glow**, **Ground Pool**, **Wick Light**). |
| `dimGlow` / `litGlow`, `dimPool` / `litPool` | HDR colours at level 0 and level 1. |
| `dimLight` (0.3) / `litLight` (1.2) | Point light intensity at level 0 and 1. |
| `responseSpeed` (2.2) | How fast the shown level chases the requested level. |
| `flickerAmount` (0.24) | Strength of the candle flicker. |
| `SetLevel(float)`, `Level` | The only public interface. |

#### `SafeAreaFitter.cs` - safe area

`Awake` and `OnRectTransformDimensionsChange` -> `Apply()`: reads `Screen.safeArea`, converts the four
insets from pixels to canvas units, writes them as `offsetMin` / `offsetMax` on a stretched
RectTransform, and skips the write when nothing changed.

### 4.2 Editor scripts (`Assets/Editor/`, assembly `Assembly-CSharp-Editor`)

| File | Lines | Purpose |
|---|---|---|
| `LanternWardSetup.cs` | 1959 | **The generator.** Menu `Tools > Lantern Ward > Rebuild Campaign Scene`. Builds the scene, the six gameplay prefabs, the two particle prefabs, the data assets, the materials, every UI sprite, the app icon and the player settings. |
| `KnifeHitSetup.cs` | 20 | A shim that keeps the prototype's menu entry `Tools > Knife Hit > Create MVP Scene`; it only calls `LanternWardSetup.CreateScene()`. |

### 4.3 Tests (`Assets/Tests/`, assembly `KnifeHit.PlayModeTests`)

| File | Lines | Purpose |
|---|---|---|
| `CoverageGameplayTests.cs` | 282 | Eight Play Mode tests of the rules: layout, claim-once, footprint spacing, win, running out of throws, restarts, a real throw into a claimed patch. |
| `KnifeHit.PlayModeTests.asmdef` | - | Test assembly; references `KnifeHit.Runtime` and TextMesh Pro. |

### 4.4 Scene

| File | Purpose |
|---|---|
| `Assets/Scenes/SampleScene.unity` | The whole game. Built by `LanternWardSetup.CreateScene()`. Full tree in section 5. |

### 4.5 Prefabs (`Assets/Prefabs/`)

**Used by the game**

| Prefab | Built by | Contents | Purpose |
|---|---|---|---|
| `Bosses/Ward01_Wickjaw.prefab` | `CreateBossPrefab` | Rigidbody + RotatingTarget > `SM_Pumpkin02` (scale 1.322) > 3 mesh parts with MeshColliders | Warden 1. |
| `Bosses/Ward02_TheGrinner.prefab` | `CreateBossPrefab` | Same, with `SM_Pumpkin03` (scale 1.127, 1 mesh part) | Warden 2. |
| `Bosses/Ward03_HollowCrown.prefab` | `CreateBossPrefab` | Same, with `SM_Pumpkin04` (scale 1.406, 1 mesh part) | Warden 3. |
| `Weapons/Ward01_IvoryThorn.prefab` | `CreateSwordPrefab` | KnifeDefinition + TrailRenderer + KnifeProjectile > `Sword11_Bone` (scale 0.335), child `Sword Tip` | Sword 1. |
| `Weapons/Ward02_RedRook.prefab` | `CreateSwordPrefab` | Same, with `Sword12_Red` (scale 0.471) | Sword 2. |
| `Weapons/Ward03_CinderBrand.prefab` | `CreateSwordPrefab` | Same, with `Sword15_Lava` (scale 0.341) | Sword 3. |
| `ImpactBurst.prefab` | `CreateImpactPrefab` | ParticleSystem + ParticleSystemRenderer | Spark at a contact point (28 embers, 0.42 s). |
| `VictoryBurst.prefab` | `CreateVictoryPrefab` | ParticleSystem + ParticleSystemRenderer | Win flourish (170 embers, 1.4 s). |

**Leftovers from the prototype (not referenced by the scene or by any level asset)**

| Prefab | What it was |
|---|---|
| `Knife.prefab` | The prototype's sword: two boxes (blade, handle) with a `Tip` marker. |
| `SphereTarget.prefab` | The prototype's target: a sphere with two orbit rings. |
| `Weapons/Ward01_BloodOath.prefab` | An earlier fourth sword built from `Sword11_Blood`. |

### 4.6 Data assets (`Assets/Data/`)

| File | Type | Contents |
|---|---|---|
| `DefaultSphereCoverage.asset` | `SphereCoverageDefinition` | 12 cell normals (icosahedron vertices), `knifeInventory` = 15. Shared by all three wardens. |
| `BossLevels/Ward01_Wickjaw.asset` | `BossLevelDefinition` | Names, briefing, warden + sword prefab, 15 swords, orange embers. |
| `BossLevels/Ward02_TheGrinner.asset` | `BossLevelDefinition` | Same, coral red embers. |
| `BossLevels/Ward03_HollowCrown.asset` | `BossLevelDefinition` | Same, gold embers. |

How the data is wired together:

```mermaid
erDiagram
    CONTROLLER ||--o{ LEVEL : "campaignLevels (3, in play order)"
    CONTROLLER }o--|| TARGET : "target (the warden on stage)"
    CONTROLLER }o--o| SWORD_PREFAB : "knifePrefab (current ward's sword)"
    LEVEL ||--|| BOSS_PREFAB : "bossPrefab"
    LEVEL ||--|| SWORD_PREFAB : "swordPrefab"
    BOSS_PREFAB ||--|{ KIT_MODEL : "nested kit model"
    SWORD_PREFAB ||--|| KIT_SWORD : "nested kit model"
    BOSS_PREFAB ||--|| COVERAGE : "RotatingTarget.coverageDefinition"
    BOSS_PREFAB ||--|| RIND_INK : "RotatingTarget.coverageMaterial"
    BOSS_PREFAB ||--|| RIND : "MeshRenderer.sharedMaterial"
    SCENE ||--|| CONTROLLER : "Lantern Ward Campaign"
    SCENE ||--o| BOSS_PREFAB : "first warden instance"

    CONTROLLER {
        string State
        int CurrentLevelIndex
        int RemainingKnives
    }
    LEVEL {
        string bossName
        string weaponName
        int knifeInventory
        color openPatchGlow
        color claimedPatchGlow
    }
    COVERAGE {
        Vector3Array cellNormals
        int knifeInventory
    }
```

### 4.7 Materials, textures and sprites (`Assets/KnifeHitMaterials/`)

| File | Type | Shader | Used by | Notes |
|---|---|---|---|---|
| `Lantern Rind.mat` | Material | URP Lit | All three wardens | Kit albedo tinted (1, 0.56, 0.28), normal map 0.55, smoothness 0.24. See section 10. |
| `Rind Ink.mat` | Material | URP Unlit, Transparent queue | The 12 patch fills, the 12 rims, the aim reticle | One material for everything; colour comes from MaterialPropertyBlocks. |
| `Lantern Glow.mat` | Material | URP Unlit, additive (One/One) | **Ward Glow**, **Ground Pool** | Uses `Glow_Radial.png`. |
| `Ember.mat` | Material | URP Particles/Unlit, additive | Ash, impact burst, victory burst | Uses `Particle_SoftDot.png`. |
| `WardTrail.mat` | Material | URP Particles/Unlit, transparent | Sword TrailRenderers | |
| `SwordURP/*_URP.mat` (4) | Material | URP Lit | Sword kit models | URP copies of the kit's materials. Red and Lava have emission. |
| `Glow_Radial.png` | Texture 256x256 | - | `Lantern Glow.mat` | Generated: radial falloff. |
| `Particle_SoftDot.png` | Texture 64x64 | - | `Ember.mat` | Generated: soft dot. |
| `UI_WardMark.png` | Sprite 96x96 | - | Route seals (HUD, title, report), app icon | Generated: rounded diamond. |
| `UI_SwordIcon.png` | Sprite 48x112 | - | Sword pips | Generated: blade, guard, grip, pommel. |
| `UI_PauseIcon.png` | Sprite 96x96 | - | Pause button | Generated: two bars. |
| `UI_SpeakerIcon.png` | Sprite 112x96 | - | Sound button | Generated: speaker and waves. |
| `UI_Scrim.png` | Sprite 8x256 | - | Top / bottom scrims, title veil | Generated: vertical alpha ramp. |
| `UI_White.png` | Sprite 8x8 | - | Route fill (`Route Ink`) | Generated: plain white. Needed because an Image without a sprite ignores `fillAmount`. |
| `UI_RoundedPanel.png`, `UI_SoftGlow.png` | Sprites | - | **unused** | Prototype leftovers. |
| `Blade.mat`, `Handle.mat`, `Coverage Cells.mat`, `Sphere.mat`, `Trail.mat` | Materials | URP Lit / Particles | **unused** | Prototype leftovers. |

`Assets/Art/LanternWard-AppIcon.png` (256x256) is generated as well, by `WriteAppIcon`.

### 4.8 Settings (`Assets/Settings/`)

| File | Purpose |
|---|---|
| `PC_RPAsset.asset`, `PC_Renderer.asset` | URP pipeline and renderer for the **PC** quality level (current). MSAA 4x, HDR. |
| `Mobile_RPAsset.asset`, `Mobile_Renderer.asset` | URP pipeline and renderer for the **Mobile** quality level. MSAA 4x, render scale 1. |
| `LanternWardProfile.asset` | The volume profile used by the scene: Bloom, ColorAdjustments, Vignette, Tonemapping. |
| `DefaultVolumeProfile.asset`, `SampleSceneProfile.asset`, `UniversalRenderPipelineGlobalSettings.asset` | Unity defaults, not changed by the game. |

### 4.9 Imported art and template files

| Folder / file | What it is | How the game uses it |
|---|---|---|
| `Assets/Scary Pumpkins Kit/` | An imported pumpkin pack: `Prefab/SM_Pumpkin0x.prefab`, meshes, maps, materials | The generator nests `SM_Pumpkin02/03/04` inside the three warden prefabs. Only the base colour, normal and emissive maps are used, through `Lantern Rind.mat`. Texture sizes are capped at 2048. |
| `Assets/Blink/Art/Weapons/LowPoly/FreeSwords/` | An imported pack of low-poly swords | The generator nests `Sword11_Bone`, `Sword12_Red`, `Sword15_Lava` inside the three sword prefabs and converts their materials to URP. Texture sizes capped at 1024. |
| `Assets/TextMesh Pro/` | TMP essentials | `LiberationSans SDF` is the only font in the game. |
| `Assets/InputSystem_Actions.inputactions` | Default Input System actions | Assigned to the EventSystem's `InputSystemUIInputModule` so buttons work. |
| `Assets/Art/LanternWard-ArtDirection.md` | The art direction notes (palette, ward pairings, rules) | Reference. |
| `Assets/Art/LanternWard-AppIcon.png` | App icon | Set as the icon for all platforms. |
| `Assets/Screenshots/` | 20 PNGs from 2026-11-19 and 2026-11-26 | Older previews of the prototype and of earlier iterations. Not used at runtime. |
| `Assets/TutorialInfo/`, `Assets/Readme.asset` | Unity URP template readme | Not part of the game. |
| `*.meta` files | Unity's import settings and GUIDs | One per asset and folder. Never edit by hand, never delete one without its asset. |

### 4.10 Outside `Assets/`

| Path | Purpose |
|---|---|
| `Builds/Windows/LanternWard/Lantern Ward.exe` | The playable demo build (Windows, Mono). |
| `Builds/Windows/KnifeHit/`, `Builds/Windows/KnifeHit-Orbital/` | Older prototype builds. |
| `Backups/lantern-ward-pre-demo-2026-12-16.tar.gz` | Backup of the project taken before the demo work. |
| `Docs/LanternWard-Full-Guide.md` | This document. |
| `ProjectSettings/` | Player, quality, physics, graphics, time, build settings. |
| `Packages/manifest.json` | Package list. |
| `Library/`, `Temp/`, `Logs/`, `UserSettings/` | Generated by Unity. Safe to delete when the editor is closed (it re-imports on next open). |


---

## 5. Hierarchies: scene, prefabs, HUD

### 5.1 The scene (`SampleScene.unity`)

The full tree as it appears in the Hierarchy window. The comment after `--` is what the object is for.

```
SampleScene
│
├─ Main Camera                    -- Camera, AudioListener, UniversalAdditionalCameraData, CameraFraming
│                                    The only camera. Never moved by hand: CameraFraming places it every frame.
├─ Lantern Key Light              -- Light (directional), soft shadows
│                                    Warm key light on the carved face.
├─ Ember Rim Light                -- Light (directional)
│                                    Orange rim light from behind the warden.
├─ Warm Film Grade                -- Volume (global)
│                                    Applies LanternWardProfile: bloom, colour grade, vignette, tonemapping.
├─ Lantern Backdrop               -- LanternBackdrop
│  ├─ Ward Glow                   -- MeshFilter, MeshRenderer   the halo quad far behind the warden
│  ├─ Ground Pool                 -- MeshFilter, MeshRenderer   the pool of light under the warden
│  └─ Wick Light                  -- Light (point)              warm light in front of the warden
├─ Slow Lantern Ash               -- ParticleSystem, ParticleSystemRenderer
│                                    Slow rising embers around the warden.
├─ Ward 01 - Wickjaw              -- Rigidbody, RotatingTarget
│  │                                 THE WARDEN. An instance of Prefabs/Bosses/Ward01_Wickjaw.prefab.
│  └─ SM_Pumpkin02                -- the kit model, turned to face the camera
│     ├─ pumpkin2_L_0             -- MeshFilter, MeshRenderer, MeshCollider
│     ├─ pumpkin2_L_1             -- MeshFilter, MeshRenderer, MeshCollider
│     └─ pumpkin2_L_2             -- MeshFilter, MeshRenderer, MeshCollider
├─ Sword Throw Point              -- Transform only
│                                    Where every sword starts its flight.
├─ Impact Flash                   -- Light (point)
│                                    Flashes at the contact point of every hit and clash.
├─ HUD                            -- Canvas, CanvasScaler, GraphicRaycaster
│  ├─ Top Scrim                   -- Image      dark gradient behind the top HUD
│  ├─ Bottom Scrim                -- Image      dark gradient behind the bottom HUD
│  ├─ Safe Area                   -- RectTransform, SafeAreaFitter
│  │  ├─ Play HUD                 -- CanvasGroup
│  │  │  ├─ Wordmark              -- TextMeshProUGUI  "LANTERN WARD"
│  │  │  ├─ Pause Button          -- Image, Button
│  │  │  │  └─ Pause Button Icon  -- Image
│  │  │  ├─ Sound Button          -- Image, Button
│  │  │  │  ├─ Sound Button Icon  -- Image
│  │  │  │  └─ Sound Slash        -- Image      the line crossing the speaker when muted
│  │  │  ├─ Warden Name           -- TextMeshProUGUI  e.g. "WICKJAW"
│  │  │  ├─ Ward Index            -- TextMeshProUGUI  "WARD 01 / 03"
│  │  │  ├─ Route Rail            -- Image      the thin line of the route
│  │  │  ├─ Route Ink             -- Image      the ember fill that grows (horizontal fill)
│  │  │  ├─ Ward Seal 1..3        -- Image      the three diamonds on the route
│  │  │  ├─ Steel Name            -- TextMeshProUGUI  "STEEL / IVORY THORN"
│  │  │  ├─ Objective             -- TextMeshProUGUI  the one-line rule reminder
│  │  │  ├─ Patches Label         -- TextMeshProUGUI  "PATCHES"
│  │  │  ├─ Patches Counter       -- TextMeshProUGUI  "00 / 12"
│  │  │  ├─ Patch Tally 01..12    -- Image      one segment per patch
│  │  │  ├─ Throws Label          -- TextMeshProUGUI  "THROWS"
│  │  │  ├─ Throws Counter        -- TextMeshProUGUI  "15"
│  │  │  ├─ Sword Pips            -- RectTransform, HorizontalLayoutGroup
│  │  │  │  └─ Pip Template       -- Image (inactive)  cloned 15 times at run time
│  │  │  ├─ Tally Rule            -- Image      thin line above the status area
│  │  │  ├─ Action Toast          -- TextMeshProUGUI  "PATCH CLAIMED", "MISSED / TRY AGAIN", ...
│  │  │  ├─ Aim Status            -- TextMeshProUGUI  "OPEN PATCH / READY TO CUT", ...
│  │  │  └─ Throw Hint            -- TextMeshProUGUI  "TAP TO THROW"
│  │  ├─ Intro Banner             -- CanvasGroup
│  │  │  ├─ Intro Plate           -- Image      dark band
│  │  │  ├─ Intro Kicker          -- TextMeshProUGUI  "WARD 01 / 03"
│  │  │  └─ Intro Title           -- TextMeshProUGUI  "WICKJAW"
│  │  ├─ Title Screen             -- CanvasGroup
│  │  │  ├─ Title Veil            -- Image      gradient behind the lower half
│  │  │  ├─ Wordmark Left         -- TextMeshProUGUI  "LANTERN" (set vertically)
│  │  │  ├─ Wordmark Right        -- TextMeshProUGUI  "WARD"     (set vertically)
│  │  │  ├─ Title Kicker          -- TextMeshProUGUI  "A CUTTING TRIAL IN THREE WARDS"
│  │  │  ├─ Title Route           -- Image
│  │  │  ├─ Title Seal 1..3       -- Image
│  │  │  ├─ Title Warden 1..3     -- TextMeshProUGUI  the three names
│  │  │  ├─ Title Record 1..3     -- TextMeshProUGUI  "SEALED IN 12" or "UNSEALED"
│  │  │  ├─ Title How To          -- TextMeshProUGUI  two lines of rules
│  │  │  └─ Begin Button          -- Image, Button
│  │  │     └─ Begin Button Label -- TextMeshProUGUI  "BEGIN THE WARD"
│  │  ├─ Cutting Report           -- CanvasGroup
│  │  │  ├─ Report Veil           -- Image      near-black veil over the whole screen
│  │  │  ├─ Report Rule           -- Image      ember line
│  │  │  ├─ Report Kicker         -- TextMeshProUGUI  "CUTTING REPORT / WARD 01"
│  │  │  ├─ End Title             -- TextMeshProUGUI  "HEAD SEALED", "BAD CUT", ...
│  │  │  ├─ End Subtitle          -- TextMeshProUGUI
│  │  │  ├─ Report Seal 1..3      -- Image      rank: one per sword left
│  │  │  ├─ End Stats             -- TextMeshProUGUI  "PATCHES 12 / 12   THROWS LEFT 03"
│  │  │  ├─ Report Button         -- Image, Button   main action
│  │  │  │  └─ Report Button Label-- TextMeshProUGUI  "FACE THE NEXT WARDEN" or "TRY THIS WARD AGAIN"
│  │  │  └─ Title Button          -- Image, Button
│  │  │     └─ Title Button Label -- TextMeshProUGUI  "BACK TO TITLE"
│  │  └─ Pause Menu               -- CanvasGroup
│  │     ├─ Pause Veil            -- Image
│  │     ├─ Pause Title           -- TextMeshProUGUI  "PAUSED"
│  │     ├─ Resume Button         -- Image, Button
│  │     │  └─ Resume Button Label-- TextMeshProUGUI
│  │     ├─ Pause Restart Button  -- Image, Button
│  │     │  └─ ... Label          -- TextMeshProUGUI  "RESTART WARD"
│  │     └─ Pause Quit Button     -- Image, Button
│  │        └─ ... Label          -- TextMeshProUGUI  "QUIT TO TITLE"
│  ├─ Damage Flash                -- Image      red veil, on top of every screen
│  └─ Fade Veil                   -- Image      black veil used by the transitions
├─ Lantern Ward Campaign          -- KnifeGameController, AudioSource (effects), AudioSource (music)
│                                    THE BRAIN. Everything above is driven from here.
└─ EventSystem                    -- EventSystem, InputSystemUIInputModule
                                     Makes the buttons react to touch and mouse.
```

Children are drawn in order, so the HUD list is also the layer order: scrims at the back, the Safe Area
with the five screens, then the damage flash and the fade veil on top of everything.

### 5.2 What the camera looks at

All gameplay happens on one line along the camera's view axis (world Z). The camera sits at negative Z
and looks toward positive Z; swords are thrown away from the camera, into the screen.

```mermaid
flowchart LR
    CAM["Main Camera<br/>z = -5.4"] --> LAU["Sword Throw Point<br/>z = -3.05"]
    LAU --> WICK["Wick Light<br/>z = -2.8"]
    WICK --> ASH["Slow Lantern Ash<br/>z = -0.6"]
    ASH --> POOL["Ground Pool<br/>z = -0.3"]
    POOL --> WARD["The warden<br/>z = 0, reach 0.65"]
    WARD --> GLOW["Ward Glow<br/>z = 7"]
```

The two directional lights, the global volume, the controller and the HUD have no position on this line:
the lights and the volume apply everywhere, the controller is plain logic, and the HUD is drawn on top.

### 5.3 Prefab hierarchies

**A warden** (all three share the same shape; only the kit model differs)

```
Ward01_Wickjaw              Rigidbody  (kinematic, no gravity, Interpolate, Continuous Speculative)
                            RotatingTarget  (coverage layout, patch material, spin tuning)
└─ SM_Pumpkin02             rot (0, 180, 0) so the carved face looks at the camera
   │                        scaled so the largest half-extent is 0.65
   ├─ pumpkin2_L_0          MeshFilter, MeshRenderer (Lantern Rind), MeshCollider (non-convex)
   ├─ pumpkin2_L_1          MeshFilter, MeshRenderer, MeshCollider
   └─ pumpkin2_L_2          MeshFilter, MeshRenderer, MeshCollider
```

At run time `RotatingTarget.Awake` adds more children under the root: **Coverage Cell 01..12**,
**Coverage Ring 01..12** and **Aim Reticle**, and every sword that sticks is parented here too.

**A sword** (all three share the same shape)

```
Ward01_IvoryThorn           KnifeDefinition   (tip = the Sword Tip child)
                            TrailRenderer     (the ember streak behind the flying sword)
                            KnifeProjectile   (speed, launch speed, acceleration, roll)
├─ Sword11_Bone             rot (90, 0, 0) so the blade lies along +Z; scaled to 0.8 long
│                           MeshFilter, MeshRenderer
└─ Sword Tip                empty marker at the point of the blade (z = 0.678)
```

**Particles** (both are a single object)

```
ImpactBurst                 ParticleSystem, ParticleSystemRenderer
VictoryBurst                ParticleSystem, ParticleSystemRenderer
```

### 5.4 Objects that only exist at run time

These are never saved in the scene. They appear under the warden and the HUD while the game runs.

| Object | Created by | Parent | Purpose |
|---|---|---|---|
| `Coverage Cell 01..12` | `RotatingTarget.Awake` -> `BuildCellVisuals` | the warden | One fill mesh per patch, hugging the real pumpkin surface. |
| `Coverage Ring 01..12` | same -> `BuildCellRing` | the warden | One glowing rim per patch. |
| `Aim Reticle` | same -> `BuildAimReticle` | the warden | The small ring under the pointer; hidden until shown. |
| `Ward0N_<Sword>(Clone)` | `KnifeGameController.TryThrowAlongRay` | none while flying, the warden once it sticks | A thrown sword. Destroyed on reset with the warden. |
| `Ward NN - <Name>` | `KnifeGameController.SwapWard` | scene root | Warden 2 and 3, replacing the previous one. |
| `ImpactBurst(Clone)` | `PlayImpact` | scene root | Contact spark; destroys itself after 0.42 s. |
| `VictoryBurst(Clone)` | `PlayVictory` | scene root | Win flourish; destroys itself after 1.4 s. |
| `Throw 01..15` | `RebuildPips` | HUD / Safe Area / Play HUD / Sword Pips | Sword icons; clones of `Pip Template`. |

### 5.5 The HUD as layers

```mermaid
flowchart TD
    subgraph CANVAS["HUD  (Screen Space Overlay, 1080 x 1920 design, scaled by width)"]
        direction TB
        S1["Top Scrim + Bottom Scrim<br/>gradients, reach the physical screen edges"]
        SA["Safe Area  (SafeAreaFitter)<br/>keeps content clear of notches"]
        S2["Damage Flash<br/>red veil"]
        S3["Fade Veil<br/>black veil for transitions"]
        subgraph SCREENS["Five screens inside the Safe Area"]
            direction TB
            P["Play HUD"]
            I["Intro Banner"]
            T["Title Screen"]
            R["Cutting Report"]
            PA["Pause Menu"]
        end
        SA --> SCREENS
    end
    S1 --> SA --> S2 --> S3
```

### 5.6 What is visible in each state

| State | Title Screen | Play HUD | Pause Menu | Cutting Report | Intro Banner | Camera pose | Warden | Lantern level |
|---|---|---|---|---|---|---|---|---|
| **Menu** | shown | hidden | hidden | hidden | hidden | title | slow turn (0.22x) | 0.6 |
| **Playing** | hidden | shown | hidden | hidden | about 1.6 s at each ward start | gameplay | full speed | grows with progress |
| **Paused** | hidden | shown | shown | hidden | hidden | gameplay | frozen (`timeScale` 0) | unchanged |
| **Won / Lost** | hidden | hidden | hidden | fades in after 0.9 s / 0.55 s | hidden | report | stopped | 1.0 on a win |

---

## 6. Architecture overview

### 6.1 The big picture

The game is small on purpose: **one controller** that decides everything, **one warden** component that
knows its own patches and swords, **one projectile** component that flies a sword and reports back, and a
few small data and helper types.

- **`KnifeGameController`** owns the state. It is the only code that changes `State`, writes HUD text, or
  starts a transition. It never computes patch geometry: it asks the warden.
- **`RotatingTarget`** owns the warden. It spins itself, remembers which patches are claimed and where the
  swords are, and answers questions such as "which patch is this?" and "may a sword land here?".
- **`KnifeProjectile`** owns one flight. When it touches the warden it asks the warden to attach the sword
  and tells the controller the outcome. Then it goes dormant.
- **Data** is split from behaviour: `SphereCoverageDefinition` (patch layout), `BossLevelDefinition`
  (one ward), `KnifeDefinition` (a sword's measurements) hold values only.

```mermaid
classDiagram
    direction TB

    class KnifeGameController {
        <<MonoBehaviour>>
        +RunState State
        +int CurrentLevelIndex
        +int RemainingKnives
        +bool ProjectileInFlight
        +bool TryThrowAt(Vector2 screenPosition, int pointerId, bool checkUI) bool
        +bool TryThrowAlongRay(Ray ray) bool
        +bool ConsumeKnife() bool
        +RegisterHit(cellIndex, hitPoint, hitNormal)
        +RegisterMiss()
        +RegisterCollision(hitOccupiedRegion, hitPoint, hitNormal)
        +ResetGame()
        +ShowMenu()
        +BeginCampaign()
        +PauseGame()
        +ResumeGame()
        +RestartWard()
        +QuitToTitle()
        +ToggleSound()
        +HandleEndAction()
        +int BestThrowCount(int levelIndex) int
        -EndGame(result, title, subtitle)
        -SwapWard(levelIndex)
    }

    class RotatingTarget {
        <<MonoBehaviour>>
        +Collider TargetCollider
        +Vector3 ColliderCenter
        +int CellCount
        +int CoveredCount
        +int UncoveredCount
        +bool IsSpinning
        +float SpeedScale
        +int FindCell(Vector3 localNormal)
        +bool IsCellCovered(int cellIndex)
        +bool IsBlocked(Vector3 localNormal, float footprintDegrees)
        +bool TryAttachKnife(GameObject knife, Vector3 localNormal, Vector3 hitPoint, Vector3 hitNormal, float footprintDegrees, int cellIndex) bool
        +bool MarkCellCovered(int cellIndex)
        +bool RaycastTarget(Ray ray, float maxDistance, RaycastHit hit)
        +bool OwnsCollider(Collider candidate)
        +Vector3 ToLocalSurfaceDirection(Vector3 worldPoint)
        +Vector3 ToLocalSurfaceNormal(Vector3 worldNormal)
        +ShowAimPreview(localNormal, occupied)
        +HideAimPreview()
        +ResetTarget()
        +Stop()
    }

    class KnifeProjectile {
        <<MonoBehaviour>>
        +RotatingTarget target
        +KnifeGameController game
        +Vector3 flightDirection
        +Initialize(target, game, direction)
    }

    class KnifeDefinition {
        <<MonoBehaviour>>
        +Transform tip
        +float collisionRadius
        +float embedDepth
        +float surfaceFootprintDegrees
        +Vector3 TipPosition
        +Vector3 TipForward
        +Vector3 LocalTipForward
        +AlignTipForward(Vector3 direction)
        +PlaceTipAtSurface(hitPoint, normal)
    }

    class SphereCoverageDefinition {
        <<ScriptableObject>>
        +int CellCount
        +int KnifeInventory
        +SetCellNormals(Vector3 normals)
        +SetKnifeInventory(int value)
        +Vector3 GetCellNormal(int index)
        +int FindNearestCell(Vector3 localDirection)
        +GetCellPolygon(int index) Vector3[]
        +EnsureDefaultLayout()
        +Vector3[] CreateDefaultCellNormals()
    }

    class BossLevelDefinition {
        <<ScriptableObject>>
        +string bossName
        +string weaponName
        +string briefing
        +GameObject bossPrefab
        +GameObject swordPrefab
        +int knifeInventory
        +Color openPatchGlow
        +Color claimedPatchGlow
    }

    class CameraFraming {
        <<MonoBehaviour>>
        +bool ShowingTitle
        +bool ShowingReport
        +Vector3 ShakeOffset
        +ShowTitle(bool show)
        +ShowReport(bool show)
    }

    class LanternBackdrop {
        <<MonoBehaviour>>
        +Renderer glow
        +Renderer pool
        +Light lanternLight
        +float Level
        +SetLevel(float value)
    }

    class SafeAreaFitter {
        <<MonoBehaviour>>
    }

    KnifeGameController --> RotatingTarget : spins, resets, colours
    KnifeGameController --> KnifeProjectile : spawns and tracks
    KnifeGameController ..> BossLevelDefinition : campaignLevels
    KnifeGameController --> CameraFraming : poses and shake
    KnifeGameController --> LanternBackdrop : SetLevel
    KnifeProjectile --> RotatingTarget : sweeps and attaches
    KnifeProjectile ..> KnifeGameController : reports the outcome
    KnifeProjectile ..> KnifeDefinition : tip and radius
    RotatingTarget --> SphereCoverageDefinition : cells
    RotatingTarget ..> KnifeDefinition : seats the sword
    BossLevelDefinition ..> RotatingTarget : ember colours
```

### 6.2 Who calls whom

| Caller | Calls | Why |
|---|---|---|
| `KnifeGameController` | `RotatingTarget` | raycast for aiming, `FindCell`, `IsCellCovered`, `ShowAimPreview`, `ResetTarget`, `Stop`, `SpeedScale`, colours |
| `KnifeGameController` | `KnifeProjectile` | `Initialize` at launch; tracks it as `activeProjectile` |
| `KnifeGameController` | `CameraFraming` | `ShowTitle`, `ShowReport`, `ShakeOffset` |
| `KnifeGameController` | `LanternBackdrop` | `SetLevel` |
| `KnifeProjectile` | `RotatingTarget` | `OwnsCollider`, `ToLocalSurfaceDirection`, `FindCell`, `IsCellCovered`, `TryAttachKnife`, `ColliderCenter`, `ProjectedColliderExtent` |
| `KnifeProjectile` | `KnifeGameController` | `State` (to freeze), `RegisterHit`, `RegisterCollision`, `RegisterMiss` |
| `KnifeProjectile` | `KnifeDefinition` | `TipPosition`, `collisionRadius`, `LocalTipForward`, `surfaceFootprintDegrees` |
| `RotatingTarget` | `SphereCoverageDefinition` | `CellCount`, `GetCellNormal`, `FindNearestCell`, `GetCellPolygon`, `EnsureDefaultLayout` |
| `RotatingTarget` | `KnifeDefinition` | `PlaceTipAtSurface` when a sword is attached |
| `LanternWardSetup` (editor) | all of the above | creates and wires every object |

Nothing calls *up* into `KnifeGameController` except `KnifeProjectile` (the three outcome callbacks) and
the eight buttons.

### 6.3 One frame, step by step

| When | What runs | What it does |
|---|---|---|
| Every physics step (0.02 s) | `RotatingTarget.FixedUpdate` | Picks new spin targets on a timer, eases the speed toward them, applies the rotation through `Rigidbody.MoveRotation`. |
| `Update` | `KnifeGameController.Update` | Cools the impact light, handles Esc / P, reads the input for a new throw, updates the aim reticle. |
| `Update` | `KnifeProjectile.Update` | Moves the sword in flight and sweeps for the warden. |
| `Update` | `LanternBackdrop.Update` | Eases the lantern level and applies the flicker. |
| Coroutines | pulses, toasts, fades, banner, shake | Advance on unscaled time. |
| `LateUpdate` | `CameraFraming.LateUpdate` | Places the camera after everything else has moved. |

The order of the three `Update` methods relative to each other is not fixed (no execution order is set),
and it does not need to be: none of them depends on another's result within the same frame.

### 6.4 Who creates what, and who destroys it

| Object | Created by | Destroyed by |
|---|---|---|
| Scene, prefabs, assets | `LanternWardSetup.CreateScene` (editor) | never by the game |
| Patch meshes and rims | `RotatingTarget.Awake` | meshes freed in `RotatingTarget.OnDestroy`; objects go with the warden |
| A thrown sword | `TryThrowAlongRay` | itself on a collision or miss; `ResetGame` / `SwapWard` if still in flight; the warden's reset if it had stuck |
| Warden 2 and 3 | `SwapWard` | the next `SwapWard` (together with their swords) |
| Impact / victory particles | `PlayImpact` / `PlayVictory` | themselves when finished; `ClearVictory` on reset |
| Sword pips | `RebuildPips` | `RebuildPips` before recreating them |
| Audio clips | `Awake` | `OnDestroy` |

---

## 7. Deep dives

Every code file in the project starts with a header block that states its purpose, how it works and who
uses it, and every method has a note. The sections below take the important mechanisms one at a time.

### 7.1 The game state machine

`KnifeGameController` holds one value, `State`, and every method checks it before doing anything.

```csharp
public enum RunState { Menu, Playing, Won, Lost, Paused }
```

```mermaid
stateDiagram-v2
    [*] --> Menu : Start shows the title screen
    Menu --> Playing : BeginCampaign, the BEGIN button
    Playing --> Paused : PauseGame, pause button or Esc or P or app sent to background
    Paused --> Playing : ResumeGame
    Paused --> Playing : RestartWard after a fade
    Playing --> Won : all 12 patches claimed
    Playing --> Lost : BAD CUT, STEEL COLLISION or OUT OF THROWS
    Lost --> Playing : TRY THIS WARD AGAIN after a fade
    Won --> Playing : main button after a fade, next ward or ward 1 again after the last warden
    Won --> Menu : BACK TO TITLE after a fade, hidden after the last warden
    Lost --> Menu : BACK TO TITLE after a fade
    Paused --> Menu : QUIT TO TITLE after a fade
```

Only five methods are allowed to change `State`:

| Method | From | To | What else it does |
|---|---|---|---|
| `ResetGame()` | any | **Playing** | Time runs again, feedback stopped, warden reset, swords refilled, HUD refreshed, Play HUD shown. |
| `ShowMenu()` | any | **Menu** | Puts warden 1 on stage with a slow turn, camera to the title pose, title screen shown. |
| `PauseGame()` | Playing | **Paused** | `Time.timeScale = 0`: the warden and the sword in flight freeze. |
| `ResumeGame()` | Paused | **Playing** | `Time.timeScale = 1`. |
| `EndGame(result, ...)` | Playing | **Won / Lost** | Stops the warden, fills the report card, plays the end feedback. |

```csharp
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
```

Because pausing sets the time scale to zero, every UI animation in the game runs on
`Time.unscaledDeltaTime`. Otherwise nothing would move on the pause menu.

### 7.2 A throw, end to end

**Input.** `Update` reads the Input System in a fixed order: a touch press, then the left mouse button,
then Space or Enter (aimed at the centre of the screen). A press that lands on a UI button is ignored
(`EventSystem.IsPointerOverGameObject`), so tapping the pause button never throws a sword. Nothing
happens at all unless the state is `Playing` and no sword is already in the air.

**Launch.** Every throw goes through one method, `TryThrowAlongRay`:

```csharp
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
```

Three things to notice:

- A tap that misses the warden is refused **for free**: no sword is spent.
- Aiming at a claimed patch does **not** refuse the throw. The toast "CLAIMED PATCH" warns the player,
  but the sword flies and the mistake is punished by the rules, not by a dead button.
- The sword is paid for **at launch**, not when it lands.

**Flight.** From here the sword is on its own. `KnifeProjectile.Update` runs this every frame:

```csharp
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
```

The sweep starts at the sword's **tip** with a sphere of radius 0.035, and it only counts if the first
thing it touches belongs to the warden. Scenery is flown through, and two swords can never block each
other.

```mermaid
flowchart TD
    A["Sword in flight, one Update per frame"] --> B{"Game state is Playing?"}
    B -- no --> Z["Freeze, do nothing"]
    B -- yes --> C["SphereCast from the tip along the flight<br/>for this frame's distance"]
    C --> D{"Touched a collider owned by the warden?"}
    D -- no --> E["Move forward, roll about the long axis"]
    E --> F{"Travelled past the maximum distance?"}
    F -- no --> A
    F -- yes --> G["RegisterMiss, destroy the sword"]
    D -- yes --> H["Map the hit point to a local normal,<br/>find its patch"]
    H --> I{"TryAttachKnife<br/>patch open AND far enough from other swords?"}
    I -- yes --> J["Sword seated and parented to the warden"]
    J --> K["RegisterHit with cell, point and normal"]
    I -- no --> L["RegisterCollision, destroy the sword"]
```

The whole exchange between the objects:

```mermaid
sequenceDiagram
    participant U as Player
    participant C as KnifeGameController
    participant P as KnifeProjectile
    participant T as RotatingTarget

    U ->> C : tap, click, Space or Enter
    C ->> C : TryThrowAlongRay, raycast at the warden
    alt the ray misses the warden
        C -->> U : toast AIM AT THE PUMPKIN, nothing is spent
    else the ray hits
        C ->> P : instantiate the sword prefab, Initialize
        C ->> C : ConsumeKnife, counters update
        C -->> U : whoosh sound, toast SWORD AWAY or CLAIMED PATCH
        loop every frame until contact
            P ->> T : SphereCast from the tip
        end
        alt open patch and far from other swords
            T ->> T : seat the sword, parent it to the warden
            P ->> C : RegisterHit
            C ->> T : MarkCellCovered
            C -->> U : impact burst, hit sound, shake, PATCH CLAIMED
        else claimed patch or too close to a sword
            P ->> C : RegisterCollision
            C -->> U : BAD CUT or STEEL COLLISION, red flash
        end
    end
```

**The outcome.** `RegisterHit` claims the patch and checks the two end conditions:

```csharp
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
```

The losing rule in one line: **the run ends the moment there are more open patches than swords left.**
With 12 patches and 15 swords that gives three spare swords per ward.

### 7.3 Coverage: the twelve patches

The warden is divided by a `SphereCoverageDefinition`. It stores twelve unit vectors, the **cell
normals**, which are the centres of the patches. The default layout is the twelve vertices of an
icosahedron:

```csharp
public static Vector3[] CreateDefaultCellNormals()
{
    float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
    Vector3[] vertices =
    {
        new Vector3(-1f, t, 0f), new Vector3(1f, t, 0f),
        new Vector3(-1f, -t, 0f), new Vector3(1f, -t, 0f),
        new Vector3(0f, -1f, t), new Vector3(0f, 1f, t),
        new Vector3(0f, -1f, -t), new Vector3(0f, 1f, -t),
        new Vector3(t, 0f, -1f), new Vector3(t, 0f, 1f),
        new Vector3(-t, 0f, -1f), new Vector3(-t, 0f, 1f)
    };

    for (int i = 0; i < vertices.Length; i++)
        vertices[i].Normalize();
    return vertices;
}
```

A patch is the set of all surface directions that are closer to its normal than to any other. That is a
spherical Voronoi diagram, and with these twelve centres the patches are twelve equal pentagons.

| Cell | Normal (x, y, z) | Cell | Normal (x, y, z) |
|---|---|---|---|
| 0 | (-0.526, 0.851, 0) | 6 | (0, -0.526, -0.851) |
| 1 | (0.526, 0.851, 0) | 7 | (0, 0.526, -0.851) |
| 2 | (-0.526, -0.851, 0) | 8 | (0.851, 0, -0.526) |
| 3 | (0.526, -0.851, 0) | 9 | (0.851, 0, 0.526) |
| 4 | (0, -0.526, 0.851) | 10 | (-0.851, 0, -0.526) |
| 5 | (0, 0.526, 0.851) | 11 | (-0.851, 0, 0.526) |

**Which patch is this?** "Closer" for unit vectors means "larger dot product", so the lookup is a loop
over twelve numbers:

```csharp
localDirection.Normalize();
int bestIndex = 0;
float bestDot = float.NegativeInfinity;
for (int i = 0; i < cellNormals.Length; i++)
{
    float dot = Vector3.Dot(localDirection, cellNormals[i]);
    if (dot > bestDot)
    {
        bestDot = dot;
        bestIndex = i;
    }
}
```

```mermaid
flowchart LR
    H["Physics hit point, world space"] --> L["ToLocalSurfaceDirection<br/>direction from the centre,<br/>in the local space of the warden"]
    L --> N["FindNearestCell<br/>the normal with the largest dot product"]
    N --> C["Patch index, 0 to 11"]
    C --> Q{"IsCellCovered?"}
    Q -- yes --> X["BAD CUT"]
    Q -- no --> S["IsBlocked<br/>angle to every sword already in the rind"]
```

**The shape of a patch.** `GetCellPolygon` finds the corners of a patch. A corner lies where three
patches meet, which is on the line where two boundary planes cross. For every pair of other normals the
code intersects the two planes (`cross(center - a, center - b)`) and keeps the resulting direction only
if it really belongs to this patch:

```csharp
void AddIfVoronoiCorner(Vector3 candidate, int cellIndex, List<Vector3> corners)
{
    float centerDot = Vector3.Dot(candidate, cellNormals[cellIndex]);
    for (int i = 0; i < cellNormals.Length; i++)
    {
        if (i != cellIndex && Vector3.Dot(candidate, cellNormals[i]) > centerDot + 0.0001f)
            return;
    }
    // ...then skip duplicates (dot > 0.9999 with a corner already kept) and add it
```

The corners are then sorted by angle around the patch centre, so they come out as an ordered polygon.
`RotatingTarget` uses that polygon to build the patch's fill mesh and rim (section 7.6).

### 7.4 The warden's spin

The warden turns on all three axes at once. Each axis has its own signed speed, chosen at random between
a floor and a maximum, and every one to two and a half seconds a new set of speeds is chosen. The current
speeds move toward the new ones at a limited acceleration, so direction changes are sudden but never
instant.

```csharp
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
```

| Setting (on each warden prefab) | Value |
|---|---|
| Maximum speed per axis (x, y, z) | 38, 57, 44 degrees per second |
| Minimum speed per axis | 9, 13, 8 degrees per second (it never stalls) |
| Acceleration | 105 degrees per second squared |
| New target speeds every | 1.0 to 2.5 seconds |
| `SpeedScale` during a run / on the title screen | 1.0 / 0.22 |

The rotation goes through `Rigidbody.MoveRotation` because the body is kinematic: that keeps
interpolation and continuous collision detection correct, which is what lets a fast-turning surface still
be hit reliably by the sword's sweep.

### 7.5 Where a sword may land

Two rules decide whether a touching sword sticks or ends the run: the patch must be open, and the sword
must be far enough from every sword already in the rind.

```csharp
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
```

The required gap is the larger of the fixed minimum (7.5 degrees) and **half the sum of the two blades'
widths**. With the game's sword footprint of 9.5 degrees, two swords must be at least 9.5 degrees apart:
about 0.11 m on the surface.

```mermaid
flowchart TD
    S["Sword touches the warden"] --> P{"Patch already claimed?"}
    P -- yes --> R["Refused, the run ends with BAD CUT"]
    P -- no --> Q["Required gap to each sword in the rind,<br/>the larger of 7.5 degrees<br/>and half the sum of both blade widths"]
    Q --> T{"Any sword closer than its required gap?"}
    T -- yes --> U["Refused, the run ends with STEEL COLLISION"]
    T -- no --> OK["Accepted<br/>PlaceTipAtSurface seats the point 0.06 into the rind<br/>the sword is parented to the warden<br/>its local normal is remembered"]
```

`TryAttachKnife` applies those rules and, on success, seats the sword:

```csharp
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
```

`SetParent(transform, true)` keeps the sword's world pose and makes it a child of the warden, so from now
on it turns with the warden without any further code.

### 7.6 The warden's patches: fills, rims and the reticle

All of the patch artwork is generated when the warden wakes up. There is no modelled overlay and no
texture: `RotatingTarget.Awake` builds twelve meshes, twelve line rings and one reticle.

**Why it follows the real surface.** Every direction on the patch is turned into a point by casting a ray
from outside toward the warden's centre:

```csharp
Vector3 SurfacePoint(Vector3 direction, float lift)
{
    if (TryProjectDirection(direction, out Vector3 surfacePoint, out Vector3 surfaceNormal))
        return transform.InverseTransformPoint(surfacePoint + surfaceNormal * lift);
    return direction.normalized * (localSurfaceRadius + lift);
}
```

The hit gives the real surface point and its normal, so the fill hugs the carved, bumpy pumpkin instead
of floating as a perfect sphere. The point is then stored in the warden's **local** space, which is why
the patches rotate with the warden for free.

**The fill of one patch.** A pentagon has five corners, so it is split into five triangular wedges
(centre, corner, corner). Each wedge becomes a small triangular lattice with 5 rows, and every lattice
point is found with two spherical interpolations before being projected onto the surface:

```csharp
const int subdivisions = 5;
Vector3 center = coverageDefinition.GetCellNormal(index);
// ...for every wedge: cornerA and cornerB are the wedge's two corners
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
// ...then the lattice points are joined into triangles
```

That is 105 points and 125 triangles per patch, about 1,500 triangles for all twelve.

**The rim of one patch.** A closed `LineRenderer` that follows the patch's polygon. Each of the five
edges is subdivided into six curved steps, and every step is projected onto the surface and lifted a
little more than the fill, so the rim reads as a line of light lying on the rind.

**One material, many colours.** All fills, rims and the reticle share one material, `Rind Ink.mat`. Each
renderer gets its own colour through a `MaterialPropertyBlock`:

```csharp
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
```

```mermaid
flowchart LR
    M["Rind Ink.mat<br/>one URP Unlit material"] --> C1["Coverage Cell 01 to 12<br/>MeshRenderer with a MaterialPropertyBlock"]
    M --> R1["Coverage Ring 01 to 12<br/>LineRenderer with a MaterialPropertyBlock"]
    M --> A["Aim Reticle<br/>LineRenderer with a MaterialPropertyBlock"]
    S["SetCellVisual<br/>index, covered, glowBoost"] -.-> C1
    S -.-> R1
    P["ShowAimPreview"] -.-> A
```

| Element | Open patch | Claimed patch |
|---|---|---|
| Fill colour | `openCellColor`: a faint ember tint (alpha 0.07) | `coveredCellColor`: near-black char |
| Rim colour | `openPatchGlow` from the level asset (orange, coral or gold) | `claimedPatchGlow` from the level asset, an HDR value of 2.2 |
| Extra | | `PulseCell`: for 0.34 s the fill swells to 105% and the rim starts at 4.5x its brightness |

The rim colours are **HDR**: their red channel is above 1.0. They are sent straight to the shader, and
anything brighter than white is what the bloom post-effect turns into a glow.

**The reticle.** A ring of 40 points, radius 0.07, hidden until the pointer is over the warden. It is a
child of the warden but is repositioned every frame while visible, so it stays under the finger even while
the warden turns. Bone on an open patch, red on a claimed one.

### 7.7 The HUD

The controller is the only writer of HUD text. It writes through three places: `RefreshHud` (the
counters, tally and pips), `UpdateCampaignHud` (the header and the route) and `EndGame` (the report card).

```csharp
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
    // ...then the three seals: bone for a completed ward, ember for the current one, dim for a future one
```

| HUD element | Written by | Shows |
|---|---|---|
| `Warden Name`, `Steel Name`, `Ward Index` | `UpdateCampaignHud` | The ward's names and "WARD 01 / 03". |
| `Route Ink`, `Ward Seal 1..3` | `UpdateCampaignHud` | Fill = completed wards / 2: empty in ward 1, half in ward 2, full in ward 3. |
| `Patches Counter` | `RefreshHud` | "00 / 12". |
| `Patch Tally 01..12` | `RefreshHud` | One segment lights per claimed patch. |
| `Throws Counter`, sword pips | `RefreshHud`, `RebuildPips` | Swords left; spent pips are dimmed, not removed. |
| `Action Toast` | `ShowToast` | "PATCH CLAIMED", "SWORD AWAY", "CLAIMED PATCH", "MISSED / TRY AGAIN", "AIM AT THE PUMPKIN". |
| `Aim Status` | `UpdateAimPreview` | "OPEN PATCH / READY TO CUT", "CLAIMED PATCH / A HIT ENDS THE RUN", "FIND AN OPEN PATCH", "TAP AN OPEN PATCH". |
| `Throw Hint` | `ResetGame`, `DismissHint` | "TAP TO THROW"; fades after the first throw. |
| `Intro Kicker`, `Intro Title` | `IntroBannerRoutine` | "WARD 02 / 03" and the warden's name. |
| `Title Record 1..3` | `RefreshTitleRecords` | "SEALED IN 12" or "UNSEALED". |
| `End Title`, `End Subtitle`, `Report Kicker`, `End Stats`, `Report Seal 1..3`, button labels | `EndGame` | The cutting report. |

**The report card.** `EndGame` is the only way a run ends. It fills the report from the outcome:

| Outcome | Headline | Subtitle |
|---|---|---|
| All patches claimed, wards remain | HEAD SEALED | "Next warden: <name>." |
| All patches claimed, last ward | THE WARD IS LIT | "All three wardens are down. The lantern holds." |
| Hit a claimed patch | BAD CUT | "That patch was already claimed. One repeat hit ends the run." |
| Hit a sword | STEEL COLLISION | "Your sword struck steel already on the pumpkin." |
| Not enough swords | OUT OF THROWS | "More open patches than throws left." |

On a win the rank is `Clamp(RemainingKnives, 1, 3)` seals, so a perfect 12-throw run earns all three. The
report waits 0.9 seconds (0.55 on a loss) before it fades in, so the last hit is seen first.

The report's main button is always wired to `HandleEndAction`: after a loss it restarts the same ward,
after a win it goes to the next ward, and after the **last** warden it starts the campaign again at ward 1.
On that last report the button is labelled "RETURN TO TITLE" and the secondary "BACK TO TITLE" button is
hidden, so the label and the behaviour disagree there (see section 10).

### 7.8 The camera

`CameraFraming` is the only thing that moves the camera. It blends between three poses and fits the lens
to the screen.

```csharp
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
```

- **Pose.** Start from the gameplay pose, blend toward the title pose, then toward the report pose. The two
  blend values chase the flags set by `ShowTitle` and `ShowReport` at 3 units per second.
- **Lens fit.** Phones have different aspect ratios. The vertical field of view is never allowed to give a
  horizontal field of view narrower than 19.5 degrees, so on a narrow screen it widens and the warden
  keeps clear of the side edges.
- **Size check.** In the gameplay pose the camera is 5.4 m from the warden with a 33.5 degree lens: the
  view is about 3.25 m tall and 1.83 m wide at that distance. The warden is 1.3 m wide, so it fills about
  70% of a 9:16 screen's width.

### 7.9 The lantern

The lantern is the game's progress bar in disguise. As patches are claimed, the halo behind the warden,
the pool of light under it and the point light in front of it brighten together, with a candle flicker.

```csharp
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
```

```mermaid
flowchart LR
    A["A patch is claimed"] --> B["CoverageLevel<br/>covered divided by 12, raised to the power 1.6"]
    B --> C["SetLevel records the target"]
    C --> D["Update eases the shown level<br/>2.2 units per second"]
    D --> E["Flicker from two noise samples<br/>plus or minus 24 percent"]
    E --> F1["Ward Glow colour"]
    E --> F2["Ground Pool colour"]
    E --> F3["Wick Light intensity"]
```

The power of 1.6 is deliberate: the lantern stays dark through the first cuts and flares over the last
ones (1 patch: 0.02, 6 patches: 0.33, 11 patches: 0.87, 12: 1.0). On the title screen the level is fixed
at 0.6; on a win it jumps to 1.0.

### 7.10 Screen transitions

Every change of screen goes through a fade to black, so nothing pops. One coroutine handle,
`transitionRoutine`, makes sure a second tap supersedes the first instead of racing it.

```csharp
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
```

```mermaid
sequenceDiagram
    participant U as Player
    participant C as KnifeGameController
    participant V as Fade Veil
    participant W as Warden on stage
    participant H as HUD

    U ->> C : FACE THE NEXT WARDEN on the report
    C ->> V : fade to black, 0.26 s
    C ->> H : hide the report and the pause menu
    C ->> W : SwapWard, destroy the old warden, instantiate the next one
    C ->> C : ResetGame
    C ->> H : show the intro banner
    C ->> V : fade back in, 0.5 s
```

`SwapWard` does the exchange: it instantiates the next warden's prefab at the same position and the
standard start rotation (8, 16, -4), adopts it as `target`, switches `knifePrefab` to that ward's sword,
names the object "Ward NN - Name", and destroys the previous warden, whose stuck swords go with it.

Going back to the title is the same idea in one fewer step: fade out, then `ShowMenu`, which fades back
in on its own.

### 7.11 Feedback: what happens when

| Event | Sound | Particles and light | Camera | On screen |
|---|---|---|---|---|
| Sword launched | throw whoosh | the sword's trail | | Toast "SWORD AWAY" or "CLAIMED PATCH"; throw counter and one pip go down |
| Tap missed the warden | reject ping | | | Toast "AIM AT THE PUMPKIN" |
| Patch claimed | rind hit | `ImpactBurst` in ember, impact flash light | shake 0.022 for 0.08 s | Toast "PATCH CLAIMED"; counters pop; a tally segment lights; the lantern grows |
| Sword flew past | reject ping | | | Toast "MISSED / TRY AGAIN" |
| BAD CUT | bad-cut ring | burst in burnt red, flash light | shake 0.06 for 0.2 s | Red damage flash, vibration on phones, report |
| STEEL COLLISION | steel clash | burst in pale gold, flash light | shake 0.06 for 0.2 s | Same as above |
| OUT OF THROWS | run-lost notes | | report pose | Red flash, vibration, report |
| Ward sealed | sealed arpeggio | `VictoryBurst`, lantern at full | shake 0.06 for 0.3 s, report pose | Report with rank seals, record saved |
| Any button | UI tap | | | |

The small building blocks behind the table:

- `ShowToast`: text pops from 92% to full scale, stays opaque until 72% of its duration, then fades.
- `Pulse` / `Pop`: a half-sine scale bump that always returns to unit scale.
- `ShakeCamera`: a random offset per frame, weakening to zero, always ending exactly at zero.
- `PlayImpact`: a particle burst turned to fire along the surface normal, plus the impact light, which
  `Update` fades back to zero.
- `FlashDamage`: a red veil that starts at half opacity and fades out along a squared curve.

### 7.12 Audio: everything is synthesised

There are no audio files in the project. `Awake` generates eight sound effects and one 16-second music
loop, sample by sample, and `OnDestroy` releases them.

| Clip | Length | Recipe |
|---|---|---|
| Sword Throw | 0.20 s | Airy whoosh: smoothed noise giving way to raw noise under a sine envelope. |
| Rind Hit | 0.26 s | A sine whose pitch falls from 670 Hz to 150 Hz (the "thock") plus a soft noise tick. |
| Steel Collision | 0.55 s | Four inharmonic ringing partials over a 230 Hz fundamental, like a bell. |
| Bad Cut | 0.50 s | A low ring plus a "rip" of pulsing smoothed noise. |
| Reject | 0.14 s | Two short pings, C4 and G4. |
| Ward Sealed | 1.20 s | Rising arpeggio A4, C#5, E5, A5 with a shimmer on top. |
| Run Lost | 1.00 s | Three falling notes, A3, F#3, D3, over a low thud. |
| UI Tap | 0.07 s | A tiny high ping. |
| Lantern Ward Loop | 16 s | A low drone, one chord every four seconds, 16 plucks and fire crackle. |

A recipe is a function of time that returns one number per sample. The renderer:

```csharp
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
```

Each sample gets white noise and the same noise passed through a simple low-pass filter (`soft`), so a
recipe can choose between sharp and soft texture. The random seed depends on the clip's name, so every
clip is different while each one sounds the same on every launch.

Two `AudioSource` components sit on the controller: one plays the one-shot effects, the other loops the
music (volume 0.6, paused with the game). The sound button mutes or unmutes both and stores the choice.

### 7.13 Records and preferences

| `PlayerPrefs` key | Type | Meaning |
|---|---|---|
| `LanternWard.Best.0`, `.1`, `.2` | int | Fewest throws each warden has been sealed in. 0 means never. |
| `LanternWard.Sound` | int (1 / 0) | Whether sound is on. |

A record is written on a win when it is the first seal of that warden or a better one. The title screen
shows it as "SEALED IN 12" under the warden's name.

### 7.14 The generator: how the scene is made

Nothing in the game is hand-placed. `Assets/Editor/LanternWardSetup.cs` builds everything from code
through the menu item **Tools > Lantern Ward > Rebuild Campaign Scene**.

```mermaid
flowchart TD
    M["Tools, Lantern Ward, Rebuild Campaign Scene"] --> F["1 Folders"]
    F --> R["2 Font and shaders found<br/>3 Coverage asset, textures, materials<br/>4 Pipeline assets, MSAA"]
    R --> B["5 Three wardens, three swords, three level assets"]
    B --> X["6 Texture size caps, 2048 for pumpkins and 1024 for swords"]
    X --> PA["7 ImpactBurst and VictoryBurst prefabs<br/>8 Volume profile"]
    PA --> SC["9 New empty scene"]
    SC --> S1["9a to 9e<br/>camera, lights, volume, lantern, ash"]
    S1 --> S2["9f to 9h<br/>first warden, throw point, impact light, HUD"]
    S2 --> S3["9i<br/>controller, audio sources, references, button hooks"]
    S3 --> SV["10 Event system, build settings, save scene and assets"]
    SV --> PS["11 Player settings and app icon"]
```

Each step is one method, and the file is organised in sections A to J (paths, entry point, assets,
materials, post-processing, scene objects, HUD, layout helpers, generated art, utilities).

Two things worth knowing about how it builds:

- **It reuses what it finds.** Materials, the coverage asset, the level assets and the volume profile are
  loaded from their paths and updated in place, so hand-tuned values on them survive a re-run.
- **It replaces the scene.** A re-run creates a new empty scene, so anything edited by hand inside
  `SampleScene` is lost. Tune values in the generator, or edit the scene and do not run it again.

The wardens are normalised so they all fill the same space: the kit model is scaled until its largest
half-extent is 0.65 and re-centred on the root.

### 7.15 Generated art: signed distance fields

The UI sprites, the glow textures and the app icon are drawn by code as well. A shape is described by a
function that returns, for each pixel, a number that is negative inside the shape and positive outside.
`WriteShape` rasterises such a function with 4 x 4 supersampling:

```csharp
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
```

The basic shapes are a rounded box, a circle, a diamond and an arc; taking the smallest of several
distances joins shapes together. That is how the sword pip (blade, guard, grip, pommel), the speaker, the
pause bars, the route seal and the app icon are made. The generator rewrites these PNGs on every run.

### 7.16 The tests

`Assets/Tests/CoverageGameplayTests.cs` never loads the real scene. Each test builds a throwaway setup in
memory (a plain sphere as the warden, a camera, a launch point, a bare sword prefab and a controller with
no HUD) and drives it through the public API.

| Test | Checks that |
|---|---|
| `DefaultLayoutHasTwelveDistinctPentagonalCells` | The layout has 12 cells; each normal's nearest cell is itself; each cell has 5 corners. |
| `CoverageCellCanOnlyBeMarkedOnceAndResetClearsIt` | A patch can be claimed once; reset clears it. |
| `KnifeSurfaceFootprintBlocksAnOverlappingPlacement` | A sword's footprint makes its own spot blocked afterwards. |
| `GameWinsOnlyAfterEveryCellIsCovered` | Eleven hits keep playing; the twelfth wins. |
| `FourMissesExhaustTheCoverageReserveAndRestartRestoresTheRun` | The fourth miss loses the run; reset restores everything. |
| `RestartAfterWinningClearsAllCoverageAndAmmo` | Restarting after a win gives a clean run. |
| `PhysicalCollisionEndsTheRunAndCanBeRestarted` | A clash loses the run; restart recovers. |
| `ThrowingIntoAnOccupiedRegionLaunchesThenImmediatelyLoses` | A real throw at a claimed patch is accepted, then ends the run with "BAD CUT". |

They run in Unity's Test Runner (Window > General > Test Runner > PlayMode tab).


---

## 8. Timing reference

All durations in one place, so the feel of the game can be read at a glance.

| What | Duration |
|---|---|
| Sword acceleration from launch speed to full speed | 0.12 s |
| Sword flight (about 2.4 m) | roughly 0.15 s |
| Sword trail | 0.22 s |
| Impact burst | 0.42 s |
| Victory burst | 1.4 s |
| Patch pulse when claimed (fill swell, rim flare) | 0.34 s |
| Toast: patch claimed / sword away / everything else | 0.45 s / 0.5 s / 0.7 s |
| Camera shake: hit / collision / win | 0.08 s / 0.2 s / 0.3 s |
| Damage flash | 0.6 s |
| Camera move between poses | 3 blend units per second (about a third of a second) |
| Fade to black before a screen change | 0.26 s |
| Fade back in after a ward change / after returning to the title | 0.5 s / 0.8 s |
| Pause before the report appears: win / loss | 0.9 s / 0.55 s, then a 0.3 s fade |
| Intro banner: fade in / hold / fade out | 0.28 s / 0.95 s / 0.4 s |
| Throw hint fade after the first throw | 0.6 s |
| Impact light cooling down | fades at 5x its peak per second (about 0.2 s) |
| Button press tint | 0.08 s |
| Warden picks new spin speeds every | 1.0 to 2.5 s |
| Music loop | 16 s |

---

## 9. Tuning cheat sheet

Where to change a value if the game needs to feel different. Changing the generator only takes effect
after re-running it (which replaces the scene); changing a prefab or an asset takes effect immediately.

| I want to change... | Edit | Where |
|---|---|---|
| Number of swords per ward | `knifeInventory` | Each `Assets/Data/BossLevels/*.asset` |
| Speed of the sword | `speed`, `launchSpeed`, `accelerationTime` | Each sword prefab, or `CreateSwordPrefab` in the generator |
| How fast the warden spins | `rotationDegreesPerSecond`, `minimumRotationDegreesPerSecond` | Each warden prefab, or `CreateBossPrefab` |
| How often the spin changes | `minimumChangeInterval`, `maximumChangeInterval` | Same |
| How close swords may land together | `minimumKnifeSeparationDegrees` (warden), `surfaceFootprintDegrees` (sword) | The prefabs, or the generator |
| The number or shape of the patches | `cellNormals` | `DefaultSphereCoverage.asset`, or `CreateDefaultCellNormals` |
| Ember colour of each warden's patches | `openPatchGlow`, `claimedPatchGlow` | Each `Assets/Data/BossLevels/*.asset` |
| Char and tint of the patch fills | `openCellColor`, `coveredCellColor` | Each warden prefab (`RotatingTarget`) |
| How strong the bloom and the vignette are | Bloom, Vignette, ColorAdjustments | `Assets/Settings/LanternWardProfile.asset`, or `GetOrCreateVolumeProfile` |
| Camera framing | The pose fields and FOV | **Main Camera** in the scene, or `CameraFraming.cs` defaults |
| Lantern brightness and flicker | `litGlow`, `litLight`, `flickerAmount`, `responseSpeed` | **Lantern Backdrop** in the scene |
| Every colour and font size of the HUD | `BuildPlayHud`, `BuildTitleScreen`, `BuildReport`, `BuildPause`, and the palette at the top | The generator (the HUD is rebuilt with the scene) |
| Difficulty of the loss rules | `RegisterHit`, `RegisterMiss`, `IsBlocked` | `KnifeGameController.cs`, `RotatingTarget.cs` |
| Sound volumes | The volume arguments of `PlayClip`, `musicSource.volume` | `KnifeGameController.cs` |
| Product name, orientation, window size, bundle id, icon | `ApplyDemoSettings` | The generator, or `ProjectSettings` |

---

## 10. Known state and notes

Things that are good to know before changing the project. Nothing here is broken in the sense of stopping
the game; they are facts about how it is right now.

### The generator replaces the scene

`Tools > Lantern Ward > Rebuild Campaign Scene` creates a new scene from scratch. Anything edited by hand
in `SampleScene` is lost. Materials, the coverage asset, the level assets and the volume profile are
reused and updated in place, so edits on those survive.

### The final report's button says one thing and does another

After the third warden is sealed, the cutting report shows one button labelled **RETURN TO TITLE**, and
the secondary "BACK TO TITLE" button is hidden. But the main button is wired to `HandleEndAction`, which
goes to the next ward or, after the last one, starts again at ward 1. So the label promises the title
screen while the button restarts the campaign. To reach the title from there, the player pauses and
chooses "QUIT TO TITLE". The comments in `KnifeGameController.cs` (on `EndGame` and `HandleEndAction`)
point this out. It was left as it is on purpose, to keep the code unchanged.

### Two material details

- **`Rind Ink.mat`** (the patch overlays) is on the URP **Unlit** shader. The generator switches on an
  `_EMISSION` keyword on it, but Unlit has no emission, so the keyword does nothing (Unity files it under
  invalid keywords). The glow of the patches comes from HDR `_BaseColor` values written through
  MaterialPropertyBlocks.
- **`Lantern Rind.mat`** (the wardens) is on URP **Lit**. Its emissive map and orange emission colour are
  set, but the saved material does not currently carry the `_EMISSION` keyword, so the carved face does
  not glow from inside. The generator enables the keyword when it finds the kit's emissive texture;
  ticking **Emission** on the material in the Inspector, or re-running the generator, turns it on.

### Unused leftovers

None of these are referenced by the scene, the level assets or the code. They can be deleted safely.

| Path | What it was |
|---|---|
| `Assets/Prefabs/Knife.prefab`, `SphereTarget.prefab` | The prototype's sword and target. |
| `Assets/Prefabs/Weapons/Ward01_BloodOath.prefab` | An earlier sword. |
| `Assets/KnifeHitMaterials/Blade.mat`, `Handle.mat`, `Coverage Cells.mat`, `Sphere.mat`, `Trail.mat` | The prototype's materials. |
| `Assets/KnifeHitMaterials/UI_RoundedPanel.png`, `UI_SoftGlow.png` | The prototype's UI sprites. |
| `Assets/Screenshots/` | 20 preview captures from earlier iterations (2026-11-19 and 2026-11-26). |
| `Assets/TutorialInfo/`, `Assets/Readme.asset` | The Unity template's readme. |
| `Builds/Windows/KnifeHit/`, `Builds/Windows/KnifeHit-Orbital/` | Older prototype builds. |

### Small facts

- The `RotatingTarget` on the warden prefabs stores default ember colours. The colours actually used
  come from the level assets and are copied onto the warden at run time (`ApplyWardColors`).
- `BossLevelDefinition.briefing` is stored with the data but not displayed; the HUD has its own fixed
  objective line.
- `SphereCoverageDefinition.knifeInventory` is only a fallback. The campaign uses
  `BossLevelDefinition.knifeInventory`. Both are 15.
- The company name in the project settings is still the template's `DefaultCompany`, and the version is
  `0.1.0`.
- The only font is TextMesh Pro's default `LiberationSans SDF`.
- The project folder is not a Git repository. A backup of the pre-demo state is in `Backups/`.
- The playable build is `Builds/Windows/LanternWard/Lantern Ward.exe`. It was built before the comments
  were added; comments do not change a build.

---

## 11. Glossary

| Term | Meaning |
|---|---|
| **Warden** | The pumpkin boss. One per ward. |
| **Ward** | One level of the campaign. Three in total, each with its own warden and sword. |
| **Patch** (cell) | One of the 12 regions of the warden's rind. Claimed by one sword each. |
| **Local normal** | A unit vector in the warden's own space: the direction from its centre out to a surface point. Identifies a place on the warden no matter how it is turned. |
| **Cell normal** | The stored centre direction of a patch. |
| **Claim** (cover) | Mark a patch as taken. |
| **Footprint** | The angular width of a sword's blade, used to keep swords apart. |
| **Rind Ink** | The one material used by all patch fills, rims and the reticle. |
| **Cutting report** | The end-of-run card (win or lose). |
| **Route** | The line with three seals that shows campaign progress. |
| **Lantern** | The halo, ground pool and wick light behind the warden, which brighten with progress. |
| **Pips** | The row of small sword icons showing the throws left. |
| **Toast** | The short line of text shown for each throw. |
| **Reticle** | The small ring drawn on the warden under the pointer. |
| **Generator** | `Assets/Editor/LanternWardSetup.cs`, which builds the whole game from code. |
| **MaterialPropertyBlock** | A per-renderer set of material values. Lets many renderers share one material but show different colours. |
| **HDR colour** | A colour with channels above 1.0. Bloom turns it into a glow. |
| **SDF** | Signed distance field: a function that is negative inside a shape and positive outside. Used to draw the UI sprites. |
| **CanvasGroup** | A uGUI component that shows or hides a whole subtree and blocks or allows clicks on it. |
