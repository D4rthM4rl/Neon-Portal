using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Zooms in on the main menu's city and pans across it: the city slides to the
/// right until its left edge reaches the screen, then slides back, and so on.
/// </summary>
public class MenuSkylineScroll : MonoBehaviour
{
    // Share of the picture's height below the bottom of the screen, which hides most of the ground strip.
    private const float HiddenBelow = 0.14f;

    private RectTransform city, windows;
    private ProceduralSky sky;
    private float screenWidths;  // width of the city, in screens
    private float speed;         // canvas units per second
    private float distance;

    public void Set(Image cityImage, Image windowsImage, ProceduralSky proceduralSky, float zoom, float scrollSpeed)
    {
        city = cityImage.rectTransform;
        windows = windowsImage.rectTransform;
        sky = proceduralSky;
        screenWidths = zoom;
        speed = scrollSpeed;
        Apply();
    }

    private void Update()
    {
        distance += speed * Time.unscaledDeltaTime;
        Apply();
    }

    private void Apply()
    {
        // Read every time, so a resized window or rotated phone stays covered.
        float screenWidth = ((RectTransform)city.parent).rect.width;
        if (screenWidth <= 0f) return;

        float width = screenWidth * screenWidths;
        float height = width * WindowRects.SourceHeight / WindowRects.SourceWidth;
        float travel = width - screenWidth;

        // -travel/2 shows the right end of the picture, +travel/2 the left end.
        float offset = travel > 0f ? Mathf.PingPong(distance, travel) - travel / 2f : 0f;
        Place(city, width, height, offset);
        Place(windows, width, height, offset);

        sky.Scroll = offset / screenWidth;
    }

    private static void Place(RectTransform rect, float width, float height, float offset)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(offset, -height * HiddenBelow);
    }
}
