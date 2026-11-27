using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Per-role private notebook. Press Q to open/close a panel in front of the player.
/// Other scripts call NotebookPanel.Add(...) to append entries (patient Q&A, vitals,
/// diagnosis, orders). Each client only records what its own role did.
/// </summary>
public class NotebookPanel : MonoBehaviour
{
    public static NotebookPanel Instance { get; private set; }

    public KeyCode toggleKey = KeyCode.N;
    public float distance = 0.6f;
    public float verticalOffset = -0.06f;
    public int maxLines = 14;

    private GameObject root;
    private GameObject hintRoot;
    private TMP_Text body;
    private Camera cam;
    private readonly List<string> lines = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindObjectOfType<NotebookPanel>() != null) return;

        var xr = GameObject.Find("XR Origin (XR Rig)");
        if (xr != null)
        {
            xr.AddComponent<NotebookPanel>();
            Debug.Log("[NotebookPanel] Auto-added to XR Origin.");
        }
    }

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
        Refresh();
    }

    private void Update()
    {
        if (cam == null) cam = Camera.main;
        if (Input.GetKeyDown(toggleKey)) Toggle();

        if (cam != null && hintRoot != null)
        {
            hintRoot.SetActive(root == null || !root.activeSelf);
            if (hintRoot.activeSelf) PositionHint();
        }

        if (root != null && root.activeSelf && cam != null) Position();
    }

    public static void Add(string line)
    {
        if (Instance != null) Instance.AddEntry(line);
    }

    public void AddEntry(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        lines.Add(line);
        if (lines.Count > maxLines) lines.RemoveAt(0);
        Refresh();
    }

    public void ToggleNotebook()
    {
        Toggle();
    }

    private void Toggle()
    {
        if (root == null) return;
        root.SetActive(!root.activeSelf);
        if (root.activeSelf && cam != null) Position();
    }

    private void Refresh()
    {
        if (body != null)
            body.text = lines.Count == 0 ? "(empty)" : string.Join("\n", lines);
    }

    private void Position()
    {
        // Held on the left, like a notebook in the left hand.
        var t = cam.transform;
        var pos = t.position + t.forward * distance - t.right * 0.32f - t.up * 0.08f;
        root.transform.position = pos;
        root.transform.rotation = Quaternion.LookRotation(pos - t.position, t.up);
    }

    private void PositionHint()
    {
        var t = cam.transform;
        var pos = t.position + t.forward * 0.5f - t.right * 0.27f + t.up * 0.15f;
        hintRoot.transform.position = pos;
        hintRoot.transform.rotation = Quaternion.LookRotation(pos - t.position, t.up);
    }

    private void Build()
    {
        root = new GameObject("NotebookPanel", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(cam != null ? cam.transform : transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 600;
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(460f, 340f);
        root.transform.localScale = Vector3.one * 0.001f;

        var bg = new GameObject("BG", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        var brt = bg.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
        brt.offsetMin = brt.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = new Color(0.05f, 0.06f, 0.08f, 0.92f);
        img.raycastTarget = false;

        var titleGo = new GameObject("Title", typeof(RectTransform));
        titleGo.transform.SetParent(root.transform, false);
        var trt = titleGo.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0.5f, 1f);
        trt.offsetMin = new Vector2(14f, -44f); trt.offsetMax = new Vector2(-14f, -6f);
        var title = titleGo.AddComponent<TextMeshProUGUI>();
        title.font = TMP_Settings.defaultFontAsset;
        title.text = "Notebook (N to close)";
        title.fontSize = 20f;
        title.color = new Color(1f, 0.9f, 0.55f);

        var bodyGo = new GameObject("Body", typeof(RectTransform));
        bodyGo.transform.SetParent(root.transform, false);
        var br2 = bodyGo.GetComponent<RectTransform>();
        br2.anchorMin = Vector2.zero; br2.anchorMax = Vector2.one;
        br2.offsetMin = new Vector2(16f, 14f); br2.offsetMax = new Vector2(-16f, -50f);
        body = bodyGo.AddComponent<TextMeshProUGUI>();
        body.font = TMP_Settings.defaultFontAsset;
        body.fontSize = 17f;
        body.alignment = TextAlignmentOptions.TopLeft;
        body.color = Color.white;
        body.enableWordWrapping = true;

        root.SetActive(false);
    }

    private void BuildHint()
    {
        hintRoot = new GameObject("NotebookHint", typeof(RectTransform), typeof(Canvas));
        hintRoot.transform.SetParent(cam != null ? cam.transform : transform, false);
        var canvas = hintRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 650;
        var rt = hintRoot.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(300f, 70f);
        hintRoot.transform.localScale = Vector3.one * 0.001f;

        var bg = new GameObject("BG", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(hintRoot.transform, false);
        var brt = bg.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = brt.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.55f);
        img.raycastTarget = false;

        var txtGo = new GameObject("Text", typeof(RectTransform));
        txtGo.transform.SetParent(hintRoot.transform, false);
        var trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var txt = txtGo.AddComponent<TextMeshProUGUI>();
        txt.font = TMP_Settings.defaultFontAsset;
        txt.text = "Q  Notebook";
        txt.fontSize = 26f;
        txt.alignment = TextAlignmentOptions.Center;
        txt.color = Color.white;
    }
}
