using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pads a layout group so its contents stay clear of notches and rounded corners,
/// while its background still fills the whole screen.
/// </summary>
[RequireComponent(typeof(LayoutGroup))]
public class SafeAreaPadding : MonoBehaviour
{
    private LayoutGroup group;
    private Canvas canvas;
    private RectOffset basePadding;
    private float appliedScale;
    private Rect appliedArea;
    private Vector2Int appliedScreen;

    void Awake()
    {
        group = GetComponent<LayoutGroup>();
        canvas = GetComponentInParent<Canvas>(true).rootCanvas;
        RectOffset p = group.padding;
        basePadding = new RectOffset(p.left, p.right, p.top, p.bottom);
    }

    void OnEnable() => Apply();

    void Update()
    {
        // Rotating the phone or resizing the window moves the safe area or changes the UI scale
        if (Screen.safeArea != appliedArea || Screen.width != appliedScreen.x || Screen.height != appliedScreen.y || canvas.scaleFactor != appliedScale)
            Apply();
    }

    private void Apply()
    {
        appliedArea = Screen.safeArea;
        appliedScreen = new Vector2Int(Screen.width, Screen.height);

        float scale = appliedScale = canvas.scaleFactor;
        if (scale <= 0) return;

        group.padding = new RectOffset(
            basePadding.left + Mathf.CeilToInt(appliedArea.xMin / scale),
            basePadding.right + Mathf.CeilToInt((appliedScreen.x - appliedArea.xMax) / scale),
            basePadding.top + Mathf.CeilToInt((appliedScreen.y - appliedArea.yMax) / scale),
            basePadding.bottom + Mathf.CeilToInt(appliedArea.yMin / scale));
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
    }
}
