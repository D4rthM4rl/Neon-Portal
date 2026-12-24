using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Draws the windows sprite as one quad per window, so each window can be lit or
/// dark on its own. The quads sample the sprite, so window shapes are unchanged.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class WindowLights : MaskableGraphic
{
    // Extra source pixels around each window, so downscaled texture edges aren't cut off.
    private const float Padding = 6f;

    private Sprite sprite;
    private Color glass;
    private float litFraction;
    private int seed;
    private bool keepAspect;

    public override Texture mainTexture => sprite != null ? sprite.texture : s_WhiteTexture;

    public void Set(Sprite windowsSprite, Color glassColor, float fractionLit, int randomSeed, bool preserveAspect)
    {
        sprite = windowsSprite;
        glass = glassColor;
        litFraction = fractionLit;
        seed = randomSeed;
        keepAspect = preserveAspect;
        raycastTarget = false;
        SetAllDirty();
    }

    /// <summary>Shrinks the area the way an Image with Preserve Aspect does, toward the pivot.</summary>
    private Rect FitSprite(Rect area)
    {
        float aspect = WindowRects.SourceWidth / WindowRects.SourceHeight;
        if (area.width / area.height > aspect)
        {
            float width = area.height * aspect;
            area.x += (area.width - width) * rectTransform.pivot.x;
            area.width = width;
        }
        else
        {
            float height = area.width / aspect;
            area.y += (area.height - height) * rectTransform.pivot.y;
            area.height = height;
        }
        return area;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (sprite == null) return;

        System.Random random = new System.Random(seed);
        Rect area = rectTransform.rect;
        if (keepAspect) area = FitSprite(area);
        float scaleX = area.width / WindowRects.SourceWidth;
        float scaleY = area.height / WindowRects.SourceHeight;
        int[] data = WindowRects.Data;

        for (int i = 0; i < data.Length; i += 5)
        {
            // Rects are stored as x, y (from the top), width, height, isNeonSign.
            float left = data[i] - Padding, right = data[i] + data[i + 2] + Padding;
            float top = data[i + 1] - Padding, bottom = data[i + 1] + data[i + 3] + Padding;

            // Always draw both numbers so a window keeps its place in the sequence from level to level.
            double roll = random.NextDouble();
            float variation = (float)random.NextDouble();

            Color color;
            if (data[i + 4] == 1) color = Color.white; // the sign keeps its own neon colors
            else if (roll < litFraction)
                color = Color.Lerp(new Color(1f, 0.72f, 0.25f), new Color(1f, 0.93f, 0.6f), variation);
            else color = glass * Mathf.Lerp(0.92f, 1f, variation);
            color.a = 1f;

            int start = mesh.currentVertCount;
            void Corner(float x, float y) => mesh.AddVert(
                new Vector3(area.xMin + x * scaleX, area.yMax - y * scaleY), color,
                new Vector2(x / WindowRects.SourceWidth, 1f - y / WindowRects.SourceHeight));

            Corner(left, bottom);
            Corner(left, top);
            Corner(right, top);
            Corner(right, bottom);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
