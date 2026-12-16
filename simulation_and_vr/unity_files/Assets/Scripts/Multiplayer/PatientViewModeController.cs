using System.Collections.Generic;
using Assets.Scripts;
using TMPro;
using Ubiq.Avatars;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// First-person experiment interaction.
/// The pointer is the reticle fixed at screen centre; the mouse only rotates
/// the view and the left button clicks what is under the reticle. A patient
/// button opens that patient's own world-space panel.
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
    private GameObject hud;
    private GameObject reticle;
    private StandaloneInputModule[] inputModules;
    private bool sessionActive;
    private bool reticleVisible;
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
        BuildHud();
        DisableCompetingCursor();
        DisableReticleClicker();
        if (!sessionActive)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        if (reticle != null) reticle.SetActive(false);
        SetOverviewDot(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (hud != null) Destroy(hud);
        SetInputModules(true);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        if (Time.unscaledTime >= nextCursorCheck)
        {
            nextCursorCheck = Time.unscaledTime + 1f;
            DisableCompetingCursor();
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
        if (reticle != null && reticle.activeSelf != reticleVisible) reticle.SetActive(reticleVisible);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SetOverviewDot(false);

        // The pointer is fixed at the reticle (screen centre), so the standard
        // input module would keep its own pointer at the last free-mouse
        // position. Disable it and invoke centre-screen UI directly instead.
        SetInputModules(false);

        LookAround(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));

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

        // The pointer is fixed at the reticle (screen centre). Do the UI
        // raycast ourselves so a locked mouse position or a disabled input
        // module can never redirect or swallow the click.
        if (Input.GetMouseButtonDown(0))
        {
            var consumed = ClickCenterUi();
            if (!consumed && openPatient == null)
            {
                Debug.Log($"[PatientViewMode] MouseDown cursor={Cursor.lockState} " +
                          $"pointer={Input.mousePosition} cam={(cam != null)}");
                ClickPatientInteractionAtCenter();
            }
        }
    }

    // ---------------------------------------------------------------------
    // Session / cursor / camera
    // ---------------------------------------------------------------------

    private void OnSessionStarted()
    {
        ClosePanel();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        reticleVisible = true;
        if (reticle != null) reticle.SetActive(true);
        if (player != null) player.enabled = true;
        if (mouseTracker != null) mouseTracker.enabled = false;
        SetOverviewDot(false);
        SetInputModules(false);
        DisableCompetingCursor();
        DisableReticleClicker();
        ResolvePlayer();
    }

    private void OnSessionEnded()
    {
        ClosePanel();
        reticleVisible = false;
        if (reticle != null) reticle.SetActive(false);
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
    // Centre-reticle UI interaction
    // ---------------------------------------------------------------------

    private void ClickPatientInteractionAtCenter()
    {
        if (cam == null) return;
        var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        foreach (var interaction in FindObjectsOfType<PatientInteraction>(true))
        {
            if (interaction == null) continue;
            if (!interaction.IsButtonPointedAt(center, cam)) continue;
            Debug.Log($"[PatientViewMode] Direct centre click on {interaction.name}");
            interaction.OnClick();
            return;
        }

        if (Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 8f,
                ~0, QueryTriggerInteraction.Collide))
        {
            var interaction = hit.collider.GetComponentInParent<PatientInteraction>();
            if (interaction == null)
            {
                var patient = hit.collider.GetComponentInParent<PatientAgent>();
                if (patient != null) interaction = patient.GetComponent<PatientInteraction>();
            }
            if (interaction != null && interaction.IsCurrentlyShown)
            {
                Debug.Log($"[PatientViewMode] Centre body click on {hit.collider.name} -> {interaction.name}");
                interaction.OnClick();
                return;
            }
        }

        PatientInteraction nearest = null;
        var nearestDistance = Mathf.Max(220f, Screen.height * 0.35f);
        foreach (var candidate in FindObjectsOfType<PatientInteraction>(true))
        {
            if (candidate == null || !candidate.IsCurrentlyShown) continue;
            var distance = candidate.ScreenDistanceTo(center, cam);
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = candidate;
        }
        if (nearest != null)
        {
            Debug.Log($"[PatientViewMode] Aim-assist click on {nearest.name} ({nearestDistance:F0}px from centre)");
            nearest.OnClick();
            return;
        }

        // Very close to the patient the world button can project off-screen.
        // Allow the click when exactly one visible interaction is within reach.
        PatientInteraction closeNearest = null;
        var closeDistance = float.MaxValue;
        var closeCount = 0;
        foreach (var candidate in FindObjectsOfType<PatientInteraction>(true))
        {
            if (candidate == null || !candidate.IsCurrentlyShown) continue;
            var distance = Vector3.Distance(cam.transform.position, candidate.transform.position);
            if (distance > 1.5f) continue;
            closeCount++;
            if (distance < closeDistance)
            {
                closeDistance = distance;
                closeNearest = candidate;
            }
        }
        if (closeNearest != null && closeCount == 1)
        {
            Debug.Log($"[PatientViewMode] Close-range fallback click on {closeNearest.name} ({closeDistance:F2}m)");
            closeNearest.OnClick();
            return;
        }

        foreach (var interaction in FindObjectsOfType<PatientInteraction>(true))
        {
            if (interaction == null) continue;
            Debug.Log($"[PatientViewMode] Click miss {interaction.DebugState(cam, center)}");
        }
    }

    private void LogCenterRaycast()
    {
        if (EventSystem.current == null) return;
        var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        var eventData = new PointerEventData(EventSystem.current) { position = center };
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(eventData, results);
        Debug.Log($"[PatientViewMode] CenterRay hits={results.Count}");
        foreach (var hit in results)
            Debug.Log($"[PatientViewMode] CenterRay hit {hit.gameObject.name}");
    }

    private bool ClickCenterUi()
    {
        var center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        if (EventSystem.current != null)
        {
            var eventData = new PointerEventData(EventSystem.current) { position = center };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);

            foreach (var hit in results)
            {
                if (hit.gameObject == null) continue;
                var button = hit.gameObject.GetComponentInParent<Button>();
                if (button == null || !button.IsInteractable() || !button.gameObject.activeInHierarchy) continue;
                button.onClick.Invoke();
                return true;
            }
        }

        // Last-resort fallback: the world-space canvases can briefly miss a
        // raycast while their camera or layout is being rebuilt. The rect test
        // keeps the reticle usable without relying on a moving mouse cursor.
        foreach (var button in FindObjectsOfType<Button>(true))
        {
            if (button == null || !button.IsInteractable() || !button.gameObject.activeInHierarchy) continue;
            if (button.GetComponentInParent<PatientInteraction>() != null) continue;
            if (!(button.transform is RectTransform rect)) continue;

            var canvas = button.GetComponentInParent<Canvas>();
            var eventCamera = cam;
            if (canvas != null)
            {
                if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                    eventCamera = null;
                else if (canvas.worldCamera != null)
                    eventCamera = canvas.worldCamera;
            }

            if (!RectTransformUtility.RectangleContainsScreenPoint(rect, center, eventCamera)) continue;
            button.onClick.Invoke();
            return true;
        }

        return false;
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

    private void BuildHud()
    {
        var root = new GameObject("PatientViewHud", typeof(RectTransform), typeof(Canvas));
        root.layer = 5;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        reticle = new GameObject("Reticle", typeof(RectTransform));
        reticle.layer = 5;
        reticle.transform.SetParent(root.transform, false);
        var rrt = reticle.GetComponent<RectTransform>();
        rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
        rrt.pivot = new Vector2(0.5f, 0.5f);
        rrt.sizeDelta = new Vector2(48f, 48f);

        var reticleText = reticle.AddComponent<TextMeshProUGUI>();
        reticleText.font = TMP_Settings.defaultFontAsset;
        reticleText.fontSize = 30f;
        reticleText.alignment = TextAlignmentOptions.Center;
        reticleText.color = new Color(1f, 0.95f, 0.7f, 1f);
        reticleText.text = "+";
        reticleText.raycastTarget = false;

        hud = root;
        reticle.SetActive(false);
    }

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
