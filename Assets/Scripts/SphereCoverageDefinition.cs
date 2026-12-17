// =====================================================================================================
//  LANTERN WARD - SphereCoverageDefinition.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    A ScriptableObject that divides the warden into claimable "patches" (cells) and stores how many
//    swords a run gives the player. It is pure data plus small geometric queries: it renders nothing
//    and moves nothing. One shared instance serves all three wardens
//    (Assets/Data/DefaultSphereCoverage.asset).
//
//  HOW IT WORKS
//    - cellNormals: unit vectors in the warden's LOCAL space, one per patch. The default layout is the
//      twelve vertices of an icosahedron, which yields twelve equal pentagonal patches.
//    - FindNearestCell(localDirection): the patch a direction points at is the normal with the highest
//      dot product. Every hit on the surface is mapped to a patch this way.
//    - GetCellPolygon(index): the ordered corners of the patch's spherical Voronoi region. Each corner
//      lies where three patches meet: it is found by intersecting the planes through pairs of normals
//      and keeping only the point that is closer to this cell's normal than to any other.
//    - CreateDefaultCellNormals(): the icosahedron math. Static, so the editor builder and the tests
//      can use it without an instance.
//    - EnsureDefaultLayout(): a guard that lazily restores the 12-cell layout if the array is empty.
//    - knifeInventory: swords per run. Kept here as a fallback for scenes that have no
//      BossLevelDefinition; the campaign uses the inventory stored on each level asset.
//
//  WHO USES IT
//    RotatingTarget (builds one fill mesh + one rim per cell, classifies hits),
//    KnifeGameController (CellCount, KnifeInventory fallback), Assets/Editor/LanternWardSetup.cs
//    (creates the asset), Assets/Tests/CoverageGameplayTests.cs (layout tests).
// =====================================================================================================
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "SphereCoverageDefinition", menuName = "Knife Hit/Sphere Coverage Definition")]
public sealed class SphereCoverageDefinition : ScriptableObject
{
    // ---- Data (serialized on the asset) -------------------------------------------------------------------
    [SerializeField, Min(1)] int knifeInventory = 15;
    [SerializeField] Vector3[] cellNormals = new Vector3[0];

    // ---- Public state and setters (the editor builder and tests fill the asset through these) ---------------

    public int KnifeInventory => Mathf.Max(1, knifeInventory);
    public int CellCount
    {
        get
        {
            EnsureDefaultLayout();
            return cellNormals.Length;
        }
    }

    public void SetKnifeInventory(int value) => knifeInventory = Mathf.Max(1, value);

    public void SetCellNormals(Vector3[] normals)
    {
        if (normals == null || normals.Length == 0)
        {
            cellNormals = CreateDefaultCellNormals();
            return;
        }

        cellNormals = new Vector3[normals.Length];
        for (int i = 0; i < normals.Length; i++)
            cellNormals[i] = normals[i].sqrMagnitude > 0.0001f ? normals[i].normalized : Vector3.up;
    }

    // ---- Queries: which cell does a direction belong to, and what shape is a cell ------------------------

    // Out-of-range indices are clamped, so a bad index can never throw.
    public Vector3 GetCellNormal(int index)
    {
        EnsureDefaultLayout();
        return cellNormals[Mathf.Clamp(index, 0, cellNormals.Length - 1)];
    }

    // 'localDirection' must already be in the warden's local space (RotatingTarget converts the world
    // hit point first). Returns 0 for a zero vector so the caller always gets a valid cell.
    public int FindNearestCell(Vector3 localDirection)
    {
        EnsureDefaultLayout();
        if (localDirection.sqrMagnitude < 0.0001f)
            return 0;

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

        return bestIndex;
    }

    /// <summary>Returns the ordered vertices of this cell's spherical Voronoi polygon.</summary>
    public Vector3[] GetCellPolygon(int cellIndex)
    {
        EnsureDefaultLayout();
        cellIndex = Mathf.Clamp(cellIndex, 0, cellNormals.Length - 1);
        Vector3 center = cellNormals[cellIndex];
        var corners = new List<Vector3>(8);

        for (int a = 0; a < cellNormals.Length; a++)
        {
            if (a == cellIndex)
                continue;

            for (int b = a + 1; b < cellNormals.Length; b++)
            {
                if (b == cellIndex)
                    continue;

                Vector3 intersection = Vector3.Cross(center - cellNormals[a], center - cellNormals[b]);
                if (intersection.sqrMagnitude < 0.000001f)
                    continue;

                intersection.Normalize();
                AddIfVoronoiCorner(intersection, cellIndex, corners);
                AddIfVoronoiCorner(-intersection, cellIndex, corners);
            }
        }

        if (corners.Count < 3)
            return corners.ToArray();

        Vector3 reference = Mathf.Abs(Vector3.Dot(center, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
        Vector3 tangentX = Vector3.Cross(reference, center).normalized;
        Vector3 tangentY = Vector3.Cross(center, tangentX).normalized;
        corners.Sort((left, right) =>
        {
            float leftAngle = Mathf.Atan2(Vector3.Dot(left, tangentY), Vector3.Dot(left, tangentX));
            float rightAngle = Mathf.Atan2(Vector3.Dot(right, tangentY), Vector3.Dot(right, tangentX));
            return leftAngle.CompareTo(rightAngle);
        });

        return corners.ToArray();
    }

    // ---- Default layout and helpers ------------------------------------------------------------------------

    public void EnsureDefaultLayout()
    {
        if (cellNormals == null || cellNormals.Length == 0)
            cellNormals = CreateDefaultCellNormals();
    }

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

    void AddIfVoronoiCorner(Vector3 candidate, int cellIndex, List<Vector3> corners)
    {
        float centerDot = Vector3.Dot(candidate, cellNormals[cellIndex]);
        for (int i = 0; i < cellNormals.Length; i++)
        {
            if (i != cellIndex && Vector3.Dot(candidate, cellNormals[i]) > centerDot + 0.0001f)
                return;
        }

        for (int i = 0; i < corners.Count; i++)
        {
            if (Vector3.Dot(candidate, corners[i]) > 0.9999f)
                return;
        }

        corners.Add(candidate);
    }
}
