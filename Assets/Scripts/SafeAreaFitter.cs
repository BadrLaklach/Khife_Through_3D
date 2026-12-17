// =====================================================================================================
//  LANTERN WARD - SafeAreaFitter.cs  (runtime assembly: KnifeHit.Runtime)
//  ---------------------------------------------------------------------------------------------------
//  PURPOSE
//    Keeps one RectTransform inside the device's safe area, so notches, rounded corners and the home
//    indicator never cover the HUD. It is attached once, to the "Safe Area" object under the HUD canvas;
//    every panel (Play HUD, Intro Banner, Title Screen, Cutting Report, Pause Menu) is a child of that
//    object and therefore inherits the inset. The top/bottom scrims and the fade/damage overlays are
//    deliberately NOT children: they must still reach the physical screen edges.
//
//  HOW IT WORKS
//    1. Read Screen.safeArea (a pixel rect, origin bottom-left) and the parent's rect (canvas units).
//    2. Convert the four insets from pixels into canvas units, using the ratio of canvas size to
//       screen size in each axis.
//    3. Store them as offsetMin (left/bottom inset) and negative offsetMax (right/top inset) on a
//       stretched RectTransform (anchors 0..1).
//    4. Remember what was applied; if nothing changed, skip the write. Writing the same offsets again
//       would raise OnRectTransformDimensionsChange and could loop.
//
//  WHEN IT RUNS
//    Awake, and again whenever the RectTransform reports a dimension change (rotation, resolution
//    change, canvas re-layout).
//
//  WHO ADDS IT
//    Assets/Editor/LanternWardSetup.cs -> BuildHud().
// =====================================================================================================
using UnityEngine;

[RequireComponent(typeof(RectTransform))]
public sealed class SafeAreaFitter : MonoBehaviour
{
    // 'applied*' holds the last values written so unchanged layouts can be skipped.
    RectTransform rect;
    RectTransform parent;
    Vector2 appliedMin = new Vector2(float.NaN, float.NaN);
    Vector2 appliedMax = new Vector2(float.NaN, float.NaN);
    Rect appliedArea;

    void Awake()
    {
        rect = GetComponent<RectTransform>();
        parent = rect.parent as RectTransform;
        Apply();
    }

    void OnRectTransformDimensionsChange()
    {
        if (rect != null && parent != null)
            Apply();
    }

    // Falls back to "whole screen" on platforms that report no safe area (desktop editor).
    void Apply()
    {
        if (parent == null)
            return;

        Rect safe = Screen.safeArea;
        if (safe.width <= 0f || safe.height <= 0f)
            safe = new Rect(0f, 0f, Screen.width, Screen.height);

        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        Rect canvas = parent.rect;
        Vector2 min = new Vector2(safe.x * canvas.width / Screen.width, safe.y * canvas.height / Screen.height);
        Vector2 max = new Vector2((Screen.width - safe.xMax) * canvas.width / Screen.width,
            (Screen.height - safe.yMax) * canvas.height / Screen.height);

        if (safe == appliedArea && min == appliedMin && max == appliedMax)
            return;
        appliedArea = safe;
        appliedMin = min;
        appliedMax = max;
        rect.offsetMin = min;
        rect.offsetMax = -max;
    }
}
