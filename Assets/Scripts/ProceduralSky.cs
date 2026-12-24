using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the sky as children of the sky Image: a gradient, stars, a sun or
/// moon, and drifting clouds. Everything is generated from a seed, so a level
/// looks the same every time it is loaded.
/// </summary>
public class ProceduralSky : MonoBehaviour
{
    private const float CloudWidth = 512f, CloudHeight = 224f;
    private const int CloudTextureWidth = 512, CloudTextureHeight = 224;
    private const float PixelsPerUnit = 2.54f; // texture pixels per outline unit
    private const float CloudBaseline = 28f;   // texture row of the flat bottom
    private const float StripDepth = 6f;       // in outline units
    private const float BodyOpacity = 0.84f;   // strips are fully opaque

    // The top of a cloud from left to right: x from the middle, height above the base.
    private static readonly Vector2[] CloudOutline =
    {
        new Vector2(-82, 0), new Vector2(-70, 16), new Vector2(-54, 20), new Vector2(-48, 36),
        new Vector2(-34, 44), new Vector2(-20, 44), new Vector2(-12, 56), new Vector2(4, 64),
        new Vector2(24, 64), new Vector2(38, 54), new Vector2(44, 40), new Vector2(60, 38),
        new Vector2(70, 26), new Vector2(82, 0),
    };
    // Outline segments that carry a bright strip.
    private static readonly int[] LedgeStarts = { 4, 7, 10 };

    // Clouds are farther away than the city, so they move this much as far when the view pans.
    private const float CloudParallax = 0.25f;

    /// <summary>How far the city has been panned, in screen widths. Clouds follow part of the way.</summary>
    public float Scroll { get; set; }

    private struct Cloud
    {
        public RectTransform rect;
        public float x, y, speed; // x and speed are in screen widths
    }

    private readonly List<Cloud> clouds = new List<Cloud>();
    private readonly List<Object> generated = new List<Object>();

    /// <summary>
    /// Turns a sky, buildings and windows Image into the background for one time of day.
    /// Play mode only, so the generated objects are never saved into a scene.
    /// </summary>
    public static ProceduralSky BuildBackground(Image sky, Image buildings, Image windows, SkyPalette palette, int seed)
    {
        ProceduralSky proceduralSky = sky.gameObject.AddComponent<ProceduralSky>();
        proceduralSky.Build(sky, palette, seed);
        buildings.color = palette.buildings;

        // Replace the flat windows picture with individually lit windows.
        GameObject lightsObject = new GameObject("Window Lights", typeof(RectTransform), typeof(CanvasRenderer), typeof(WindowLights));
        lightsObject.layer = windows.gameObject.layer;
        RectTransform lightsRect = (RectTransform)lightsObject.transform;
        lightsRect.SetParent(windows.rectTransform, false);
        lightsRect.anchorMin = Vector2.zero;
        lightsRect.anchorMax = Vector2.one;
        lightsRect.pivot = windows.rectTransform.pivot;
        lightsRect.anchoredPosition = Vector2.zero;
        lightsRect.sizeDelta = Vector2.zero;
        // The same window seed everywhere: going later into the night only switches more lights on.
        lightsObject.GetComponent<WindowLights>().Set(windows.sprite, palette.glass, palette.litWindows, 4242, windows.preserveAspect);
        windows.enabled = false;
        return proceduralSky;
    }

    private void Build(Image sky, SkyPalette palette, int seed)
    {
        System.Random random = new System.Random(seed);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        // Cover the whole canvas at any aspect ratio.
        RectTransform skyRect = sky.rectTransform;
        skyRect.anchorMin = Vector2.zero;
        skyRect.anchorMax = Vector2.one;
        skyRect.anchoredPosition = Vector2.zero;
        skyRect.sizeDelta = new Vector2(4f, 4f);
        sky.sprite = Gradient(palette);
        sky.color = Color.white;

        if (palette.stars > 0f)
        {
            Sprite dot = Disc(32, 0.35f);
            for (int i = 0; i < 140; i++)
            {
                Image star = NewImage("Star", dot);
                Place(star.rectTransform, new Vector2(Range(0f, 1f), Range(0.3f, 1f)), Vector2.one * Range(5f, 16f));
                star.color = new Color(1f, 1f, 1f, palette.stars * Range(0.35f, 1f));
            }
        }

        bool isMoon = palette.moon > 0.5f;
        Image glow = NewImage("Glow", Disc(128, 0f));
        Place(glow.rectTransform, palette.sunPosition, Vector2.one * (isMoon ? 420f : 800f));
        glow.color = new Color(palette.sun.r, palette.sun.g, palette.sun.b, isMoon ? 0.25f : 0.6f);

        Image body = NewImage(isMoon ? "Moon" : "Sun", isMoon ? Crescent() : Disc(256, 0.96f));
        Place(body.rectTransform, palette.sunPosition, Vector2.one * (isMoon ? 160f : 200f));
        body.color = palette.sun;

        int count = random.Next(3, 9);
        for (int i = 0; i < count; i++)
        {
            float scale = Range(0.7f, 1.6f);
            float alpha = Range(0.55f, 0.9f) * Mathf.Lerp(1f, 0.5f, palette.stars);
            float x = (i + Range(0.1f, 0.9f)) / count; // spread out, not bunched up
            float y = Range(0.55f, 0.95f);

            // Light comes from the sun or moon: from above it catches the tops,
            // from below it warms the underside.
            bool litFromAbove = palette.sunPosition.y > y;
            Color[] pixels = CloudPixels(random, palette, litFromAbove);
            Image image = NewImage("Cloud", MakeSprite(CloudTextureWidth, CloudTextureHeight, pixels));
            // The colors are in the texture, whose body is slightly see-through so the strips can stand out.
            image.color = new Color(1f, 1f, 1f, Mathf.Min(1f, alpha / BodyOpacity));

            Cloud cloud = new Cloud
            {
                rect = image.rectTransform,
                x = x,
                y = y,
                speed = Range(0.002f, 0.008f),
            };
            Place(cloud.rect, new Vector2(cloud.x, cloud.y), new Vector2(CloudWidth, CloudHeight) * scale);
            clouds.Add(cloud);
        }
    }

    private void Update()
    {
        for (int i = 0; i < clouds.Count; i++)
        {
            Cloud cloud = clouds[i];
            // Wrap once fully off screen: the margin covers the widest cloud.
            cloud.x = Mathf.Repeat(cloud.x + cloud.speed * Time.unscaledDeltaTime, 1.4f);
            float screenX = Mathf.Repeat(cloud.x + Scroll * CloudParallax + 0.2f, 1.4f) - 0.2f;
            cloud.rect.anchorMin = cloud.rect.anchorMax = new Vector2(screenX, cloud.y);
            clouds[i] = cloud;
        }
    }

    private void OnDestroy()
    {
        foreach (Object asset in generated) Destroy(asset);
    }

    private Image NewImage(string name, Sprite sprite)
    {
        GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);
        Image image = child.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static void Place(RectTransform rect, Vector2 screenPosition, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = screenPosition;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
    }

    private Sprite Gradient(SkyPalette palette)
    {
        const int height = 256;
        Color[] pixels = new Color[height];
        for (int y = 0; y < height; y++)
        {
            float t = y / (height - 1f);
            pixels[y] = t < 0.5f
                ? Color.Lerp(palette.skyHorizon, palette.skyMiddle, Mathf.SmoothStep(0f, 1f, t / 0.5f))
                : Color.Lerp(palette.skyMiddle, palette.skyTop, (t - 0.5f) / 0.5f);
        }
        return MakeSprite(1, height, pixels);
    }

    /// <summary>A white disc. solid = the fraction of the radius before it starts to fade.</summary>
    private Sprite Disc(int size, float solid)
    {
        Color[] pixels = new Color[size * size];
        float radius = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius)) / radius;
            float alpha = Mathf.Clamp01((1f - d) / (1f - solid));
            if (solid == 0f) alpha *= alpha; // softer falloff for glows
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        return MakeSprite(size, size, pixels);
    }

    private Sprite Crescent()
    {
        const int size = 256;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
            float inside = Mathf.Clamp01(125f - Vector2.Distance(p, new Vector2(128f, 128f)));
            float bitten = Mathf.Clamp01(108f - Vector2.Distance(p, new Vector2(182f, 160f)));
            pixels[y * size + x] = new Color(1f, 1f, 1f, inside * (1f - bitten));
        }
        return MakeSprite(size, size, pixels);
    }

    /// <summary>
    /// A cloud with straight edges and a flat bottom. Lit from above it has bright
    /// strips along its ledges; lit from below it fades from shade to warm.
    /// </summary>
    private static Color[] CloudPixels(System.Random random, SkyPalette palette, bool litFromAbove)
    {
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        // Jitter the outline so no two clouds match, then mirror half of them.
        int count = CloudOutline.Length;
        Vector2[] outline = new Vector2[count];
        bool mirror = random.Next(2) == 0;
        float heightScale = 1f, highest = 0f;
        for (int i = 0; i < count; i++)
        {
            // Both ends of a ledge share a height scale, so it stays level.
            bool endsLedge = System.Array.IndexOf(LedgeStarts, i - 1) >= 0;
            if (!endsLedge) heightScale = Range(0.85f, 1.15f);
            float x = CloudOutline[i].x + Range(-2f, 2f);
            float height = CloudOutline[i].y * heightScale;
            outline[i] = new Vector2(x, height);
            highest = Mathf.Max(highest, height);
        }

        // How strongly the light shows. Moonlight is fainter than sunlight.
        float strength = palette.moon > 0.5f ? 0.35f : 1f;
        Color strip = Color.Lerp(palette.cloud, Color.Lerp(palette.sun, Color.white, 0.5f), strength);
        Color shade = Color.Lerp(palette.cloud, palette.skyTop, 0.35f * strength);
        Color warm = Color.Lerp(palette.cloud,
            Color.Lerp(Color.Lerp(palette.cloud, palette.sun, 0.6f), Color.white, 0.3f), strength);

        const int samples = 4; // per pixel in each direction, to smooth the edges
        Color[] pixels = new Color[CloudTextureWidth * CloudTextureHeight];
        for (int px = 0; px < CloudTextureWidth; px++)
        {
            int[] inside = new int[CloudTextureHeight];
            int[] inStrip = new int[CloudTextureHeight];
            for (int sx = 0; sx < samples; sx++)
            {
                // Outline units, centered on the texture.
                float x = (px + (sx + 0.5f) / samples - CloudTextureWidth / 2f) / PixelsPerUnit;
                if (mirror) x = -x;

                int segment = 0;
                while (segment < count - 1 && x > outline[segment + 1].x) segment++;
                if (segment == count - 1 || x < outline[segment].x) continue;

                Vector2 a = outline[segment], b = outline[segment + 1];
                float top = Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, x));
                bool isLedge = litFromAbove && System.Array.IndexOf(LedgeStarts, segment) >= 0;

                for (int py = 0; py < CloudTextureHeight; py++)
                for (int sy = 0; sy < samples; sy++)
                {
                    float height = (py + (sy + 0.5f) / samples - CloudBaseline) / PixelsPerUnit;
                    if (height < 0f || height > top) continue;
                    inside[py]++;

                    // A strip below the ledge, narrowing by half its depth at each end.
                    float depth = top - height;
                    if (isLedge && depth < StripDepth && x > a.x + depth / 2f && x < b.x - depth / 2f)
                        inStrip[py]++;
                }
            }

            for (int py = 0; py < CloudTextureHeight; py++)
            {
                float up = Mathf.Clamp01((py - CloudBaseline) / (highest * PixelsPerUnit));
                Color color = litFromAbove ? palette.cloud : Color.Lerp(warm, shade, up);
                float stripShare = inStrip[py] > 0 ? inStrip[py] / (float)inside[py] : 0f;
                color = Color.Lerp(color, strip, stripShare);
                color.a = inside[py] / (float)(samples * samples) * Mathf.Lerp(BodyOpacity, 1f, stripShare * strength);
                pixels[py * CloudTextureWidth + px] = color;
            }
        }
        return pixels;
    }

    private Sprite MakeSprite(int width, int height, Color[] pixels)
    {
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect);
        generated.Add(texture);
        generated.Add(sprite);
        return sprite;
    }
}
