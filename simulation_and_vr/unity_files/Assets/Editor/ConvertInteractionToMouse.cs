#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Removes the leftover XR UI plumbing from the open scene and replaces it with
/// mouse/keyboard equivalents:
///   TrackedDeviceGraphicRaycaster -> GraphicRaycaster
///   XRUIInputModule               -> StandaloneInputModule (kept/added)
///
/// Run: Tools > Desktop > Convert Interaction To Mouse
/// </summary>
public static class ConvertInteractionToMouse
{
    [MenuItem("Tools/Desktop/Convert Interaction To Mouse")]
    public static void Convert()
    {
        var scene = SceneManager.GetActiveScene();
        var replaced = 0;
        var removedModules = 0;

        // 1. World-space canvases: XR ray -> mouse ray.
        foreach (var raycaster in Object.FindObjectsOfType<TrackedDeviceGraphicRaycaster>(true))
        {
            var go = raycaster.gameObject;
            Object.DestroyImmediate(raycaster);
            if (go.GetComponent<GraphicRaycaster>() == null)
                go.AddComponent<GraphicRaycaster>();
            replaced++;
            Debug.Log($"[Desktop] {go.name}: TrackedDeviceGraphicRaycaster -> GraphicRaycaster");
        }

        // 2. EventSystem: keep only the mouse input module.
        foreach (var eventSystem in Object.FindObjectsOfType<EventSystem>(true))
        {
            var xrModule = eventSystem.GetComponent<XRUIInputModule>();
            if (xrModule != null)
            {
                Object.DestroyImmediate(xrModule);
                removedModules++;
            }

            if (eventSystem.GetComponent<StandaloneInputModule>() == null)
                eventSystem.gameObject.AddComponent<StandaloneInputModule>();
        }

        // 3. Report any remaining XR interactables so nothing is missed.
        var remaining = Object.FindObjectsOfType<MonoBehaviour>(true)
            .Where(m => m != null)
            .Select(m => m.GetType().Name)
            .Where(n => n.Contains("XRGrabInteractable") ||
                        n.Contains("XRBaseInteractor") ||
                        n.Contains("XRRayInteractor") ||
                        n.Contains("XRController"))
            .Distinct()
            .ToList();

        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log($"[Desktop] Done in '{scene.name}': {replaced} raycaster(s) replaced, " +
                  $"{removedModules} XR input module(s) removed. " +
                  (remaining.Count == 0
                      ? "No XR interactables left."
                      : "Remaining XR components: " + string.Join(", ", remaining)));
    }
}
#endif
