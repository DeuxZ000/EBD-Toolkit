#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Adds three placeholder patient NPCs to the open scene.
///
/// The current Patient_NPC carries the whole 8-step flow (panels, Targets,
/// NetworkedPatient). Duplicating it as-is would create conflicting step
/// triggers, so the copies keep only the body/Animator/NavMeshAgent/PatientAgent
/// and walk to their own fixed bed on start.
///
/// Run: Tools > Patients > Add 3 More Patients
/// Then drag the generated BedSpot_06..08 objects to the real bed positions.
/// </summary>
public static class AddThreePatients
{
    private const float BedSpacing = 2.5f;      // metres between generated bed spots
    private const float SpawnSpacing = 1.5f;    // metres between generated spawn points
    private const string SourceName = "Patient_NPC";

    [MenuItem("Tools/Patients/Add 3 More Patients")]
    public static void AddPatients()
    {
        var source = Object.FindObjectOfType<PatientAgent>();
        if (source == null)
        {
            EditorUtility.DisplayDialog("Add patients", "No PatientAgent found in the open scene.", "OK");
            return;
        }

        if (source.destination == null)
        {
            EditorUtility.DisplayDialog("Add patients",
                "The source PatientAgent has no destination (bed) assigned.", "OK");
            return;
        }

        var bedRoot = source.destination.parent != null ? source.destination.parent : source.transform.parent;
        var right = Vector3.right;
        var created = 0;

        for (var i = 0; i < 3; i++)
        {
            var cloneName = SourceName + "_" + (i + 2);
            if (GameObject.Find(cloneName) != null)
            {
                Debug.Log($"[AddThreePatients] {cloneName} already exists, skipping.");
                continue;
            }

            // 1. Bed spot for this patient.
            var bedName = "BedSpot_0" + (6 + i);
            var bedGo = GameObject.Find(bedName);
            if (bedGo == null)
            {
                bedGo = new GameObject(bedName);
                bedGo.transform.SetParent(bedRoot, false);
                bedGo.transform.position = source.destination.position + right * (BedSpacing * (i + 1));
                bedGo.transform.rotation = source.destination.rotation;
                Undo.RegisterCreatedObjectUndo(bedGo, "Create bed spot");
            }

            // 2. Clean copy of the patient.
            var clone = Object.Instantiate(source.gameObject);
            clone.name = cloneName;
            clone.transform.SetParent(source.transform.parent, false);
            clone.transform.position = source.transform.position + right * (SpawnSpacing * (i + 1));
            clone.transform.rotation = source.transform.rotation;
            Undo.RegisterCreatedObjectUndo(clone, "Add patient");

            // 3. Remove the single-patient flow so the copy is only a walking NPC.
            Remove<PatientBedsideFlow>(clone);
            Remove<NetworkedPatient>(clone);
            Remove<PatientAssessmentPanel>(clone);
            Remove<DoctorEvaluationPanel>(clone);
            Remove<StepActionPanel>(clone);
            Remove<TreatmentOrderSystem>(clone);

            foreach (var target in clone.GetComponentsInChildren<Target>(true))
            {
                if (target.gameObject != clone)
                    Object.DestroyImmediate(target.gameObject);
            }

            // 4. Configure identity, bed and auto-walk.
            var patient = clone.GetComponent<PatientAgent>();
            patient.patientName = "Patient " + (i + 2);
            patient.patientAge = 40 + i * 7;
            patient.patientCondition = i == 0 ? "Abdominal Pain" : i == 1 ? "Shortness of Breath" : "Dizziness";
            patient.patientBed = bedName.Replace("BedSpot_0", "Bed 0");
            patient.destination = bedGo.transform;
            patient.network = null;
            patient.exitSpot = source.exitSpot;
            patient.dischargeTarget = null;

            var walk = clone.GetComponent<AutoWalkToBed>();
            if (walk == null) walk = clone.AddComponent<AutoWalkToBed>();
            walk.delay = 0.8f * (i + 1);
            walk.bedOverride = bedGo.transform;

            created++;
        }

        EditorSceneManager.MarkSceneDirty(source.gameObject.scene);
        Debug.Log($"[AddThreePatients] Created {created} patient(s). " +
                  "Move BedSpot_06..08 to the real beds, then press Play.");
    }

    private static void Remove<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        if (c != null) Object.DestroyImmediate(c);
    }
}
#endif
