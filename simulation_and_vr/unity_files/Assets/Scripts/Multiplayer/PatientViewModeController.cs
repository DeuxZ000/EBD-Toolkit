using System.Collections.Generic;
using System.IO;
using Assets.Scripts;
using Ubiq.Avatars;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// First-person experiment interaction.
/// The interaction point is a small reticle fixed at screen centre; the mouse
/// rotates the view and the left button clicks what is under the reticle.
/// A patient button opens that patient's own world-space panel.
/// </summary>
public class PatientViewModeController : MonoBehaviour
{
    public static PatientViewModeController Instance { get; private set; }
    public static bool IsSessionActive => Instance != null && Instance.sessionActive;

    [Header("Input")]
    public KeyCode closeKey = KeyCode.Tab;
    public float lookSensitivity = 2.2f;

    private PlayerMovement player;
    private Camera cam;
    private GameObject hud;
    private GameObject reticle;
    private RectTransform reticleRect;
    private StandaloneInputModule[] inputModules;
    private bool sessionActive;
    private bool skipLookFrame;
    private float pitch;
    private float nextCursorCheck;
    private float nextDebugCapture;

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
        DisableMouseTrackers();
        SetInputModules(true);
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
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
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
            DisableMouseTrackers();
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
        SetOverviewDot(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (reticle != null && !reticle.activeSelf) reticle.SetActive(true);
        PlaceReticleAtViewCenter();

        var canDriveLook = player != null && cam != null &&
                           (cam.transform == player.transform || cam.transform.IsChildOf(player.transform));
        if (canDriveLook)
        {
            if (skipLookFrame)
            {
                skipLookFrame = false;
            }
            else
            {
                LookAround(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            }
        }
        else
        {
            // This scene runs its camera through the XR Origin rig and XR Device
            // Simulator. Do not overwrite that tracked head pose here; otherwise
            // the camera used for centre-click projection no longer matches the
            // rendered view.
            skipLookFrame = false;
        }

        // The pointer is fixed at the reticle (screen centre), so the standard
        // input module would keep its pointer at the last free-mouse position.
        // Disable it and invoke centre-screen UI directly instead.
        SetInputModules(false);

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

    private void LateUpdate()
    {
        if (!sessionActive || !Input.GetMouseButtonDown(0)) return;

        // Run after the XR head pose has been applied for the frame so the
        // centre-screen projection matches the picture the player sees.
        var consumed = ClickCenterUi();
        // TEMP: confirms whether the centre click reaches this controller.
        Debug.Log($"[PatientViewMode] Left click at centre (cursor={Cursor.lockState}, " +
                  $"panel={(openPatient != null)}, ui={consumed}, " +
                  $"player={(player != null ? player.name : "null")}, " +
                  $"cam={(cam != null ? cam.name : "null")})");
        if (!consumed)
        {
            CaptureClickDebug(openPatient != null ? "panel" : "patient");
            if (openPatient != null)
                ClickPanelButtonAtCenter();
            else
                ClickPatientInteractionAtCenter();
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
        LogCameraState();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        skipLookFrame = true;
        if (reticle != null) reticle.SetActive(true);
        if (player != null) player.enabled = true;
        DisableMouseTrackers();
        SetOverviewDot(false);
        SetInputModules(false);
        DisableCompetingCursor();
        DisableReticleClicker();
    }

    private void OnSessionEnded()
    {
        ClosePanel();
        skipLookFrame = false;
        if (reticle != null) reticle.SetActive(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (player != null) player.enabled = false;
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

        // The panels and event raycasts all work off Main Camera. Prefer that
        // same camera here, then fall back to a camera under the player.
        if (cam == null) cam = Camera.main;
        if (cam == null && player != null)
            cam = player.GetComponentInChildren<Camera>(true);
        // Once the camera exists, its owning PlayerMovement is the authoritative
        // yaw target even when the earlier avatar lookup found nothing.
        if (cam != null)
        {
            var cameraPlayer = cam.GetComponentInParent<PlayerMovement>();
            if (cameraPlayer != null && cameraPlayer.gameObject.activeInHierarchy)
                player = cameraPlayer;
        }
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

    private Vector2 GetViewCenter()
    {
        if (cam == null)
            return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        var point = cam.ViewportToScreenPoint(new Vector3(0.5f, 0.5f, 0f));
        return new Vector2(point.x, point.y);
    }

    private void PlaceReticleAtViewCenter()
    {
        if (reticleRect == null) return;
        var center = GetViewCenter();
        var parent = reticleRect.parent as RectTransform;
        if (parent != null &&
            RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, center, null, out var worldPoint))
        {
            reticleRect.position = worldPoint;
        }
        else
        {
            reticleRect.position = new Vector3(center.x, center.y, reticleRect.position.z);
        }
    }

    private void LogCameraState()
    {
        var main = Camera.main;
        Debug.Log($"[PatientViewMode] Camera check: cam={(cam != null ? cam.name : "null")} " +
                  $"tag={(cam != null ? cam.tag : "-")} depth={(cam != null ? cam.depth : 0)} " +
                  $"rect={(cam != null ? cam.rect.ToString() : "-")} main={(main != null ? main.name : "null")} " +
                  $"display={(cam != null ? cam.targetDisplay : -1)} " +
                  $"editorGameViewTarget={Display.activeEditorGameViewTarget} " +
                  $"player={(player != null ? player.name : "null")}");

        var all = Camera.allCameras;
        var text = "";
        foreach (var c in all)
        {
            if (c == null) continue;
            text += $"{c.name}[d{c.depth},tag={c.tag},rect={c.rect}] ";
        }
        Debug.Log($"[PatientViewMode] Active cameras ({all.Length}): {text}");

        foreach (var movement in FindObjectsOfType<PlayerMovement>(true))
        {
            if (movement == null) continue;
            Debug.Log($"[PatientViewMode] PlayerMovement: {movement.name} " +
                      $"active={movement.gameObject.activeInHierarchy} enabled={movement.enabled} " +
                      $"sceneValid={movement.gameObject.scene.IsValid()}");
        }

        if (cam != null)
        {
            var chain = "";
            for (var t = cam.transform; t != null; t = t.parent)
            {
                var names = "";
                foreach (var component in t.GetComponents<Component>())
                {
                    if (component == null) continue;
                    names += component.GetType().Name + ",";
                }
                chain += $"{t.name}({names}) <- ";
            }
            Debug.Log($"[PatientViewMode] Camera hierarchy: {chain}");
        }
    }

    // ---------------------------------------------------------------------
    // Centre-reticle UI interaction
    // ---------------------------------------------------------------------

    private bool ClickCenterUi()
    {
        var center = GetViewCenter();
        var rayHits = 0;
        var rayTop = "none";

        if (EventSystem.current != null)
        {
            var eventData = new PointerEventData(EventSystem.current) { position = center };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);
            rayHits = results.Count;
            if (rayHits > 0 && results[0].gameObject != null)
                rayTop = results[0].gameObject.name;

            foreach (var hit in results)
            {
                if (hit.gameObject == null) continue;
                var button = hit.gameObject.GetComponentInParent<Button>();
                if (button == null || !button.IsInteractable() || !button.gameObject.activeInHierarchy) continue;
                Debug.Log($"[PatientViewMode] Centre UI click: {button.name} ({button.transform.root.name})");
                button.onClick.Invoke();
                return true;
            }
        }
        else
        {
            rayTop = "no EventSystem";
        }

        // Exact centre fallback for the brief frames where a world-space canvas
        // misses the EventSystem raycast while its camera or layout is updating.
        foreach (var button in FindObjectsOfType<Button>(true))
        {
            if (button == null || !button.IsInteractable() || !button.gameObject.activeInHierarchy) continue;
            if (!(button.transform is RectTransform rect)) continue;

            var canvas = button.GetComponentInParent<Canvas>();
            // The reticle belongs to the player's active camera. Use that same
            // camera for the rect fallback even if a world canvas still holds a
            // stale worldCamera reference.
            var eventCamera = cam;
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                eventCamera = null;

            if (!RectTransformUtility.RectangleContainsScreenPoint(rect, center, eventCamera)) continue;
            button.onClick.Invoke();
            return true;
        }

        Debug.Log($"[PatientViewMode] Centre UI miss (rayHits={rayHits}, top={rayTop})");
        return false;
    }

    private void CaptureClickDebug(string kind)
    {
        if (Time.unscaledTime < nextDebugCapture) return;
        nextDebugCapture = Time.unscaledTime + 1f;

        var projectDir = Directory.GetParent(Application.dataPath)?.FullName;
        if (string.IsNullOrEmpty(projectDir)) return;
        var path = Path.Combine(projectDir, $"click_debug_{kind}.png");
        ScreenCapture.CaptureScreenshot(path);
        Debug.Log($"[PatientViewMode] Debug screenshot: {path}");
    }

    private void ClickPanelButtonAtCenter()
    {
        if (cam == null) return;
        var center = GetViewCenter();
        Button nearest = null;
        Button nearestAny = null;
        var nearestDistance = Mathf.Max(200f, Screen.height * 0.30f);
        var nearestAnyDistance = float.MaxValue;
        var panelButtonCount = 0;
        var enabledCount = 0;
        var interactablePropCount = 0;
        var isInteractableCount = 0;
        var inFrontCount = 0;
        var sample = "";

        foreach (var button in FindObjectsOfType<Button>(true))
        {
            if (button == null || !button.gameObject.activeInHierarchy) continue;
            if (button.GetComponentInParent<PatientInteraction>() != null) continue;
            var canvas = button.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace) continue;
            // Panel canvases are order 800; the camera-attached top HUD is 700.
            if (canvas.sortingOrder < 800) continue;
            panelButtonCount++;
            if (button.enabled) enabledCount++;
            if (button.interactable) interactablePropCount++;
            var canInteract = button.IsInteractable();
            if (canInteract) isInteractableCount++;

            var projected = cam.WorldToScreenPoint(button.transform.position);
            if (projected.z > 0f) inFrontCount++;
            if (sample.Length == 0)
            {
                var group = button.GetComponentInParent<CanvasGroup>();
                sample = $"{button.name}(canvas={canvas.name}, order={canvas.sortingOrder}, " +
                         $"enabled={button.enabled}, prop={button.interactable}, " +
                         $"can={canInteract}, group={(group != null ? group.interactable.ToString() : "none")}, " +
                         $"z={projected.z:F2}, screen=({projected.x:F0},{projected.y:F0}))";
            }

            if (!canInteract || projected.z <= 0f) continue;
            var distance = Vector2.Distance(center, new Vector2(projected.x, projected.y));
            if (distance < nearestAnyDistance)
            {
                nearestAnyDistance = distance;
                nearestAny = button;
            }
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = button;
        }

        if (nearest != null)
        {
            Debug.Log($"[PatientViewMode] Panel assist click: {nearest.name} ({nearestDistance:F0}px)");
            nearest.onClick.Invoke();
        }
        else if (nearestAny != null)
        {
            Debug.Log($"[PatientViewMode] Panel assist miss: nearest {nearestAny.name} at {nearestAnyDistance:F0}px " +
                      $"(buttons={panelButtonCount}, enabled={enabledCount}, prop={interactablePropCount}, " +
                      $"can={isInteractableCount}, front={inFrontCount}, sample={sample})");
        }
        else
        {
            Debug.Log($"[PatientViewMode] Panel assist miss: no usable panel button " +
                      $"(buttons={panelButtonCount}, enabled={enabledCount}, prop={interactablePropCount}, " +
                      $"can={isInteractableCount}, front={inFrontCount}, sample={sample})");
        }
    }

    private void ClickPatientInteractionAtCenter()
    {
        if (cam == null) return;
        var center = GetViewCenter();

        foreach (var interaction in FindObjectsOfType<PatientInteraction>(true))
        {
            if (interaction == null || !interaction.IsCurrentlyShown) continue;
            if (!interaction.IsButtonPointedAt(center, cam)) continue;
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
                Debug.Log($"[PatientViewMode] Patient body click: {hit.collider.name}");
                interaction.OnClick();
                return;
            }
        }

        PatientInteraction nearest = null;
        PatientInteraction nearestAny = null;
        var nearestDistance = Mathf.Max(300f, Screen.height * 0.45f);
        var nearestAnyDistance = float.MaxValue;
        foreach (var candidate in FindObjectsOfType<PatientInteraction>(true))
        {
            if (candidate == null || !candidate.IsCurrentlyShown) continue;
            var distance = candidate.ScreenDistanceTo(center, cam);
            if (distance < nearestAnyDistance)
            {
                nearestAnyDistance = distance;
                nearestAny = candidate;
            }
            if (distance >= nearestDistance) continue;
            nearestDistance = distance;
            nearest = candidate;
        }
        if (nearest != null)
        {
            Debug.Log($"[PatientViewMode] Patient assist click: {nearest.name} ({nearestDistance:F0}px)");
            nearest.OnClick();
            return;
        }
        if (nearestAny != null)
            Debug.Log($"[PatientViewMode] Patient assist miss: nearest {nearestAny.name} at {nearestAnyDistance:F0}px");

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
            Debug.Log($"[PatientViewMode] Patient close-range click: {closeNearest.name} ({closeDistance:F2}m)");
            closeNearest.OnClick();
        }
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
        rrt.sizeDelta = new Vector2(12f, 12f);
        reticleRect = rrt;

        var dotSprite = CreateReticleSprite();
        AddReticleDot(reticle.transform, "Halo", dotSprite, new Vector2(12f, 12f), new Color(0f, 0f, 0f, 0.65f), true);
        AddReticleDot(reticle.transform, "Dot", dotSprite, new Vector2(6f, 6f), Color.white, false);

        hud = root;
        reticle.SetActive(false);
    }

    private static Sprite CreateReticleSprite()
    {
        const int size = 32;
        const int samples = 4;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ReticleDot",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        var pixels = new Color32[size * size];
        float radius = size * 0.5f - 1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int inside = 0;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float px = x + (sx + 0.5f) / samples - size * 0.5f;
                        float py = y + (sy + 0.5f) / samples - size * 0.5f;
                        if (px * px + py * py <= radius * radius) inside++;
                    }
                }
                pixels[y * size + x] = new Color32(255, 255, 255,
                    (byte)Mathf.RoundToInt(255f * inside / (samples * samples)));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "ReticleDot";
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    private static void AddReticleDot(
        Transform parent,
        string name,
        Sprite sprite,
        Vector2 size,
        Color color,
        bool fillParent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        if (fillParent)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        else
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
        }

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
    }

    private void DisableMouseTrackers()
    {
        foreach (var tracker in FindObjectsOfType<MouseTracker>(true))
            if (tracker != null) tracker.enabled = false;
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
