#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Removes the KISIM computer and its embedded-browser canvas from the open scene.
/// The clinical steps no longer depend on KISIM, and the CEF browser cannot run in
/// a WebGL build.
///
/// Run: Tools > KISIM > Remove KISIM From Scene
/// </summary>
public static class RemoveKisim
{
    [MenuItem("Tools/KISIM/Remove KISIM From Scene")]
    public static void Remove()
    {
        var scene = SceneManager.GetActiveScene();
        var doomed = new List<GameObject>();

        // Any object that hosts the OpenKISIM component.
        foreach (var kisim in Object.FindObjectsOfType<OpenKISIM>(true))
            doomed.Add(kisim.gameObject);

        // The embedded browser canvas (and its children).
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "BrowserCanvas" || t.name == "KISIM Browser")
                    doomed.Add(t.gameObject);
            }
        }

        var removed = 0;
        foreach (var go in doomed.Distinct())
        {
            if (go == null) continue;
            Undo.DestroyObjectImmediate(go);
            removed++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"[RemoveKisim] Removed {removed} KISIM object(s) from '{scene.name}'. " +
                  "The step panels now complete directly.");
    }
}
#endif
