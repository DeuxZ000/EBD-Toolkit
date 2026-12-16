using UnityEngine;
using UnityEngine.AI;
using TMPro;

public class PatientAgent : MonoBehaviour, ITrialResettable
{
    [Header("Patient Info")]
    public string patientName = "John Doe";
    public int patientAge = 45;
    public string patientCondition = "Chest Pain";
    public string patientBed = "Bed 05";

    [Tooltip("Per-patient current step (1..8). Each patient advances independently.")]
    [HideInInspector] public int step = 1;

    [Header("UI")]
    public GameObject infoPanel;
    public TextMeshProUGUI infoNameText;
    public TextMeshProUGUI infoAgeText;
    public TextMeshProUGUI infoConditionText;
    public TextMeshProUGUI infoBedText;

    [Header("Movement")]
    public NavMeshAgent agent;
    public Transform destination;

    [Header("Discharge / Escort")]
    [Tooltip("Where the patient walks to after discharge.")]
    public Transform exitSpot;
    [Tooltip("Step Target completed once the patient has reached the exit.")]
    public Target dischargeTarget;

    private System.Action onArriveCallback;

    [Header("Interaction")]
    public float interactDistance = 3f;
    public TextMeshProUGUI promptText;

    [Header("Facing")]
    [Tooltip("After arriving, the patient turns to face this transform. Leave empty to face the player camera.")]
    public Transform faceTarget;

    [Header("Animation")]
    [Tooltip("Animator that drives the walk/idle states through a float parameter set to the agent's speed.")]
    public Animator animator;
    public string speedParameter = "Speed";

    [Header("Networking")]
    [Tooltip("Optional. When set, interact/discharge commands are broadcast to all clients so every patient copy moves together.")]
    public NetworkedPatient network;

    public bool HasReachedDestination { get; private set; }
    public bool HasStartedMoving { get; private set; }

    private bool playerNear;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private Transform bedDestination;
    private bool initialized;

    private void Awake()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
        bedDestination = destination;
        initialized = true;
    }

    void Start()
    {
        if (infoPanel != null) infoPanel.SetActive(false);
        if (agent != null) agent.enabled = false;
        RefreshInfoPanel();
    }

    void Update()
    {
        UpdateAnimation();

        if (Camera.main == null) return;

        float dist = Vector3.Distance(transform.position, Camera.main.transform.position);
        bool wasNear = playerNear;
        playerNear = dist <= interactDistance;

        if (promptText != null)
        {
            if (playerNear && !wasNear)
                promptText.gameObject.SetActive(true);
            else if (!playerNear && wasNear)
                promptText.gameObject.SetActive(false);
        }

        if (HasReachedDestination) return;

        if (HasStartedMoving && agent != null && agent.enabled && !agent.pathPending && agent.hasPath)
        {
            if (agent.remainingDistance <= agent.stoppingDistance + 0.5f)
            {
                HasReachedDestination = true;
                HasStartedMoving = false;
                agent.enabled = false;
                FaceViewer();
                Debug.Log($"[PatientAgent] {patientName} reached {destination?.name}");

                // Step 1 (Pick up / walk to bed) is a real flow step now.
                if (step == 1) CompleteStep(1);

                var callback = onArriveCallback;
                onArriveCallback = null;
                callback?.Invoke();
            }
        }
    }

    /// <summary>
    /// Moves the patient to any target and (optionally) runs a callback on arrival.
    /// Unlike Interact(), this can be called multiple times.
    /// </summary>
    public void MoveTo(Transform target, System.Action onArrive = null)
    {
        if (target == null || agent == null)
        {
            Debug.LogWarning("[PatientAgent] MoveTo: target or agent missing.");
            return;
        }

        destination = target;
        HasReachedDestination = false;
        HasStartedMoving = true;
        onArriveCallback = onArrive;

        agent.enabled = true;
        if (!agent.isOnNavMesh && !agent.Warp(transform.position))
        {
            HasStartedMoving = false;
            onArriveCallback = null;
            Debug.LogWarning("[PatientAgent] MoveTo: not on NavMesh.");
            return;
        }
        agent.SetDestination(target.position);
    }

    /// <summary>
    /// Sends the patient to the exit; when it arrives, the discharge step Target is completed.
    /// </summary>
    public void DischargeToExit()
    {
        if (step != 8 || HasStartedMoving) return;

        var role = RoleManager.Instance;
        if (role != null && role.RoleAssigned && role.LocalRole != PlayerRole.Nurse)
        {
            Debug.LogWarning("[PatientAgent] Only the nurse can escort the patient to the exit.");
            return;
        }

        if (network != null)
        {
            network.RequestDischarge();
            return;
        }

        DischargeToExitLocal();
    }

    /// <summary>
    /// Local-only discharge movement. Called on every client when the command is broadcast.
    /// </summary>
    public void DischargeToExitLocal()
    {
        if (step != 8 || HasStartedMoving) return;

        var exit = exitSpot != null ? exitSpot : (dischargeTarget != null ? dischargeTarget.transform : null);
        if (exit == null)
        {
            Debug.LogWarning("[PatientAgent] DischargeToExit: exitSpot not set; completing immediately.");
            CompleteStep(8);
            return;
        }

        Debug.Log("[PatientAgent] Discharging: escorting patient to exit.");
        MoveTo(exit, () => CompleteStep(8));
    }

    private void UpdateAnimation()
    {
        if (animator == null) return;

        var speed = (agent != null && agent.enabled) ? agent.velocity.magnitude : 0f;
        animator.SetFloat(speedParameter, speed);
    }

    private void FaceViewer()
    {
        var t = faceTarget != null ? faceTarget : (Camera.main != null ? Camera.main.transform : null);
        if (t == null) return;

        var dir = t.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(dir);
    }

    public void Interact()
    {
        if (step != 1 || HasStartedMoving) return;

        if (network != null)
        {
            network.RequestInteract();
            return;
        }

        InteractLocal();
    }

    /// <summary>
    /// Local-only "go to bed" movement. Called on every client when the command is broadcast.
    /// </summary>
    public void InteractLocal()
    {
        if (step != 1 || HasStartedMoving) return;

        var bed = bedDestination != null ? bedDestination : destination;
        Debug.Log($"[PatientAgent] Interact() called. HasStartedMoving={HasStartedMoving} agent={agent?.name ?? "NULL"} dest={bed?.name ?? "NULL"}");
        if (agent != null && bed != null)
        {
            MoveTo(bed);
            Debug.Log($"[PatientAgent] {patientName} moving to {bed.name} at {bed.position}");
        }
        else
        {
            // Leave the pickup action retryable instead of hiding the button while
            // the patient is still standing at the entrance.
            HasStartedMoving = false;
            Debug.LogWarning($"[PatientAgent] Cannot move: agent={agent != null} destination={destination != null}");
        }
    }

    /// <summary>
    /// Advances this patient's own step. Only panel/step code should call this.
    /// The network path broadcasts the new step so every client keeps the same progress.
    /// </summary>
    public void CompleteStep(int expectedStep)
    {
        if (step != expectedStep) return;

        var nextStep = expectedStep + 1;
        if (network != null)
        {
            network.RequestCompleteStep(nextStep);
            return;
        }

        ApplyStep(nextStep);
    }

    /// <summary>Applies a step received locally or from the network. Never moves backwards.</summary>
    public void ApplyStep(int newStep)
    {
        if (newStep <= step) return;
        step = newStep;
        Debug.Log($"[PatientAgent] {patientName} step -> {step}");
    }

    public void ShowInfo()
    {
        if (infoPanel != null) infoPanel.SetActive(true);
        RefreshInfoPanel();
    }

    public void HideInfo()
    {
        if (infoPanel != null) infoPanel.SetActive(false);
    }

    private void RefreshInfoPanel()
    {
        if (infoNameText != null) infoNameText.text = patientName;
        if (infoAgeText != null) infoAgeText.text = $"Age: {patientAge}";
        if (infoConditionText != null) infoConditionText.text = $"Condition: {patientCondition}";
        if (infoBedText != null) infoBedText.text = $"Bed: {patientBed}";
    }

    public void ResetTrial()
    {
        HasReachedDestination = false;
        HasStartedMoving = false;
        onArriveCallback = null;
        step = 1;
        if (agent != null) agent.enabled = false;

        // A patient that has not been spawned yet has not run Awake(), so its
        // captured start position does not exist yet. Do not move it to the
        // default Vector3.zero while resetting the scene.
        if (!initialized)
        {
            if (infoPanel != null) infoPanel.SetActive(false);
            return;
        }

        if (bedDestination != null) destination = bedDestination;
        transform.SetPositionAndRotation(startPosition, startRotation);
        if (infoPanel != null) infoPanel.SetActive(false);
    }
}
