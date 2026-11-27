#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-time editor helper that builds an editable Role HUD hierarchy (Canvas + background
/// + text) under the Main Camera, then saves the scene. Run it from
/// Tools > Role HUD > Create HUD on Main Camera.
/// </summary>
public static class RoleHudSetup
{
    [MenuItem("Tools/Role HUD/Create HUD on Main Camera")]
    public static void CreateOnMainCamera()
    {
        var cam = GameObject.Find("Main Camera");
        if (cam == null)
        {
            EditorUtility.DisplayDialog("Role HUD", "Main Camera not found in the open scene.", "OK");
            return;
        }

        // Remove the old runtime-generated component, if present.
        var oldComp = cam.GetComponent<RoleHud>();
        if (oldComp != null) Object.DestroyImmediate(oldComp);

        var hud = Build(cam.transform);
        Selection.activeGameObject = hud.gameObject;

        EditorSceneManager.MarkSceneDirty(cam.scene);
        EditorSceneManager.SaveScene(cam.scene);

        Debug.Log("[RoleHud] Built editable Role HUD under Main Camera.");
    }

    public static RoleHud Build(Transform parent)
    {
        var existing = parent.Find("RoleHud");
        if (existing != null) Object.DestroyImmediate(existing.gameObject);

        var root = new GameObject("RoleHud", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(parent, false);
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(460f, 100f);
        root.transform.localPosition = new Vector3(-0.22f, 0.15f, 0.55f);
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one * 0.001f;

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 500;

        var bg = new GameObject("BG", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        var bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = Vector2.zero;
        bgRt.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.65f);
        img.raycastTarget = false;

        var textGo = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(root.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(12f, 6f);
        trt.offsetMax = new Vector2(-12f, -6f);

        var label = textGo.GetComponent<TextMeshProUGUI>();
        label.text = "Waiting for role assignment...";
        label.fontSize = 26f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;

        var hud = root.AddComponent<RoleHud>();
        hud.label = label;
        return hud;
    }
}
#endif
