#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the editable 4-column status board on the BigScreen models and assigns
/// PatientStatusBoard. Run: Tools > Role HUD > Build Status Boards.
/// </summary>
public static class PatientStatusBoardSetup
{
    [MenuItem("Tools/Role HUD/Build Status Boards")]
    public static void Build()
    {
        var patientGo = GameObject.Find("Patient_NPC");
        var patient = patientGo != null ? patientGo.GetComponent<PatientAgent>() : null;

        var results = new List<string>();
        Scene scene = default;

        foreach (var bigName in new[] { "BigScreen", "BigScreen 2", "BigScreen 3" })
        {
            var big = GameObject.Find(bigName);
            if (big == null) { results.Add(bigName + ":missing"); continue; }

            var screen = big.transform.Find("Screen");
            if (screen == null) { results.Add(bigName + ":noScreen"); continue; }

            var existing = screen.Find("StatusBoard");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var root = new GameObject("StatusBoard", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(screen, false);
            root.transform.localPosition = new Vector3(14.41f, -13.36f, 1.11f);
            root.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            root.transform.localScale = Vector3.one * 0.00036f;

            var rt = root.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(1500f, 520f);

            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.sortingOrder = 300;

            var bg = NewImage(root.transform, "BG", new Color(0.03f, 0.05f, 0.08f, 0.96f));
            Stretch(bg.rectTransform);

            var header = NewText(root.transform, "Header", "ED TRACKING BOARD", 40f, TextAlignmentOptions.Left,
                new Color(0.75f, 0.85f, 1f));
            var hrt = header.rectTransform;
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.offsetMin = new Vector2(24f, -70f);
            hrt.offsetMax = new Vector2(-24f, -14f);

            var board = root.AddComponent<PatientStatusBoard>();
            board.slots = new PatientAgent[4];
            board.bedTexts = new TMP_Text[4];
            board.statusTexts = new TMP_Text[4];
            board.elapsedTexts = new TMP_Text[4];
            board.statusBars = new Image[4];
            if (patient != null) board.slots[0] = patient;

            for (var i = 0; i < 4; i++)
            {
                var col = new GameObject("Column " + (i + 1), typeof(RectTransform));
                col.transform.SetParent(root.transform, false);
                var crt = col.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(i * 0.25f + 0.006f, 0.04f);
                crt.anchorMax = new Vector2((i + 1) * 0.25f - 0.006f, 0.82f);
                crt.offsetMin = crt.offsetMax = Vector2.zero;

                var cbg = NewImage(col.transform, "BG", new Color(1f, 1f, 1f, 0.06f));
                Stretch(cbg.rectTransform);

                var bed = NewText(col.transform, "Bed", "EMPTY", 30f, TextAlignmentOptions.Left, Color.white);
                var bedRt = bed.rectTransform;
                bedRt.anchorMin = new Vector2(0f, 1f);
                bedRt.anchorMax = new Vector2(1f, 1f);
                bedRt.pivot = new Vector2(0.5f, 1f);
                bedRt.offsetMin = new Vector2(10f, -60f);
                bedRt.offsetMax = new Vector2(-10f, -8f);

                var bar = NewImage(col.transform, "StatusBar", new Color(0.32f, 0.32f, 0.32f));
                var brt = bar.rectTransform;
                brt.anchorMin = new Vector2(0f, 0f);
                brt.anchorMax = new Vector2(0f, 0f);
                brt.pivot = new Vector2(0f, 0f);
                brt.sizeDelta = new Vector2(10f, 140f);
                brt.anchoredPosition = new Vector2(10f, 40f);

                var status = NewText(col.transform, "Status", "—", 34f, TextAlignmentOptions.Left, Color.white);
                var stRt = status.rectTransform;
                stRt.anchorMin = new Vector2(0f, 0.18f);
                stRt.anchorMax = new Vector2(1f, 0.8f);
                stRt.offsetMin = new Vector2(28f, 0f);
                stRt.offsetMax = new Vector2(-8f, 0f);

                var elapsed = NewText(col.transform, "Elapsed", "", 24f, TextAlignmentOptions.Left,
                    new Color(0.7f, 0.8f, 0.9f));
                var ert = elapsed.rectTransform;
                ert.anchorMin = new Vector2(0f, 0f);
                ert.anchorMax = new Vector2(1f, 0f);
                ert.pivot = new Vector2(0.5f, 0f);
                ert.offsetMin = new Vector2(10f, 6f);
                ert.offsetMax = new Vector2(-10f, 34f);

                board.bedTexts[i] = bed;
                board.statusTexts[i] = status;
                board.elapsedTexts[i] = elapsed;
                board.statusBars[i] = bar;
            }

            results.Add(bigName + ":ok");
            scene = root.scene;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = GameObject.Find("StatusBoard");
        Debug.Log("[PatientStatusBoard] Built 4-column boards on: " + string.Join(", ", results));
    }

    private static Image NewImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text NewText(Transform parent, string name, string text, float size, TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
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

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
#endif
