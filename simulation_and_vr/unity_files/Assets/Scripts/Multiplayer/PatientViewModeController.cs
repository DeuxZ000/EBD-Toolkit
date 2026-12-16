using Assets.Scripts;
using Ubiq.Avatars;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// First-person experiment interaction with a normal mouse pointer.
/// Left-click uses the UI buttons directly; hold the right mouse button to
/// rotate the view. A patient button opens that patient's own world-space panel.
/// </summary>
public class PatientViewModeController : MonoBehaviour
{
    public static PatientViewModeController Instance { get; private set; }
    public static bool IsSessionActive => Instance != null && Instance.sessionActive;

    [Header("Input")]
    public KeyCode closeKey = KeyCode.Tab;
    public float lookSensitivity = 2.2f;

    private PlayerMovement player;
    private MouseTracker mouseTracker;
    private Camera cam;
    private StandaloneInputModule[] inputModules;
    private bool sessionActive;
    private float pitch;
    private float nextCursorCheck;

    private PatientAgent openPatient;
    private int openStep = -1;

    public PatientAgent OpenPatient => openPatient;
    public int OpenStep => openStep;
    public Camera ActiveCamera => cam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<PatientViewModeController>() != null) return;
        if (FindObjectOfType<TrialOverview>(true) == null) return;
        if (FindObjectOfType<PatientAgent>(true) == null) return;

        var go = new GameObject("PatientViewModeController");
        go.AddComponent<PatientViewModeController>();
    }

    private void Awake()
    {
        Instance = this;
        ResolvePlayer();
        DisableCompetingCursor();
        DisableReticleClicker();
        SetInputModules(true);
        if (!sessionActive)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        SetOverviewDot(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SetInputModules(true);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        if (Time.unscaledTime >= nextCursorCheck)
        {
            nextCursorCheck = Time.unscaledTime + 1f;
            DisableCompetingCursor();
            DisableReticleClicker();
        }

        var overview = TrialOverview.Instance;
        var on = overview != null && overview.SessionStarted && !overview.CompletionHandled;

        if (on != sessionActive)
        {
            sessionActive = on;
            if (sessionActive) OnSessionStarted();
            else OnSessionEnded();
        }

        if (!sessionActive) return;

        ResolvePlayer();
        if (cam == null || !cam.isActiveAndEnabled)
        {
            cam = Camera.main;
            if (cam == null) return;
        }

        if (player != null && !player.enabled) player.enabled = true;
        if (mouseTracker != null && mouseTracker.enabled) mouseTracker.enabled = false;
        SetOverviewDot(false);
        SetInputModules(true);

        // While the cursor is free, left-click reaches UI buttons through the
        // normal EventSystem. Holding right mouse locks it only for view look.
        if (Input.GetMouseButton(1))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            LookAround(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        }
        else
        {
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;
        }

        if (openPatient != null)
        {
            if (!openPatient.gameObject.activeInHierarchy || openPatient.step > 8 || openPatient.step != openStep ||
                !CanOperateStep(openStep))
            {
                ClosePanel();
            }
            else if (openStep == 5 && IsDoctor() && IsOrderSent(openPatient))
            {
                ClosePanel();
            }
            else if (Input.GetKeyDown(closeKey) || Input.GetKeyDown(KeyCode.Escape))
            {
                ClosePanel();
            }
        }
    }

    // ---------------------------------------------------------------------
    // Session / cursor / camera
    // ---------------------------------------------------------------------

    private void OnSessionStarted()
    {
        ClosePanel();
        ResolvePlayer();
        if (cam != null)
        {
            var eulerX = cam.transform.localEulerAngles.x;
            pitch = eulerX > 180f ? eulerX - 360f : eulerX;
        }
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;
        if (player != null) player.enabled = true;
        if (mouseTracker != null) mouseTracker.enabled = false;
        SetOverviewDot(false);
        SetInputModules(true);
        DisableCompetingCursor();
        DisableReticleClicker();
    }

    private void OnSessionEnded()
    {
        ClosePanel();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (player != null) player.enabled = false;
        if (mouseTracker != null) mouseTracker.enabled = false;
        SetOverviewDot(false);
        SetInputModules(true);
    }

    private void ResolvePlayer()
    {
        // Prefer the active local avatar. The serialized TrialOverview.FPSController
        // can point at an inactive scene copy or prefab asset.
        if (player != null && !player.gameObject.activeInHierarchy)
            player = null;

        if (player == null)
        {
            var manager = AvatarManager.Find(this);
            if (manager != null && manager.LocalAvatar != null)
            {
                var movement = manager.LocalAvatar.GetComponentInChildren<PlayerMovement>(true);
                if (movement != null && movement.gameObject.activeInHierarchy)
                    player = movement;
            }
        }

        if (player == null && TrialOverview.Instance != null)
        {
            var fps = TrialOverview.Instance.FPSController;
            if (fps != null && fps.gameObject.scene.IsValid() &&
                fps.gameObject.activeInHierarchy)
                player = fps;
        }

        if (player == null) player = FindObjectOfType<PlayerMovement>();
        if (player != null && mouseTracker == null)
            mouseTracker = player.GetComponent<MouseTracker>() ?? FindObjectOfType<MouseTracker>();
        if (player != null && cam == null)
            cam = player.GetComponentInChildren<Camera>(true);
        if (cam == null) cam = Camera.main;
    }

    private void LookAround(float mouseX, float mouseY)
    {
        if (cam == null) return;

        if (player != null)
            player.transform.Rotate(0f, mouseX * lookSensitivity, 0f, Space.World);

        pitch -= mouseY * lookSensitivity;
        pitch = Mathf.Clamp(pitch, -80f, 80f);
        cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    // ---------------------------------------------------------------------
    // Panel lifecycle
    // ---------------------------------------------------------------------

    /// <summary>Opens the patient's current panel. Called from the patient button.</summary>
    public void OpenPanel(PatientAgent patient, int step)
    {
        if (!IsSessionActive || patient == null || patient.step != step) return;
        if (step < 2 || step > 7) return;
        if (!CanOperateStep(step)) return;

        if (step == 5)
        {
            var role = RoleManager.Instance;
            var treatment = patient.GetComponentInChildren<TreatmentOrderSystem>(true);
            if (treatment != null && role != null && role.RoleAssigned)
            {
                if (role.LocalRole == PlayerRole.Doctor && treatment.OrderSent) return;
                if (role.LocalRole == PlayerRole.Nurse && !treatment.CanAdministerNow) return;
            }
        }

        ClosePanel();
        openPatient = patient;
        openStep = step;
        SetPanelForced(patient, step, true);
    }

    public void ClosePanel()
    {
        if (openPatient != null && openStep >= 2 && openStep <= 7)
            SetPanelForced(openPatient, openStep, false);
        openPatient = null;
        openStep = -1;
    }

    public bool IsPanelOpenFor(PatientAgent patient)
    {
        return patient != null && openPatient == patient;
    }

    private static void SetPanelForced(PatientAgent patient, int step, bool show)
    {
        if (patient == null) return;

        switch (step)
        {
            case 2:
                var assessment = patient.GetComponentInChildren<PatientAssessmentPanel>(true);
                if (assessment != null) assessment.ForceShow(show);
                break;
            case 3:
                var doctor = patient.GetComponentInChildren<DoctorEvaluationPanel>(true);
                if (doctor != null) doctor.ForceShow(show);
                break;
            case 4:
                var diagnostics = patient.GetComponentInChildren<DiagnosticsOrderSystem>(true);
                if (diagnostics != null) diagnostics.ForceShow(show);
                break;
            case 5:
                var treatment = patient.GetComponentInChildren<TreatmentOrderSystem>(true);
                if (treatment != null) treatment.ForceShow(show);
                break;
            case 6:
            case 7:
                var stepPanel = patient.GetComponentInChildren<StepActionPanel>(true);
                if (stepPanel != null) stepPanel.ForceShow(show);
                break;
        }
    }

    // ---------------------------------------------------------------------
    // Role rules
    // ---------------------------------------------------------------------

    public static bool CanOperateStep(int step)
    {
        var role = RoleManager.Instance;
        if (role == null || !role.RoleAssigned) return true;
        if (role.LocalRole == PlayerRole.Coordinator) return false;

        switch (step)
        {
            case 1:
            case 2:
            case 4:
            case 8:
                return role.LocalRole == PlayerRole.Nurse;
            case 3:
            case 6:
            case 7:
                return role.LocalRole == PlayerRole.Doctor;
            case 5:
                return role.LocalRole == PlayerRole.Doctor || role.LocalRole == PlayerRole.Nurse;
            default:
                return true;
        }
    }

    private static bool IsDoctor()
    {
        var role = RoleManager.Instance;
        return role != null && role.RoleAssigned && role.LocalRole == PlayerRole.Doctor;
    }

    private static bool IsOrderSent(PatientAgent patient)
    {
        var treatment = patient != null ? patient.GetComponentInChildren<TreatmentOrderSystem>(true) : null;
        return treatment != null && treatment.OrderSent;
    }

    // ---------------------------------------------------------------------
    // UI / plumbing
    // ---------------------------------------------------------------------

    private void DisableCompetingCursor()
    {
        foreach (var cursor in FindObjectsOfType<MouseCursor>(true))
        {
            if (cursor == null) continue;
            cursor.enabled = false;
            cursor.gameObject.SetActive(false);
        }
    }

    private void DisableReticleClicker()
    {
        foreach (var clicker in FindObjectsOfType<ReticleClicker>(true))
            if (clicker != null) clicker.enabled = false;
    }

    private void SetOverviewDot(bool show)
    {
        if (TrialOverview.Instance != null && TrialOverview.Instance.interactionDot != null)
            TrialOverview.Instance.interactionDot.SetActive(show);
    }

    private void SetInputModules(bool enabled)
    {
        if (inputModules == null || inputModules.Length == 0)
            inputModules = FindObjectsOfType<StandaloneInputModule>(true);

        foreach (var module in inputModules)
        {
            if (module == null) continue;
            if (module.enabled != enabled) module.enabled = enabled;
        }
    }
}
