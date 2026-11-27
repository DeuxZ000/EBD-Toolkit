using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Head-locked transition page shown between sessions:
/// "Practice session finished" / "Session 1 finished" / ... / "All sessions finished".
/// Click Continue to proceed. Built at runtime, parallel to the screen.
/// </summary>
public class SessionTransitionPanel : MonoBehaviour
{
    public static SessionTransitionPanel Instance { get; private set; }

    public float distance = 0.7f;

    private GameObject root;
    private TMP_Text titleText;
    private UnityAction onContinue;
    private Camera cam;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        cam = Camera.main;
        Build();
    }

    private void Update()
    {
        if (root != null && root.activeSelf)
        {
            if (cam == null) cam = Camera.main;
            if (cam != null) Position();
        }
    }

    public static void Show(string title, UnityAction onContinue)
    {
        if (Instance != null) Instance.ShowInternal(title, onContinue);
        else onContinue?.Invoke();
    }

    private void ShowInternal(string title, UnityAction cont)
    {
        if (root == null) Build();
        onContinue = cont;
        if (titleText != null) titleText.text = title;
        root.SetActive(true);
        Position();
    }

    private void Position()
    {
        var t = cam.transform;
        root.transform.position = t.position + t.rotation * new Vector3(0f, 0f, distance);
        root.transform.rotation = t.rotation;
    }

    private void OnContinue()
    {
        if (root != null) root.SetActive(false);
        var c = onContinue;
        onContinue = null;
        c?.Invoke();
    }

    private void Build()
    {
        if (cam == null) cam = Camera.main;

        root = new GameObject("SessionTransition", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(cam != null ? cam.transform : transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cam;
        canvas.sortingOrder = 900;
        root.AddComponent<TrackedDeviceGraphicRaycaster>();
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(900f, 520f);
        root.transform.localScale = Vector3.one * 0.001f;

        var bg = new GameObject("BG", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        var brt = bg.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
        brt.offsetMin = brt.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = new Color(0.03f, 0.05f, 0.08f, 0.97f);
        img.raycastTarget = false;

        titleText = MakeText("Title", "Practice session finished", 52f, TextAlignmentOptions.Center, Color.white);
        var trt = titleText.rectTransform;
        trt.anchorMin = new Vector2(0f, 0.55f);
        trt.anchorMax = new Vector2(1f, 0.85f);
        trt.offsetMin = new Vector2(30f, 0f);
        trt.offsetMax = new Vector2(-30f, 0f);

        var body = MakeText("Body", "Take a short break. Click Continue when the team is ready.", 26f,
            TextAlignmentOptions.Center, new Color(0.8f, 0.86f, 0.95f));
        var bodyRt = body.rectTransform;
        bodyRt.anchorMin = new Vector2(0f, 0.3f);
        bodyRt.anchorMax = new Vector2(1f, 0.55f);
        bodyRt.offsetMin = new Vector2(30f, 0f);
        bodyRt.offsetMax = new Vector2(-30f, 0f);

        var btnGo = new GameObject("Continue", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(root.transform, false);
        var btnRt = btnGo.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0.08f);
        btnRt.anchorMax = new Vector2(0.5f, 0.08f);
        btnRt.pivot = new Vector2(0.5f, 0.5f);
        btnRt.sizeDelta = new Vector2(320f, 90f);
        btnRt.anchoredPosition = Vector2.zero;
        btnGo.GetComponent<Image>().color = new Color(0.2f, 0.5f, 0.85f);
        var btn = btnGo.GetComponent<Button>();
        btn.onClick.AddListener(OnContinue);

        var btnTextGo = new GameObject("Text", typeof(RectTransform));
        btnTextGo.transform.SetParent(btnGo.transform, false);
        var btnTr = btnTextGo.GetComponent<RectTransform>();
        btnTr.anchorMin = Vector2.zero; btnTr.anchorMax = Vector2.one;
        btnTr.offsetMin = btnTr.offsetMax = Vector2.zero;
        var btnText = btnTextGo.AddComponent<TextMeshProUGUI>();
        btnText.font = TMP_Settings.defaultFontAsset;
        btnText.text = "Continue";
        btnText.fontSize = 34f;
        btnText.fontStyle = FontStyles.Bold;
        btnText.alignment = TextAlignmentOptions.Center;
        btnText.color = Color.white;

        root.SetActive(false);
    }

    private TMP_Text MakeText(string name, string text, float size, TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(root.transform, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.enableWordWrapping = true;
        t.raycastTarget = false;
        return t;
    }
}
