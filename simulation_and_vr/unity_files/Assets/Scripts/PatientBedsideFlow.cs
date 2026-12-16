using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Two-step bedside flow (option B):
///   1. While step 2 is the active trial and the player is near the patient,
///      a "View Patient Info" button appears.
///   2. Clicking it shows the patient info panel and swaps to a "Confirm" button.
///   3. Clicking Confirm completes step 2, which advances the experiment to step 3.
/// Place this on the patient (or the step-2 target) and wire the fields in the Inspector.
/// </summary>
public class PatientBedsideFlow : MonoBehaviour
{
    [Tooltip("The patient whose info is shown. Defaults to a PatientAgent on this object or its children.")]
    public PatientAgent Patient;

    [Tooltip("The Target of step 2 ('Escort patient to their bed and assist them'). Its requireInteraction must be true.")]
    public Target StepTarget;

    [Tooltip("UI button that shows the patient info.")]
    public Button ViewInfoButton;

    [Tooltip("UI button that confirms and advances to the next step.")]
    public Button ConfirmButton;

    [Tooltip("How close (metres) the player must be to the patient for the buttons to appear.")]
    public float InteractDistance = 3f;

    [Tooltip("Player camera used for the distance check. Defaults to Camera.main.")]
    public Transform PlayerCamera;

    private bool infoShown;

    private void Awake()
    {
        if (Patient == null) Patient = GetComponentInChildren<PatientAgent>();
        if (Patient == null) Patient = GetComponentInParent<PatientAgent>();
        if (StepTarget == null) StepTarget = GetComponentInChildren<Target>();
        if (PlayerCamera == null && Camera.main != null) PlayerCamera = Camera.main.transform;
    }

    private void Start()
    {
        if (ViewInfoButton != null) ViewInfoButton.onClick.AddListener(OnViewInfo);
        if (ConfirmButton != null) ConfirmButton.onClick.AddListener(OnConfirm);
        HideAll();
    }

    private void OnDestroy()
    {
        if (ViewInfoButton != null) ViewInfoButton.onClick.RemoveListener(OnViewInfo);
        if (ConfirmButton != null) ConfirmButton.onClick.RemoveListener(OnConfirm);
    }

    private void Update()
    {
        var isStep2 = StepTarget != null && Patient != null && Patient.step == StepTarget.Number;
        if (!isStep2)
        {
            if (infoShown && Patient != null) Patient.HideInfo();
            HideAll();
            return;
        }

        // Keep the info panel hidden until the player clicks "View Patient Info".
        if (!infoShown && Patient != null) Patient.HideInfo();

        var cam = PlayerCamera != null ? PlayerCamera : (Camera.main != null ? Camera.main.transform : null);
        var anchor = StepTarget != null ? StepTarget.transform.position : transform.position;
        var near = cam != null && Vector3.Distance(anchor, cam.position) <= InteractDistance;

        if (ViewInfoButton != null)
            ViewInfoButton.gameObject.SetActive(near && !infoShown);

        if (!near && infoShown)
        {
            if (Patient != null) Patient.HideInfo();
            infoShown = false;
            if (ConfirmButton != null) ConfirmButton.gameObject.SetActive(false);
        }
    }

    private void OnViewInfo()
    {
        infoShown = true;
        if (Patient != null) Patient.ShowInfo();
        if (ViewInfoButton != null) ViewInfoButton.gameObject.SetActive(false);
        if (ConfirmButton != null) ConfirmButton.gameObject.SetActive(true);
    }

    private void OnConfirm()
    {
        if (Patient != null) Patient.HideInfo();
        HideAll();
        if (StepTarget != null && Patient != null)
            Patient.CompleteStep(StepTarget.Number);
    }

    private void HideAll()
    {
        infoShown = false;
        if (ViewInfoButton != null) ViewInfoButton.gameObject.SetActive(false);
        if (ConfirmButton != null) ConfirmButton.gameObject.SetActive(false);
    }
}
