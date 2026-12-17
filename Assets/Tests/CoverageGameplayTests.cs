// =====================================================================================================
//  LANTERN WARD - CoverageGameplayTests.cs  (Play Mode tests: assembly KnifeHit.PlayModeTests)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    Eight checks that the rules of the game hold. They are run by Unity's Test Runner
//    (Window > General > Test Runner > PlayMode tab) and never load the real scene: each test builds a
//    tiny throwaway setup in memory, plays a few moves on it directly through the public API, and
//    asserts the outcome.
//
//  THE THROWAWAY SETUP ([UnitySetUp] SetUp)
//    - a plain sphere, scaled up, wearing RotatingTarget: the stand-in for a warden
//    - a SphereCoverageDefinition made in memory with the default 12-cell layout and 15 swords
//    - a camera at (0, 0, -7) and a launch point at (0, 0, -3)
//    - a bare sword prefab: an inactive GameObject with KnifeDefinition and KnifeProjectile
//    - a KnifeGameController wired to the above, with only the end title of the HUD (so that a test
//      can read the headline) and its audio muted
//    SetUp ends with "yield return null" so that Awake and Start have run before the first assertion.
//
//  THE EIGHT TESTS
//    1. DefaultLayoutHasTwelveDistinctPentagonalCells        the layout: 12 cells, each its own
//                                                                nearest cell, each a five-corner polygon
//    2. CoverageCellCanOnlyBeMarkedOnceAndResetClearsIt      a patch is claimed once; reset clears it
//    3. KnifeSurfaceFootprintBlocksAnOverlappingPlacement    a sword's footprint blocks its neighbours
//    4. GameWinsOnlyAfterEveryCellIsCovered                   the win condition
//    5. FourMissesExhaustTheCoverageReserveAndRestart...      running out of throws, and restarting
//    6. RestartAfterWinningClearsAllCoverageAndAmmo           restarting after a win
//    7. PhysicalCollisionEndsTheRunAndCanBeRestarted          a clash ends the run, and restarting
//    8. ThrowingIntoAnOccupiedRegionLaunchesThenImmediatelyLoses
//                                                              a real thrown sword into a claimed
//                                                              patch: accepted, then the run is lost
//
//  [Test] marks a plain test; [UnityTest] marks one that may wait for frames or seconds.
//  [UnityTearDown] TearDown destroys everything SetUp created.
// =====================================================================================================
using System.Collections;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

public sealed class CoverageGameplayTests
{
    // Fields: everything created in SetUp, kept so TearDown can destroy it again.
    GameObject targetObject;
    GameObject gameObject;
    GameObject cameraObject;
    GameObject launcherObject;
    GameObject knifePrefab;
    GameObject endTitleObject;
    SphereCoverageDefinition definition;
    RotatingTarget target;
    KnifeGameController game;

    // Builds the throwaway setup described in the file header. Runs before every test, so no test can
    // be affected by what another one did.
    [UnitySetUp]
    public IEnumerator SetUp()
    {
        definition = ScriptableObject.CreateInstance<SphereCoverageDefinition>();
        definition.SetCellNormals(SphereCoverageDefinition.CreateDefaultCellNormals());
        definition.SetKnifeInventory(15);

        targetObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        targetObject.transform.localScale = Vector3.one * 2f;
        target = targetObject.AddComponent<RotatingTarget>();
        SphereCoverageDefinition temporaryDefinition = target.coverageDefinition;
        target.coverageDefinition = definition;
        if (temporaryDefinition != null && temporaryDefinition != definition)
            Object.Destroy(temporaryDefinition);

        cameraObject = new GameObject("Test Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.transform.position = new Vector3(0f, 0f, -7f);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.fieldOfView = 38f;
        camera.pixelRect = new Rect(0f, 0f, 1000f, 1000f);

        launcherObject = new GameObject("Test Launcher");
        launcherObject.transform.position = new Vector3(0f, 0f, -3f);
        knifePrefab = new GameObject("Test Knife Prefab");
        knifePrefab.SetActive(false);
        knifePrefab.AddComponent<KnifeDefinition>();
        KnifeProjectile prefabProjectile = knifePrefab.AddComponent<KnifeProjectile>();
        prefabProjectile.speed = 25f;

        gameObject = new GameObject("Test Game Controller");
        game = gameObject.AddComponent<KnifeGameController>();
        game.target = target;
        game.gameplayCamera = camera;
        game.knifePrefab = knifePrefab;
        game.launchPoint = launcherObject.transform;
        endTitleObject = new GameObject("Test End Title", typeof(RectTransform), typeof(CanvasRenderer));
        TMP_Text title = endTitleObject.AddComponent<TextMeshProUGUI>();
        title.font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        game.endTitle = title;
        game.audioSource = gameObject.GetComponent<AudioSource>();
        if (game.audioSource != null)
            game.audioSource.mute = true;

        yield return null;
    }

    // Runs after every test: destroy every object created in SetUp, then wait a frame so the
    // destruction has actually happened before the next test starts.
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (gameObject != null)
            Object.Destroy(gameObject);
        if (targetObject != null)
            Object.Destroy(targetObject);
        if (cameraObject != null)
            Object.Destroy(cameraObject);
        if (launcherObject != null)
            Object.Destroy(launcherObject);
        if (knifePrefab != null)
            Object.Destroy(knifePrefab);
        if (endTitleObject != null)
            Object.Destroy(endTitleObject);
        if (definition != null)
            Object.Destroy(definition);
        yield return null;
    }

    // TEST 1. The default layout is the 12-patch sphere the game promises, and it is well formed: the
    // nearest cell to each cell normal is the cell itself (no two normals collide), and each cell has
    // a five-corner outline (a pentagon, as on a football).
    [Test]
    public void DefaultLayoutHasTwelveDistinctPentagonalCells()
    {
        Assert.AreEqual(12, definition.CellCount);
        for (int i = 0; i < definition.CellCount; i++)
        {
            Assert.AreEqual(i, definition.FindNearestCell(definition.GetCellNormal(i)));
            Assert.AreEqual(5, definition.GetCellPolygon(i).Length);
        }
    }

    // TEST 2. Claiming is final: the first claim of a patch returns true, the second returns false and
    // does not raise the count. ResetTarget brings everything back to zero.
    [Test]
    public void CoverageCellCanOnlyBeMarkedOnceAndResetClearsIt()
    {
        Assert.IsTrue(target.MarkCellCovered(3));
        Assert.IsFalse(target.MarkCellCovered(3));
        Assert.AreEqual(1, target.CoveredCount);

        target.ResetTarget();

        Assert.IsFalse(target.IsCellCovered(3));
        Assert.AreEqual(0, target.CoveredCount);
    }

    // TEST 3. The footprint rule. A sword attached on the +Z side of the sphere (its "forward") with an
    // 11 degree footprint is accepted and lands in the cell that faces that way; afterwards the very
    // same spot is reported as blocked (it is claimed AND inside the footprint), so a second sword
    // there would be refused as a steel collision. Reset clears it.
    [Test]
    public void KnifeSurfaceFootprintBlocksAnOverlappingPlacement()
    {
        GameObject knife = new GameObject("Test Knife");
        knife.AddComponent<KnifeDefinition>();
        Vector3 localNormal = Vector3.forward;
        Vector3 worldNormal = target.transform.TransformDirection(localNormal);
        Vector3 worldPoint = target.transform.TransformPoint(localNormal * target.localSurfaceRadius);

        Assert.IsTrue(target.TryAttachKnife(knife, localNormal, worldPoint, worldNormal, 11f, out int cell));
        Assert.AreEqual(target.FindCell(localNormal), cell);
        Assert.IsTrue(target.IsBlocked(localNormal, 11f));

        target.ResetTarget();
        Assert.AreEqual(0, target.CoveredCount);
    }

    // TEST 4. The win condition. Hits are reported directly (ConsumeKnife + RegisterHit, one per
    // cell): after eleven the run is still Playing, the twelfth makes it Won.
    [UnityTest]
    public IEnumerator GameWinsOnlyAfterEveryCellIsCovered()
    {
        for (int i = 0; i < target.CellCount - 1; i++)
        {
            Assert.IsTrue(game.ConsumeKnife());
            game.RegisterHit(i);
            Assert.AreEqual(KnifeGameController.RunState.Playing, game.State);
        }

        Assert.IsTrue(game.ConsumeKnife());
        game.RegisterHit(target.CellCount - 1);
        Assert.AreEqual(KnifeGameController.RunState.Won, game.State);
        yield return null;
    }

    // TEST 5. The "reserve" rule that ends a run on a miss: the run is lost as soon as there are more
    // open patches than throws left. With 12 patches and 15 swords only three misses can be absorbed;
    // the fourth leaves 11 throws for 12 patches and the state becomes Lost. ResetGame then gives back
    // a full run: Playing, 15 swords, 0 patches, and the warden spinning again.
    [UnityTest]
    public IEnumerator FourMissesExhaustTheCoverageReserveAndRestartRestoresTheRun()
    {
        for (int miss = 0; miss < 3; miss++)
        {
            Assert.IsTrue(game.ConsumeKnife());
            game.RegisterMiss();
            Assert.AreEqual(KnifeGameController.RunState.Playing, game.State);
        }

        Assert.IsTrue(game.ConsumeKnife());
        game.RegisterMiss();
        Assert.AreEqual(KnifeGameController.RunState.Lost, game.State);

        game.ResetGame();
        Assert.AreEqual(KnifeGameController.RunState.Playing, game.State);
        Assert.AreEqual(15, game.RemainingKnives);
        Assert.AreEqual(0, target.CoveredCount);
        Assert.IsTrue(target.IsSpinning);
        yield return null;
    }

    // TEST 6. Restarting after a WIN (not only after a loss): every patch is open again and the
    // swords are back to 15.
    [UnityTest]
    public IEnumerator RestartAfterWinningClearsAllCoverageAndAmmo()
    {
        for (int i = 0; i < target.CellCount; i++)
        {
            Assert.IsTrue(game.ConsumeKnife());
            game.RegisterHit(i);
        }
        Assert.AreEqual(KnifeGameController.RunState.Won, game.State);

        game.ResetGame();

        Assert.AreEqual(KnifeGameController.RunState.Playing, game.State);
        Assert.AreEqual(15, game.RemainingKnives);
        Assert.AreEqual(0, target.CoveredCount);
        for (int i = 0; i < target.CellCount; i++)
            Assert.IsFalse(target.IsCellCovered(i));
        yield return null;
    }

    // TEST 7. A reported clash (sword against a claimed patch or another sword) ends the run at once,
    // and ResetGame recovers from it too.
    [UnityTest]
    public IEnumerator PhysicalCollisionEndsTheRunAndCanBeRestarted()
    {
        game.RegisterCollision();
        Assert.AreEqual(KnifeGameController.RunState.Lost, game.State);

        game.ResetGame();

        Assert.AreEqual(KnifeGameController.RunState.Playing, game.State);
        Assert.IsTrue(target.IsSpinning);
        yield return null;
    }

    // TEST 8. The only test with a real throw. The warden is stopped so the aim cannot drift; the patch
    // dead ahead is claimed by hand; then TryThrowAlongRay is called with a ray through it. The throw
    // must be ACCEPTED (a claimed patch is not a reason to refuse the input; the player is punished by
    // the result, not by a dead button), so the sword count drops to 14 and the run is still Playing
    // on the same frame. A moment later the sword has reached the sphere and the run is Lost with the
    // headline "BAD CUT".
    [UnityTest]
    public IEnumerator ThrowingIntoAnOccupiedRegionLaunchesThenImmediatelyLoses()
    {
        game.ResetGame();
        target.Stop();
        Physics.SyncTransforms();
        Ray ray = new Ray(new Vector3(0f, 0f, -5f), Vector3.forward);
        Assert.IsTrue(target.TargetCollider.Raycast(ray, out RaycastHit aimedHit, 20f));
        int occupiedCell = target.FindCell(target.ToLocalSurfaceNormal(aimedHit.normal));
        Assert.IsTrue(target.MarkCellCovered(occupiedCell));
        Assert.IsTrue(game.TryThrowAlongRay(ray), "Occupied regions must still accept the throw input.");
        Assert.AreEqual(14, game.RemainingKnives);
        Assert.AreEqual(KnifeGameController.RunState.Playing, game.State);

        yield return new WaitForSeconds(0.4f);

        Assert.AreEqual(KnifeGameController.RunState.Lost, game.State);
        Assert.AreEqual("BAD CUT", game.endTitle.text);
    }
}
