#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Copies the full patient flow (bedside flow + panels) from the source patient
/// (the one with PatientBedsideFlow) onto the other patient models. All copies
/// reference the SAME step targets, so the flow stays a single global process.
///
/// Run: Tools > Patients > Copy Flow To Clones
/// </summary>
public static class PatientFlowCopy
{
    [MenuItem("Tools/Patients/Copy Flow To Clones")]
    public static void Copy()
    {
        var agents = Object.FindObjectsOfType<PatientAgent>(true);

        PatientAgent src = null;
        foreach (var a in agents)
            if (a.GetComponent<PatientBedsideFlow>() != null) { src = a; break; }

        if (src == null) { Debug.LogError("[PatientFlowCopy] No source patient with PatientBedsideFlow."); return; }

        var srcPb = src.GetComponent<PatientBedsideFlow>();
        var srcNurse = src.GetComponent<PatientAssessmentPanel>();
        var srcDoc = src.GetComponent<DoctorEvaluationPanel>();
        var srcStep = src.GetComponent<StepActionPanel>();
        var srcTx = src.GetComponent<TreatmentOrderSystem>();

        var done = 0;
        foreach (var dst in agents)
        {
            if (dst == src) continue;
            if (dst.GetComponent<PatientBedsideFlow>() != null) continue;

            CopyComp<PatientBedsideFlow>(src, dst);
            CopyComp<PatientAssessmentPanel>(src, dst);
            CopyComp<DoctorEvaluationPanel>(src, dst);
            CopyComp<StepActionPanel>(src, dst);
            CopyComp<TreatmentOrderSystem>(src, dst);

            var root = dst.gameObject;

            var pb = root.GetComponent<PatientBedsideFlow>();
            if (pb != null) { pb.Patient = dst; pb.StepTarget = srcPb != null ? srcPb.StepTarget : null; pb.PlayerCamera = null; }

            var nurse = root.GetComponent<PatientAssessmentPanel>();
            if (nurse != null) { nurse.patient = root.transform; nurse.patientAgent = dst; nurse.stepTarget = srcNurse != null ? srcNurse.stepTarget : null; }

            var doc = root.GetComponent<DoctorEvaluationPanel>();
            if (doc != null) { doc.patient = root.transform; doc.patientAgent = dst; doc.stepTarget = srcDoc != null ? srcDoc.stepTarget : null; }

            var step = root.GetComponent<StepActionPanel>();
            if (step != null)
            {
                step.patient = root.transform; step.patientAgent = dst;
                step.step4 = srcStep != null ? srcStep.step4 : null;
                step.step5 = srcStep != null ? srcStep.step5 : null;
                step.step6 = srcStep != null ? srcStep.step6 : null;
                step.step7 = srcStep != null ? srcStep.step7 : null;
            }

            var tx = root.GetComponent<TreatmentOrderSystem>();
            if (tx != null) { tx.patient = root.transform; tx.patientAgent = dst; tx.step5Target = srcTx != null ? srcTx.step5Target : null; }

            dst.dischargeTarget = src.dischargeTarget;
            dst.network = null;
            done++;
        }

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log($"[PatientFlowCopy] Flow copied to {done} clone(s).");
    }

    private static void CopyComp<T>(PatientAgent src, PatientAgent dst) where T : Component
    {
        var s = src.GetComponent<T>();
        if (s == null || dst.GetComponent<T>() != null) return;
        UnityEditorInternal.ComponentUtility.CopyComponent(s);
        UnityEditorInternal.ComponentUtility.PasteComponentAsNew(dst.gameObject);
    }
}
#endif
