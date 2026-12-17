using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Runtime-generated, anti-aliased 9-slice rounded rectangle for UI Images.
/// One cached sprite per radius keeps every panel and button on the same corner language.
/// </summary>
public static class RoundedRectImage
{
    public const float ContainerRadius = 28f;
    public const float ButtonRadius = 16f;
    public const float SpeechBubbleRadius = 40f;

    private static readonly Dictionary<int, Sprite> Sprites = new Dictionary<int, Sprite>();

    public static void Apply(Image image, float radius)
    {
        if (image == null) return;
        image.sprite = GetSprite(Mathf.Max(1, Mathf.RoundToInt(radius)));
        image.type = Image.Type.Sliced;
    }

    private static Sprite GetSprite(int radius)
    {
        if (Sprites.TryGetValue(radius, out var cached) && cached != null) return cached;

        const int padding = 2;
        const int center = 2;
        int border = radius + padding;
        int size = border * 2 + center;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "RoundedRect_" + radius,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color32[size * size];
        const int samples = 4;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float px = x + (sx + 0.5f) / samples;
                        float py = y + (sy + 0.5f) / samples;
                        if (IsInside(px, py, size, radius)) inside++;
                    }
                }
                byte alpha = (byte)Mathf.RoundToInt(255f * inside / (samples * samples));
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        sprite.name = texture.name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        Sprites[radius] = sprite;
        return sprite;
    }

    private static bool IsInside(float x, float y, float size, float radius)
    {
        float cx = Mathf.Clamp(x, radius, size - radius);
        float cy = Mathf.Clamp(y, radius, size - radius);
        float dx = x - cx;
        float dy = y - cy;
        return dx * dx + dy * dy <= radius * radius;
    }
}
