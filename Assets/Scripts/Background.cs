using UnityEngine;
using UnityEngine.UI;
using System.Text.RegularExpressions;

/// <summary>
/// Drives a 3-layer UI parallax background (Sky, Buildings, Windows) built from
/// full-size Images (each sized to the full 12000x4000 source sprite) that are
/// simply repositioned to reveal different portions of the image.
///
///   - Per-layer tint via Image.color.
///   - A per-level base horizontal position: level 0 shows the leftmost
///     viewWidth slice, the last level shows the rightmost slice.
///   - Continuous parallax scrolling as the camera moves within a level, each
///     layer at its own fraction of the camera's speed.
///   - Scrolling stops exactly at the image's edges. The canvas is Screen Space
///     - Camera, so it turns with the camera and needs no extra margin for
///     gravity rotation.
///
/// Hierarchy expectation (bottom to top so later siblings draw on top):
///   RotatingRig (rotates for gravity direction)
///     -> BackgroundRoot (RectTransform, counter-rotated by this script)
///          -> Sky (Image, sizeDelta = full sky sprite size)
///          -> Buildings (Image, sizeDelta = full buildings sprite size)
///          -> Windows (Image, sizeDelta = full windows sprite size)
/// </summary>
[ExecuteAlways]
public class ParallaxSkylineBackground : MonoBehaviour
{
    [Header("Rotation Container")]
    [Tooltip("Parent RectTransform of Sky/Buildings/Windows. Counter-rotated to keep the background upright. If empty, this GameObject's own RectTransform is used.")]
    [SerializeField] private RectTransform backgroundRoot;

    [Header("Layer References (Sky behind, Buildings middle, Windows front)")]
    [SerializeField] private Image skyImage;
    [SerializeField] private Image buildingsImage;
    [SerializeField] private Image windowsImage;

    // [SerializeField] private Sprite sky;
    // [SerializeField] private Sprite buildings;
    // [SerializeField] private Sprite windows;

    private Camera cam;

    [Header("Procedural")]
    [Tooltip("Generate the sky, building tint and window lights from the level's time of day (see SkyPalette). Off = use the sprite and tints set here.")]
    [SerializeField] private bool procedural = true;

    [Header("Tints (multiplied over each sprite)")]
    [SerializeField] private Color skyTint = Color.white;
    [SerializeField] private Color buildingsTint = Color.white;
    [SerializeField] private Color windowsTint = Color.white;

    [Header("Source Image Dimensions (pixels) - Buildings/Windows")]
    [SerializeField] private int sourceWidth = 12000;
    [SerializeField] private int sourceHeight = 4000;

    [Header("View / Reference Resolution (Canvas Scaler)")]
    [SerializeField] private int viewWidth = 3240;
    [SerializeField] private int viewHeight = 1964;

    [Tooltip("Current live rotation of the rig, in degrees. Drive from your gravity/rotation system via SetRotation(). Full 360-degree rotation is supported.")]
    [SerializeField] private float currentRotationDegrees = 0f;

    [Header("Zoom")]
    [Tooltip("Size of Buildings/Windows. 1 = full size, lower = zoomed out. Below about 0.6 the picture may not fill tall screens.")]
    [SerializeField, Range(0.6f, 1f)] private float zoom = 0.8f;

    [Header("Parallax")]
    [Tooltip("How fast Buildings/Windows scroll relative to camera movement within a level. 0 = fixed in place, 1 = moves exactly with the camera.")]
    [SerializeField, Range(0f, 1f)] private float buildingsParallaxFactor = 0.4f;

    [Tooltip("How fast Sky scrolls, both for in-level parallax and its share of the per-level base position advance.")]
    [SerializeField, Range(0f, 1f)] private float skyParallaxFactor = 0.15f;

    [Tooltip("World units -> UI pixels conversion for camera movement (reference resolution width / visible world width at your camera's orthographic size).")]
    [SerializeField] private float worldToUiPixelScale = 100f;
    
    [SerializeField] private int totalLevels = 24;
    private int levelIndex = 0;

    // private void OnEnable() => Initialize();
    // private void OnValidate() => Initialize();

    private void Awake()
    {
        // skyImage.sprite = sky;
        // buildingsImage.sprite = buildings;
        // windowsImage.sprite = windows;

        string levelName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        levelIndex = LevelIndexFromName(levelName);

        cam = Camera.main;
        GetComponent<Canvas>().worldCamera = cam;

        ApplyTint();
        ApplySizing();
        // backgroundRoot.localRotation = Quaternion.Euler(0f, 0f, -currentRotationDegrees);
        ApplyPositions();

        // Play mode only, so generated objects are never saved into a scene.
        if (procedural && Application.isPlaying) BuildProcedural(levelName);
    }

    /// <summary>"W2L3" -> 8. Scenes not named like a level count as the first one.</summary>
    private static int LevelIndexFromName(string name)
    {
        Match match = Regex.Match(name, @"^W(\d+)L(\d+)$");
        if (!match.Success) return 0;
        int world = int.Parse(match.Groups[1].Value);
        int level = int.Parse(match.Groups[2].Value);
        return (world - 1) * 6 + level - 1; // world and level start at 1
    }

    private void BuildProcedural(string levelName)
    {
        SkyPalette palette = SkyPalette.At(levelIndex);

        ProceduralSky.BuildBackground(skyImage, buildingsImage, windowsImage, palette, levelIndex * 7919 + 17);
    }

    /// <summary>Call every frame (or whenever the camera moves) with the camera's current world-space X.</summary>
    private void Update()
    {
        ApplyPositions();
    }

    /// <summary>Call whenever the rig's rotation changes.</summary>
    public void SetRotation(float rigRotationDegrees)
    {
        currentRotationDegrees = rigRotationDegrees;
        backgroundRoot.localRotation = Quaternion.Euler(0f, 0f, -currentRotationDegrees);
    }

    private void ApplyTint()
    {
        skyImage.color = skyTint;
        buildingsImage.color = buildingsTint;
        windowsImage.color = windowsTint;
    }

    private void ApplySizing()
    {
        skyImage.rectTransform.sizeDelta = new Vector2(viewWidth, viewHeight);
        buildingsImage.rectTransform.sizeDelta = new Vector2(sourceWidth, sourceHeight);
        windowsImage.rectTransform.sizeDelta = new Vector2(sourceWidth, sourceHeight);
        buildingsImage.rectTransform.localScale = new Vector3(zoom, zoom, 1f);
        windowsImage.rectTransform.localScale = new Vector3(zoom, zoom, 1f);
    }

    private void ApplyPositions()
    {
        // Half the width of the picture that is on screen, in source pixels. The
        // CanvasScaler decides the canvas width, so it can differ from viewWidth.
        float halfViewWidth = ((RectTransform)transform).rect.width / 2f / zoom;

        // Nominal per-level center (source-pixel space): level 0 -> first
        // screen-width slice, last level -> final screen-width slice.
        float nominalMinCenter = halfViewWidth;
        float nominalMaxCenter = sourceWidth - halfViewWidth;
        float t = totalLevels > 1 ? (float)levelIndex / (totalLevels - 1) : 0f;
        t = Mathf.Clamp01(t);
        float levelBaseCenter = Mathf.Lerp(nominalMinCenter, nominalMaxCenter, t);

        float cameraDeltaPixels = cam.transform.position.x * worldToUiPixelScale;

        float buildingsCenterX = levelBaseCenter + cameraDeltaPixels * buildingsParallaxFactor / zoom;
        buildingsCenterX = Mathf.Clamp(buildingsCenterX, nominalMinCenter, nominalMaxCenter);
        float buildingsAnchoredX = (sourceWidth / 2f - buildingsCenterX) * zoom;

        SetX(buildingsImage, buildingsAnchoredX);
        SetX(windowsImage, buildingsAnchoredX); // identical to buildings - keeps them pixel-aligned

        // float skyLevelBaseCenter = Mathf.Lerp(nominalMinCenter, nominalMaxCenter, t * skyParallaxFactor);
        // float skyCenterX = skyLevelBaseCenter + cameraDeltaPixels * skyParallaxFactor;
        // skyCenterX = Mathf.Clamp(skyCenterX, safeMinCenter, safeMaxCenter);
        // SetX(skyImage, sourceWidth / 2f - skyCenterX);
        // The generated sky fills the screen, so it must not slide.
        SetX(skyImage, procedural && Application.isPlaying ? 0f : cam.transform.position.x);

        // Vertical stays centered on all layers at all times.
    }

    private static void SetX(Image image, float anchoredX)
    {
        Vector2 pos = image.rectTransform.anchoredPosition;
        pos.x = anchoredX;
        pos.y = 0f;
        image.rectTransform.anchoredPosition = pos;
    }
}