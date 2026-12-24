using UnityEngine;

/// <summary>
/// The colors of the background at one moment of the day. The keyframes run over
/// the 24 levels: morning (world 1), afternoon (world 2), evening (world 3) and
/// night (world 4). Levels between two keyframes blend them.
/// Edit the table below to retune the look.
/// </summary>
public struct SkyPalette
{
    public Color skyTop, skyMiddle, skyHorizon;
    public Color sun;
    public Vector2 sunPosition; // 0..1 across the screen, bottom-left origin
    public Color cloud;
    public Color buildings;
    public Color glass;         // unlit windows
    public float litWindows;    // fraction of windows that are lit
    public float moon;          // 0 = sun, 1 = moon
    public float stars;

    private struct Key
    {
        public float level;
        public SkyPalette palette;
    }

    // level index: 0 = W1L1, 6 = W2L1, 12 = W3L1, 18 = W4L1, 23 = W4L6
    private static readonly Key[] Keys =
    {
        // Dawn
        Make(0,  "3E6FC4", "9CC4EC", "FFC9A0", "FFE2B0", 0.14f, 0.66f, "FFE9DC", "A9BEE8", "CFE3F5", 0f, 0f, 0f),
        // Morning
        Make(4,  "1E8FEA", "55BDFA", "F4EBD6", "FFF3C4", 0.28f, 0.80f, "FFFFFF", "BFEBFF", "B8DCEF", 0f, 0f, 0f),
        // Midday / afternoon
        Make(8,  "0A86E8", "1FA9FF", "D6F1FF", "FFFBE6", 0.52f, 0.90f, "FFFFFF", "C4E4FF", "8FC4E8", 0f, 0f, 0f),
        // Late afternoon
        Make(11, "2A7FD0", "7FBDE8", "FFE3A8", "FFE08A", 0.68f, 0.82f, "FFF4E0", "D8CDD8", "9DB8D0", 0f, 0f, 0f),
        // Golden hour
        Make(13, "33569E", "C58AA8", "FFB259", "FFC45C", 0.76f, 0.74f, "FFD2B0", "C79AA0", "8C86A8", 0.18f, 0f, 0f),
        // Sunset
        Make(16, "221C8A", "9A55B8", "FF6A2A", "FF8A3D", 0.84f, 0.64f, "F08CA8", "8A6096", "5E4C7E", 0.45f, 0f, 0.15f),
        // Nightfall
        Make(18, "0B0C52", "2A2478", "7A3E86", "E8EEFF", 0.18f, 0.72f, "5C4C8C", "4A4480", "2A2C55", 0.62f, 1f, 0.6f),
        // Deep night
        Make(23, "01022E", "050A5A", "16206E", "F2F5FF", 0.72f, 0.86f, "27306A", "333A72", "151A3C", 0.55f, 1f, 1f),
    };

    public static SkyPalette At(float level)
    {
        if (level <= Keys[0].level) return Keys[0].palette;
        for (int i = 1; i < Keys.Length; i++)
        {
            if (level > Keys[i].level) continue;
            float t = Mathf.InverseLerp(Keys[i - 1].level, Keys[i].level, level);
            return Lerp(Keys[i - 1].palette, Keys[i].palette, t);
        }
        return Keys[Keys.Length - 1].palette;
    }

    private static SkyPalette Lerp(SkyPalette a, SkyPalette b, float t)
    {
        // The sun and the moon are different bodies, so don't slide one into the other.
        bool swapsBody = a.moon != b.moon;
        SkyPalette nearest = t < 0.5f ? a : b;
        return new SkyPalette
        {
            skyTop = Color.Lerp(a.skyTop, b.skyTop, t),
            skyMiddle = Color.Lerp(a.skyMiddle, b.skyMiddle, t),
            skyHorizon = Color.Lerp(a.skyHorizon, b.skyHorizon, t),
            sun = swapsBody ? nearest.sun : Color.Lerp(a.sun, b.sun, t),
            sunPosition = swapsBody ? nearest.sunPosition : Vector2.Lerp(a.sunPosition, b.sunPosition, t),
            moon = swapsBody ? nearest.moon : a.moon,
            cloud = Color.Lerp(a.cloud, b.cloud, t),
            buildings = Color.Lerp(a.buildings, b.buildings, t),
            glass = Color.Lerp(a.glass, b.glass, t),
            litWindows = Mathf.Lerp(a.litWindows, b.litWindows, t),
            stars = Mathf.Lerp(a.stars, b.stars, t),
        };
    }

    private static Key Make(float level, string top, string middle, string horizon, string sun,
        float sunX, float sunY, string cloud, string buildings, string glass,
        float litWindows, float moon, float stars)
    {
        return new Key
        {
            level = level,
            palette = new SkyPalette
            {
                skyTop = Hex(top),
                skyMiddle = Hex(middle),
                skyHorizon = Hex(horizon),
                sun = Hex(sun),
                sunPosition = new Vector2(sunX, sunY),
                cloud = Hex(cloud),
                buildings = Hex(buildings),
                glass = Hex(glass),
                litWindows = litWindows,
                moon = moon,
                stars = stars,
            }
        };
    }

    private static Color Hex(string rgb)
    {
        ColorUtility.TryParseHtmlString("#" + rgb, out Color color);
        return color;
    }
}
