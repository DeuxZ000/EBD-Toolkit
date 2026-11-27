#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-time editor helper that builds an editable step-tracker Canvas (title + 8 rows
/// with a status dot and a label) under the Main Camera and wires it to StepTracker.
/// Run it from Tools > Role HUD > Create Step Tracker on Main Camera.
/// </summary>
public static class StepTrackerSetup
{
    private static readonly string[] Labels =
    {
        "1. Placement (Nurse)",
        "2. Nursing Assessment (Nurse)",
        "3. Medical Evaluation (Doctor)",
        "4. Diagnostics (Nurse, 1 min)",
        "5. Treatment (Doctor, 1 min)",
        "6. Reassessment (Nurse)",
        "7. Disposition (Doctor)",
        "8. Escort to Exit (Nurse)",
    };

    [MenuItem("Tools/Role HUD/Create Step Tracker on Main Camera")]
    public static void Create()
    {
        var cam = GameObject.Find("Main Camera");
        if (cam == null)
        {
            EditorUtility.DisplayDialog("Step Tracker", "Main Camera not found in the open scene.", "OK");
            return;
        }

        var existing = cam.transform.Find("StepTracker");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        var root = new GameObject("StepTracker", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(cam.transform, false);
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(460f, 460f);
        root.transform.localPosition = new Vector3(0.28f, 0.08f, 0.65f);
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one * 0.0009f;

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 400;

        var bg = NewImage(root.transform, "BG", new Color(0f, 0f, 0f, 0.55f), null);
        Stretch(bg.rectTransform);

        var title = NewText(root.transform, "Title", "TASKS", 22f, TextAlignmentOptions.Center);
        var titleRt = title.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(1f, 1f);
        titleRt.pivot = new Vector2(0.5f, 1f);
        titleRt.offsetMin = new Vector2(0f, -40f);
        titleRt.offsetMax = new Vector2(0f, 0f);

        var dotSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        var tracker = root.AddComponent<StepTracker>();
        var rows = new StepRow[Labels.Length];

        var top = -48f;
        const float rowHeight = 50f;

        for (var i = 0; i < Labels.Length; i++)
        {
            var rowGo = new GameObject("Row " + (i + 1), typeof(RectTransform));
            rowGo.transform.SetParent(root.transform, false);
            var rrt = rowGo.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0f, 1f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.pivot = new Vector2(0.5f, 1f);
            rrt.offsetMin = new Vector2(0f, top - rowHeight);
            rrt.offsetMax = new Vector2(0f, top);
            top -= rowHeight;

            var dot = NewImage(rowGo.transform, "Dot", new Color(0.898f, 0.223f, 0.207f, 1f), dotSprite);
            var drt = dot.rectTransform;
            drt.anchorMin = new Vector2(0f, 0.5f);
            drt.anchorMax = new Vector2(0f, 0.5f);
            drt.pivot = new Vector2(0f, 0.5f);
            drt.sizeDelta = new Vector2(26f, 26f);
            drt.anchoredPosition = new Vector2(16f, 0f);

            var label = NewText(rowGo.transform, "Label", Labels[i], 20f, TextAlignmentOptions.Left);
            var lrt = label.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(54f, 0f);
            lrt.offsetMax = new Vector2(-10f, 0f);

            var row = rowGo.AddComponent<StepRow>();
            row.number = i + 1;
            row.dot = dot;
            row.label = label;
            rows[i] = row;
        }

        tracker.rows = rows;

        EditorSceneManager.MarkSceneDirty(cam.scene);
        EditorSceneManager.SaveScene(cam.scene);
        Selection.activeGameObject = root;

        Debug.Log("[StepTracker] Created editable Step Tracker on Main Camera.");
    }

    private static Image NewImage(Transform parent, string name, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
#endif
