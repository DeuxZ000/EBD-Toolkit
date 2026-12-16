#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// One tool for switching the open scene between Desktop and VR.
///
///   Desktop (keyboard + mouse, no XR visuals):
///     - XRInputModalityManager disabled (it was re-enabling the controllers at runtime)
///     - Left/Right Controller hidden (controller model + poke + near-far + rays)
///     - LineVisual / Teleport Interactor hidden
///     - EventSystem -> StandaloneInputModule
///
///   VR (headset):
///     - XRInputModalityManager enabled
///     - Left/Right Controller shown, rays shown
///     - EventSystem -> XRUIInputModule (+ TrackedDeviceGraphicRaycaster on canvases)
///
/// The XR Origin itself, its camera, RoleSpawner and TopHud are never touched.
/// Run: Tools > Mode > Switch To Desktop  /  Switch To VR
/// </summary>
public static class ModeTools
{
    [MenuItem("Tools/Mode/Switch To Desktop (Keyboard + Mouse)")]
    public static void Desktop() => Apply(desktop: true);

    [MenuItem("Tools/Mode/Switch To VR (Headset)")]
    public static void VR() => Apply(desktop: false);

    static void Apply(bool desktop)
    {
        var scene = SceneManager.GetActiveScene();
        var touched = 0;

        // 1. Stop the modality manager from re-enabling controllers at runtime.
        // Typed by name: XRInputModalityManager lives in the Samples assembly, which
        // this Editor script does not reference.
        foreach (var mb in Object.FindObjectsOfType<MonoBehaviour>(true))
        {
            if (mb != null && mb.GetType().Name == "XRInputModalityManager")
            {
                mb.enabled = !desktop;
                touched++;
            }
        }

        // 2. Controller roots and the extra rays.
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            if (t.name == "Left Controller" || t.name == "Right Controller" ||
                t.name == "LineVisual" || t.name == "Teleport Interactor")
            {
                t.gameObject.SetActive(!desktop);
                touched++;
            }
        }

        // 3. UI input module.
        foreach (var es in Object.FindObjectsOfType<EventSystem>(true))
        {
            var standalone = es.GetComponent<StandaloneInputModule>();
            var xrModule = es.GetComponent<XRUIInputModule>();

            if (desktop)
            {
                if (xrModule != null) Object.DestroyImmediate(xrModule);
                if (standalone == null) standalone = es.gameObject.AddComponent<StandaloneInputModule>();
                standalone.enabled = true;
            }
            else
            {
                if (standalone != null) Object.DestroyImmediate(standalone);
                if (xrModule == null) xrModule = es.gameObject.AddComponent<XRUIInputModule>();
                xrModule.enabled = true;
            }
        }

        // 4. In VR, make sure every mouse canvas can also receive XR rays.
        if (!desktop)
        {
            foreach (var raycaster in Object.FindObjectsOfType<GraphicRaycaster>(true))
            {
                if (raycaster.GetComponent<TrackedDeviceGraphicRaycaster>() == null)
                    raycaster.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log($"[Mode] {(desktop ? "Desktop" : "VR")} applied in '{scene.name}' " +
                  $"({touched} XR object(s) handled). " +
                  "Do NOT commit the scene change if the shared build must keep the other mode.");
    }
}
#endif
