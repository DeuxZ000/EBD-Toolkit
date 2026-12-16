using System.Collections.Generic;
using System.Linq;
using Assets.Scripts;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Keeps the four patients as four independent flow instances.
/// Patient activation is driven by PatientSpawnScheduler; this coordinator only
/// fills in the per-patient references that used to be wired only for the first
/// patient (or only for the old global Target flow).
/// </summary>
public class PatientFlowCoordinator : MonoBehaviour
{
    public static PatientFlowCoordinator Instance { get; private set; }

    public static readonly List<PatientAgent> Patients = new List<PatientAgent>();

    private bool legacyButtonsHidden;
    private float nextWireTime;
    private PatientSpawnScheduler spawnScheduler;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<PatientFlowCoordinator>() != null) return;
        // Only the experiment scene has a TrialOverview flow page and patients.
        // Keep setup/practice/other scenes free of the concurrent-patient coordinator.
        if (FindObjectOfType<TrialOverview>(true) == null) return;
        if (FindObjectOfType<PatientAgent>(true) == null) return;
        var go = new GameObject("PatientFlowCoordinator");
        go.AddComponent<PatientFlowCoordinator>();
    }

    private void Awake()
    {
        Instance = this;
        RebuildPatientList();
        WireAll();

        // Ensure only the first patient is visible at scene load and make the
        // scheduler tick even if its legacy GameObject is not kept active.
        spawnScheduler = FindSpawnScheduler();
        if (spawnScheduler == null)
            spawnScheduler = gameObject.AddComponent<PatientSpawnScheduler>();
        spawnScheduler.ResetSchedule();
    }

    private static PatientSpawnScheduler FindSpawnScheduler()
    {
        if (PatientSpawnScheduler.Instance != null)
            return PatientSpawnScheduler.Instance;

        return Resources.FindObjectsOfTypeAll<PatientSpawnScheduler>()
            .FirstOrDefault(s => s != null && s.gameObject.scene.IsValid());
    }

    private void Start()
    {
        WireAll();
    }

    private void Update()
    {
        if (spawnScheduler == null)
            spawnScheduler = FindSpawnScheduler();
        if (spawnScheduler != null)
            spawnScheduler.Tick();

        if (Time.time < nextWireTime) return;
        nextWireTime = Time.time + 1f;
        WireAll();

        // TrialOverview is deactivated when the session starts, so its own
        // Update() can no longer detect that all patients are done.
        var overview = TrialOverview.Instance;
        if (overview != null && overview.SessionStarted && !overview.CompletionHandled &&
            AllPatientsComplete())
        {
            overview.CompleteSession();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Patients.Clear();
    }

    private void RebuildPatientList()
    {
        Patients.Clear();

        var all = Resources.FindObjectsOfTypeAll<PatientAgent>()
            .Where(p => p != null && p.gameObject.scene.IsValid())
            .OrderBy(PatientOrder)
            .ThenBy(p => p.name)
            .ToList();

        foreach (var patient in all)
        {
            if (!Patients.Contains(patient))
                Patients.Add(patient);
        }
    }

    private void WireAll()
    {
        if (Patients.Count == 0) RebuildPatientList();

        var targets = Resources.FindObjectsOfTypeAll<Target>()
            .Where(t => t != null && t.gameObject.scene.IsValid())
            .ToList();

        Target target1 = FindTarget(targets, 1);
        Target target2 = FindTarget(targets, 2);
        Target target3 = FindTarget(targets, 3);
        Target target4 = FindTarget(targets, 4);
        Target target5 = FindTarget(targets, 5);
        Target target6 = FindTarget(targets, 6);
        Target target7 = FindTarget(targets, 7);
        Target target8 = FindTarget(targets, 8, preferExit: true);
        Transform exit = target8 != null ? target8.transform : null;

        foreach (var patient in Patients)
        {
            if (patient == null) continue;

            // Patients 2-4 have a legacy AutoWalkToBed that would skip the
            // pickup step immediately at session start. The nurse now drives
            // every pickup through PatientInteraction/PatientAgent.
            var autoWalk = patient.GetComponent<AutoWalkToBed>();
            if (autoWalk != null) autoWalk.enabled = false;
            var bedside = patient.GetComponent<PatientBedsideFlow>();
            if (bedside != null) bedside.enabled = false;

            // Movement / interaction networking.
            var network = patient.GetComponent<NetworkedPatient>();
            if (network == null) network = patient.gameObject.AddComponent<NetworkedPatient>();
            network.patient = patient;
            patient.network = network;

            // Each patient needs its own step-4 and step-5 flow instances.
            var diagnostics = patient.GetComponent<DiagnosticsOrderSystem>();
            if (diagnostics == null) diagnostics = patient.gameObject.AddComponent<DiagnosticsOrderSystem>();

            var treatment = patient.GetComponent<TreatmentOrderSystem>();
            if (treatment == null) treatment = patient.gameObject.AddComponent<TreatmentOrderSystem>();

            // Per-patient PickUp / Discharge button above the patient's head.
            var interaction = patient.GetComponent<PatientInteraction>();
            if (interaction == null) interaction = patient.gameObject.AddComponent<PatientInteraction>();
            interaction.patient = patient;

            if (patient.dischargeTarget == null) patient.dischargeTarget = target8;
            if (patient.exitSpot == null) patient.exitSpot = exit;

            var assessment = patient.GetComponent<PatientAssessmentPanel>();
            if (assessment != null)
            {
                assessment.stepTarget = target2;
                assessment.patient = patient.transform;
                assessment.patientAgent = patient;
            }

            var doctor = patient.GetComponent<DoctorEvaluationPanel>();
            if (doctor != null)
            {
                doctor.stepTarget = target3;
                doctor.patient = patient.transform;
                doctor.patientAgent = patient;
            }

            var step = patient.GetComponent<StepActionPanel>();
            if (step != null)
            {
                step.step4 = target4;
                step.step5 = target5;
                step.step6 = target6;
                step.step7 = target7;
                step.patient = patient.transform;
                step.patientAgent = patient;
            }

            if (diagnostics != null)
            {
                diagnostics.step4Target = target4;
                diagnostics.patient = patient.transform;
                diagnostics.patientAgent = patient;
                diagnostics.doctorPanel = doctor;
            }

            if (treatment != null)
            {
                treatment.step5Target = target5;
                treatment.patient = patient.transform;
                treatment.patientAgent = patient;
            }
        }

        HideLegacyFlowButtons(targets);
    }

    private static Target FindTarget(List<Target> targets, int number, bool preferExit = false)
    {
        var matches = targets.Where(t => t.Number == number).ToList();
        if (matches.Count == 0) return null;
        if (preferExit)
        {
            var exit = matches.FirstOrDefault(t => t.name.IndexOf("9", System.StringComparison.Ordinal) >= 0);
            if (exit != null) return exit;
        }
        return matches[0];
    }

    private void HideLegacyFlowButtons(List<Target> targets)
    {
        if (!legacyButtonsHidden)
        {
            foreach (var button in Resources.FindObjectsOfTypeAll<Button>())
            {
                if (button == null || !button.gameObject.scene.IsValid()) continue;
                if (button.name == "PickUp Button" || button.name == "Discharge")
                    button.gameObject.SetActive(false);
            }
            legacyButtonsHidden = true;
        }

        // Target spheres stay in the scene as step markers, but the old shared buttons
        // must never become interactive again.
        foreach (var target in targets)
        {
            if (target == null) continue;
            if (target.interactionButton != null)
                target.interactionButton.gameObject.SetActive(false);
        }
    }

    public static bool AllPatientsComplete()
    {
        return Patients.Count > 0 && Patients.All(p => p != null && p.step > 8);
    }

    /// <summary>The nearest active patient currently on the given step, or null.</summary>
    public static PatientAgent NearestAtStep(int step, Vector3 from, float maxDistance = float.MaxValue)
    {
        PatientAgent best = null;
        var bestDistance = maxDistance;

        foreach (var patient in Patients)
        {
            if (patient == null || !patient.gameObject.activeInHierarchy || patient.step != step) continue;
            var distance = Vector3.Distance(patient.transform.position, from);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = patient;
            }
        }

        return best;
    }

    /// <summary>
    /// True only for the patient whose panel is currently open. The controller
    /// has a single fixed centre reticle, so only one patient panel can be open
    /// at a time.
    /// </summary>
    public static bool IsFocused(PatientAgent patient, bool skipOrderedTreatment = false)
    {
        if (patient == null) return false;

        var view = PatientViewModeController.Instance;
        if (view != null)
        {
            if (!view.IsPanelOpenFor(patient)) return false;
            if (skipOrderedTreatment)
            {
                var treatment = patient.GetComponent<TreatmentOrderSystem>();
                if (treatment != null && treatment.OrderSent) return false;
            }
            return true;
        }

        return false;
    }

    /// <summary>Stable English screen name used by interaction buttons and HUD.</summary>
    public static string PatientDisplayName(PatientAgent patient)
    {
        if (patient == null) return "Patient";
        var index = Patients.IndexOf(patient);
        return index >= 0 ? "Patient " + (index + 1) : patient.name;
    }

    private static int PatientOrder(PatientAgent patient)
    {
        var name = patient.name;
        var end = name.Length;
        var start = end;
        while (start > 0 && char.IsDigit(name[start - 1])) start--;
        if (start < end && int.TryParse(name.Substring(start), out var number))
            return number;
        return name == "Patient_NPC" ? 1 : 1000;
    }
}
