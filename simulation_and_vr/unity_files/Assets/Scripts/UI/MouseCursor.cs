using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

/// <summary>
/// A clearly visible software cursor (white dot with a dark outline) that follows
/// the mouse in desktop mode, so the player can see what to click. Hidden while an
/// XR device is active. Installs itself at scene load, so no scene setup is needed.
/// </summary>
public class MouseCursor : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindObjectOfType<MouseCursor>() != null) return;
        var go = new GameObject("MouseCursor", typeof(RectTransform));
        DontDestroyOnLoad(go);
        go.AddComponent<MouseCursor>();
    }

    private Canvas _canvas;
    private Image _dot;

    private void Awake()
    {
        Build();
    }

    private void Build()
    {
        _canvas = gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 32767; // draw above everything
        gameObject.AddComponent<CanvasScaler>();

        var dotGo = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        dotGo.transform.SetParent(transform, false);
        _dot = dotGo.GetComponent<Image>();
        _dot.raycastTarget = false; // never blocks clicks
        _dot.sprite = MakeDotSprite(48);
        _dot.rectTransform.sizeDelta = new Vector2(26f, 26f);
    }

    private static Sprite MakeDotSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var c = (size - 1) * 0.5f;
        var rInner = size * 0.30f; // white fill radius
        var rOuter = size * 0.42f; // dark outline radius
        var px = new Color32[size * size];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                Color32 col = new Color32(0, 0, 0, 0);
                if (d <= rInner) col = new Color32(255, 255, 255, 255);
                else if (d <= rOuter) col = new Color32(0, 0, 0, 220);
                px[y * size + x] = col;
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private void Update()
    {
        var xr = XRSettings.isDeviceActive;

        if (_canvas != null) _canvas.enabled = !xr;
        if (_dot != null) _dot.enabled = !xr;
        if (xr) return;

        // Free the cursor so the dot can track it, and hide the OS arrow
        // (some experiment scripts lock/hide it).
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;

        if (_dot == null || _canvas == null) return;

        // A minimized/lost window (or some platform input backends) can report
        // non-finite mouse coordinates. Writing those directly into a
        // RectTransform produces "position is { Infinity, ... }" errors and can
        // even poison the UI transform, so reject them before touching the dot.
        var screenPos = Input.mousePosition;
        if (!IsFinite(screenPos.x) || !IsFinite(screenPos.y)) return;
        if (Screen.width <= 0 || Screen.height <= 0) return;

        var canvasRect = _canvas.transform as RectTransform;
        if (canvasRect == null) return;

        // ScreenPointToLocalPointInRectangle also handles CanvasScaler scaling;
        // a plain world-space position assignment does not.
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                canvasRect, screenPos, null, out var localPos))
        {
            _dot.rectTransform.localPosition = localPos;
        }
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
