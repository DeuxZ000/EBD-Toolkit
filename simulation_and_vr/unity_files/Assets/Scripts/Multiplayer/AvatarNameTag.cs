using TMPro;
using Ubiq.Avatars;
using Ubiq.Samples;
using UnityEngine;
using UnityEngine.UI;
using Avatar = Ubiq.Avatars.Avatar;

/// <summary>
/// Floating role label above a remote avatar's head, e.g. "Doctor 1", "Nurse 2".
/// Hidden for the local avatar. Color-coded by role.
/// </summary>
[RequireComponent(typeof(Avatar))]
public class AvatarNameTag : MonoBehaviour
{
    private Avatar avatar;
    private FloatingAvatar floating;
    private Camera cam;
    private GameObject root;
    private TMP_Text label;
    private CanvasGroup group;

    private void Start()
    {
        avatar = GetComponent<Avatar>();
        floating = GetComponentInChildren<FloatingAvatar>(true);
        cam = Camera.main;
        Build();
    }

    private void LateUpdate()
    {
        if (root == null) return;
        if (cam == null) cam = Camera.main;

        if (avatar == null) avatar = GetComponent<Avatar>();
        if (avatar == null || avatar.IsLocal)
        {
            if (root.activeSelf) root.SetActive(false);
            return;
        }

        var text = RoleManager.Instance != null
            ? RoleManager.Instance.GetLabel(avatar.Peer != null ? avatar.Peer.uuid : "")
            : "";

        if (string.IsNullOrEmpty(text))
        {
            if (root.activeSelf) root.SetActive(false);
            return;
        }

        if (!root.activeSelf) root.SetActive(true);
        label.text = text;
        label.color = text.StartsWith("Doctor") ? new Color(0.40f, 0.68f, 1f)
            : text.StartsWith("Nurse") ? new Color(0.40f, 0.95f, 0.52f)
            : new Color(1f, 0.85f, 0.35f);

        var head = floating != null && floating.head != null ? floating.head : transform;
        root.transform.position = head.position + Vector3.up * 0.35f;

        if (cam != null)
            root.transform.rotation = Quaternion.LookRotation(root.transform.position - cam.transform.position, Vector3.up);
    }

    private void Build()
    {
        root = new GameObject("NameTag", typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 800;
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(340f, 74f);
        root.transform.localScale = Vector3.one * 0.001f;

        var bg = new GameObject("BG", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(root.transform, false);
        var brt = bg.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = brt.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.55f);
        img.raycastTarget = false;

        var txtGo = new GameObject("Text", typeof(RectTransform));
        txtGo.transform.SetParent(root.transform, false);
        var trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        label = txtGo.AddComponent<TextMeshProUGUI>();
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 30f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;

        root.SetActive(false);
    }
}
