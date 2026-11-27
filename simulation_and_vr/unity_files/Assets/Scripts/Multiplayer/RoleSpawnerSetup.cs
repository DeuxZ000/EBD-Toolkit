#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// One-time editor helper: creates DoctorSpawnpoint / NurseSpawnpoint and wires a
/// RoleSpawner onto the XR Origin. Run it from Tools > Role Spawner > Setup Spawns.
/// </summary>
public static class RoleSpawnerSetup
{
    [MenuItem("Tools/Role Spawner/Setup Spawns")]
    public static void Setup()
    {
        var xr = GameObject.Find("XR Origin (XR Rig)");
        if (xr == null)
        {
            EditorUtility.DisplayDialog("Role Spawner", "XR Origin (XR Rig) not found in the open scene.", "OK");
            return;
        }

        var doctor = GameObject.Find("DoctorSpawnpoint");
        if (doctor == null)
        {
            doctor = new GameObject("DoctorSpawnpoint");
            doctor.transform.position = new Vector3(10.35f, 0f, 10.58f);
        }

        var nurse = GameObject.Find("NurseSpawnpoint");
        if (nurse == null)
        {
            nurse = new GameObject("NurseSpawnpoint");
            nurse.transform.position = new Vector3(3.81f, 0f, 5.02f);
        }

        var spawner = xr.GetComponent<RoleSpawner>();
        if (spawner == null) spawner = xr.AddComponent<RoleSpawner>();
        spawner.doctorSpawn = doctor.transform;
        spawner.nurseSpawn = nurse.transform;

        EditorSceneManager.MarkSceneDirty(xr.scene);
        EditorSceneManager.SaveScene(xr.scene);
        Selection.activeGameObject = spawner.gameObject;

        Debug.Log("[RoleSpawner] Set up: doctor=DoctorSpawnpoint, nurse=NurseSpawnpoint (move them in the Scene view to fine-tune).");
    }
}
#endif
