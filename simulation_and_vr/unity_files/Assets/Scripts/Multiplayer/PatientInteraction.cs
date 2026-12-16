using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A per-patient world-space action button. Step 1 picks the patient up,
/// step 8 sends them out, and steps 2-7 open that patient's own panel. The
/// button only shows while the patient is at the bedside and the viewer has the
/// matching role. All UI is in English.
/// </summary>
public class PatientInteraction : MonoBehaviour, ITrialResettable
{
    [Tooltip("The patient this button belongs to.")]
    public PatientAgent patient;

    [Tooltip("How close the player must be to see the button.")]
    public float showDistance = 3f;

    [Tooltip("Height above the patient's feet. Chest/waist height, in front of the model.")]
    public float buttonHeight = 1.05f;

    [Tooltip("Distance in front of the patient's center so the button never sits inside the body mesh.")]
    public float buttonForward = 0.45f;

    [Tooltip("Optional keyboard fallback for desktop/XR simulator. None: desktop uses the first-person controller instead.")]
    public KeyCode fallbackKey = KeyCode.None;

    private Camera cam;
    private Canvas canvas;
    private GameObject root;
    private RectTransform buttonRect;
    private Button button;
    private TMP_Text label;
    private bool built;
    private bool invoked;
    private int lastStep = -1;

    private void Awake()
    {
        if (patient == null) patient = GetComponent<PatientAgent>();
    }

    private void Start()
    {
        Build();
    }

    private void OnDisable()
    {
        if (root != null) root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root);
    }

    private void Update()
    {
        if (!built || patient == null) return;

        var view = PatientViewModeController.Instance;
        if (cam == null || !cam.isActiveAndEnabled)
            cam = view != null && view.ActiveCamera != null ? view.ActiveCamera : Camera.main;
        if (cam == null)
        {
            if (root.activeSelf) root.SetActive(false);
            return;
        }
        if (canvas != null && canvas.worldCamera != cam)
            canvas.worldCamera = cam;

        if (patient.step != lastStep)
        {
            lastStep = patient.step;
            invoked = false;
        }

        var role = RoleManager.Instance;
        var roleOk = PatientViewModeController.CanOperateStep(patient.step);
        var step = patient.step;
        var stepOk = step >= 1 && step <= 8;
        var arrived = patient.HasReachedDestination;
        var near = Vector3.Distance(patient.transform.position, cam.transform.position) <= showDistance;
        var sessionOk = view != null && PatientViewModeController.IsSessionActive;
        var panelOpen = view != null && view.IsPanelOpenFor(patient);

        var actionOk = true;
        if (step == 1)
            actionOk = !patient.HasStartedMoving;
        else if (step == 8)
            actionOk = arrived && !patient.HasStartedMoving;
        else if (step >= 2 && step <= 7)
            actionOk = arrived;

        if (step == 5)
        {
            var treatment = patient.GetComponent<TreatmentOrderSystem>();
            if (treatment != null && role != null && role.RoleAssigned)
            {
                if (role.LocalRole == PlayerRole.Doctor && treatment.OrderSent) actionOk = false;
                if (role.LocalRole == PlayerRole.Nurse && !treatment.CanAdministerNow) actionOk = false;
            }
        }

        var show = sessionOk && roleOk && stepOk && near && actionOk && !panelOpen && !invoked;

        if (root.activeSelf != show) root.SetActive(show);
        if (!show) return;

        // Put the pick-up button just in front of the patient's torso, not
        // inside the body mesh and not at the feet. The button still faces the
        // viewer so its label is readable from any side.
        var forward = patient.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();
        root.transform.position = patient.transform.position
                                 + forward * buttonForward
                                 + Vector3.up * buttonHeight;
        root.transform.rotation = Quaternion.LookRotation(root.transform.position - cam.transform.position, Vector3.up);
        if (label != null)
            label.text = ActionLabel(step) + "  " + PatientFlowCoordinator.PatientDisplayName(patient);

        if (fallbackKey != KeyCode.None && Input.GetKeyDown(fallbackKey))
            OnClick();
    }

    /// <summary>
    /// Fallback used by the centre reticle when EventSystem/GraphicRaycaster on a
    /// world-space canvas misses. The button's own RectTransform is the authority.
    /// </summary>
    public bool IsButtonPointedAt(Vector2 screenPoint, Camera camera)
    {
        if (!built || root == null || buttonRect == null || camera == null) return false;
        if (!root.activeInHierarchy || button == null || !button.interactable) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(buttonRect, screenPoint, camera);
    }

    public bool IsCurrentlyShown => root != null && root.activeInHierarchy;

    public float ScreenDistanceTo(Vector2 screenPoint, Camera camera)
    {
        if (!built || buttonRect == null || camera == null) return float.MaxValue;
        var projected = camera.WorldToScreenPoint(buttonRect.position);
        if (projected.z <= 0f) return float.MaxValue;
        return Vector2.Distance(screenPoint, projected);
    }

    public string DebugState(Camera camera, Vector2 screenPoint)
    {
        if (!built || buttonRect == null || camera == null)
            return $"{name}: built={built} rect={(buttonRect != null)} cam={(camera != null)}";
        var world = buttonRect.position;
        var projected = camera.WorldToScreenPoint(world);
        return $"{name}: go={gameObject.activeInHierarchy} root={(root != null && root.activeInHierarchy)} " +
               $"button={(button != null && button.interactable)} step={(patient != null ? patient.step : -1)} " +
               $"screen={projected} center={screenPoint} dist={Vector3.Distance(world, camera.transform.position):F2} " +
               $"contains={IsButtonPointedAt(screenPoint, camera)}";
    }

    public void OnClick()
    {
        Debug.Log($"[PatientInteraction] OnClick {name} step={(patient != null ? patient.step : -1)} " +
                  $"invoked={invoked} active={gameObject.activeInHierarchy}");
        if (patient == null || invoked) return;

        var view = PatientViewModeController.Instance;
        if (view == null || !PatientViewModeController.IsSessionActive) return;
        if (!PatientViewModeController.CanOperateStep(patient.step)) return;

        if (patient.step >= 2 && patient.step <= 7)
        {
            view.OpenPanel(patient, patient.step);
            return;
        }

        if (patient.step == 1)
        {
            invoked = true;
            if (root != null) root.SetActive(false);
            patient.Interact();
            if (!patient.HasStartedMoving) invoked = false;
        }
        else if (patient.step == 8)
        {
            invoked = true;
            if (root != null) root.SetActive(false);
            patient.DischargeToExit();
            if (patient.step == 8 && !patient.HasStartedMoving) invoked = false;
        }
    }

    private static string ActionLabel(int step)
    {
        switch (step)
        {
            case 1: return "Pick Up";
            case 2: return "Assess";
            case 3: return "Doctor";
            case 4: return "Diagnostics";
            case 5: return "Treatment";
            case 6: return "Send Vitals";
            case 7: return "Discharge Plan";
            case 8: return "Discharge";
            default: return "Interact";
        }
    }

    public void ResetTrial()
    {
        invoked = false;
        lastStep = -1;
        if (root != null) root.SetActive(false);
    }

    private void Build()
    {
        if (built) return;
        built = true;

        root = new GameObject("PatientInteractionButton");
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 650;
        ScreenPanelHost.AddRaycasters(root);
        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(560f, 110f);
        root.transform.localScale = Vector3.one * 0.001f;

        var bg = new GameObject("BG", typeof(RectTransform), typeof(Image), typeof(Button));
        bg.transform.SetParent(root.transform, false);
        var bgRt = bg.GetComponent<RectTransform>();
        buttonRect = bgRt;
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = new Color(0.12f, 0.38f, 0.58f, 0.96f);
        RoundedRectImage.Apply(img, RoundedRectImage.ButtonRadius);
        button = bg.GetComponent<Button>();
        button.onClick.AddListener(OnClick);

        var textGo = new GameObject("Label", typeof(RectTransform));
        textGo.transform.SetParent(bg.transform, false);
        var textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = textRt.offsetMax = Vector2.zero;
        label = textGo.AddComponent<TextMeshProUGUI>();
        label.font = TMP_Settings.defaultFontAsset;
        label.fontSize = 30f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.text = "Pick Up";

        root.SetActive(false);
    }
}
