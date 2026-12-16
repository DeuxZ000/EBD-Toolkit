using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Creates the world-space information panels used by the per-patient flow.
/// Each panel is anchored beside its own patient and parallel to the
/// patient's front, not perpendicular to them and not billboarded to the camera.
/// </summary>
public static class ScreenPanelHost
{
    public static RectTransform CreateWindow(
        string name,
        float width,
        float height,
        Transform patient,
        float sideDistance,
        float heightOffset,
        bool onPatientRight,
        float forwardOffset = 0f)
    {
        // Keep the panel clear of the patient's body. Even if an older scene
        // serialized 0.7m, every runtime panel gets at least 0.95m of side offset.
        sideDistance = Mathf.Max(0.95f, sideDistance);

        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI

        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(width, height);
        rt.localScale = Vector3.one * 0.001f;

        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 800;

        AddRaycasters(go);

        var billboard = go.AddComponent<WorldPanelBillboard>();
        billboard.patient = patient;
        billboard.sideDistance = sideDistance;
        billboard.height = heightOffset;
        billboard.onPatientRight = onPatientRight;
        billboard.forwardOffset = forwardOffset;

        if (patient != null)
            billboard.AlignToPatient();

        return rt;
    }

    /// <summary>
    /// Always add the standard GraphicRaycaster for mouse/desktop input.
    /// Only add the XRI tracked-device raycaster when a real XR device is
    /// active; the XRI raycaster's teardown assumes its Awake ran and logs a
    /// KeyNotFoundException when it is added to runtime-created canvases in
    /// desktop play mode.
    /// </summary>
    public static void AddRaycasters(GameObject go)
    {
        if (go == null) return;
        if (go.GetComponent<GraphicRaycaster>() == null)
            go.AddComponent<GraphicRaycaster>();
        if (XRSettings.isDeviceActive && go.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
            go.AddComponent<TrackedDeviceGraphicRaycaster>();
    }
}
