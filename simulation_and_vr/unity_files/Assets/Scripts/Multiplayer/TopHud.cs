using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Isaac-style top HUD:
///  - top bar: role + current step + 8 horizontal step dots
///  - top-right: a "Q Notebook" slot (clickable; also toggles with Q via NotebookPanel)
///  - bottom: transient hint text
/// Hides the old StepTracker / RoleHud objects at start.
/// </summary>
public class TopHud : MonoBehaviour
{
    public static TopHud Instance { get; private set; }

    public float distance = 1.3f;
    public float topOffset = 0.62f;
    public float bottomOffset = 0.62f;
    public int stepCount = 8;

    public string[] stepLabels =
    {
        "Placement", "Assessment", "Evaluation", "Diagnostics",
        "Treatment", "Reassessment", "Disposition", "Escort"
    };

    public string[] stepHints =
    {
        "Step 1: Nurse — escort the patient to the bed.",
        "Step 2: Nurse — measure vitals and ask the assessment questions.",
        "Step 3: Doctor — review the report, choose a diagnosis and order diagnostics.",
        "Step 4: Nurse — perform the ordered diagnostics (15 s).",
        "Step 5: Doctor — give the treatment order; Nurse — go to the doctor and administer it.",
        "Step 6: Nurse — reassess the patient and report the new vitals.",
        "Step 7: Doctor — decide the disposition.",
        "Step 8: Nurse — escort the patient to the exit."
    };

    [Header("Role-specific hints (information asymmetry)")]
    [Tooltip("Shown to nurses. Only the nurse's own task or a waiting state.")]
    public string[] nurseHints =
    {
        "Step 1: Bring the patient to the assigned bed.",
        "Step 2: Measure vitals and ask the assessment questions.",
        "Step 3: Waiting for the doctor to evaluate the patient.",
        "Step 4: Perform the ordered diagnostics.",
        "Step 5: Get the treatment order from the doctor, then administer it.",
        "Step 6: Reassess the patient and report to the doctor.",
        "Step 7: Waiting for the doctor's disposition.",
        "Step 8: Escort the patient to the exit."
    };

    [Tooltip("Shown to doctors. Only the doctor's own task or a waiting state.")]
    public string[] doctorHints =
    {
        "Step 1: Waiting for the nurse to place the patient.",
        "Step 2: Waiting for the nurse to finish the assessment.",
        "Step 3: Review the report, choose a diagnosis and order diagnostics.",
        "Step 4: Waiting for the nurse to run the diagnostics.",
        "Step 5: Give the treatment order to the nurse.",
        "Step 6: Waiting for the nurse to reassess the patient.",
        "Step 7: Decide the disposition.",
        "Step 8: Waiting for the nurse to escort the patient."
    };

    private Camera cam;
    private int lastStep = -1;
    private int lastRoleStamp = -1;
    private string stickyHint = "";
    private GameObject barRoot;
    private GameObject hintRoot;
    private TMP_Text roleStepText;
    private TMP_Text hintText;
    private readonly Image[] dots = new Image[8];
    private float hintHideTime = -1f;

    private static readonly Color Unfinished = new Color32(229, 57, 53, 255);
    private static readonly Color Ongoing = new Color32(251, 140, 0, 255);   // orange = in progress
    private static readonly Color Finished = new Color32(67, 160, 71, 255);  // green = finished

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindObjectOfType<TopHud>() != null) return;
        var xr = GameObject.Find("XR Origin (XR Rig)");
        if (xr != null) xr.AddComponent<TopHud>();
    }

    private void Start()
    {
        cam = Camera.main;

        var st = GameObject.Find("StepTracker");
        if (st != null) st.SetActive(false);
        // RoleHud is kept: it shows "Waiting for role assignment..." and
        // "You have been assigned: Doctor/Nurse".

        Build();
    }

    private void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || barRoot == null) return;

        var t = cam.transform;
        // Parallel to the screen (camera-local), near the top edge.
        barRoot.transform.position = t.position + t.rotation * new Vector3(0f, topOffset, distance);
        barRoot.transform.rotation = t.rotation;

        if (hintRoot != null)
        {
            hintRoot.transform.position = t.position + t.rotation * new Vector3(0f, -bottomOffset, distance);
            hintRoot.transform.rotation = t.rotation;

            if (hintRoot.activeSelf && hintHideTime > 0f && Time.time > hintHideTime)
            {
                if (!string.IsNullOrEmpty(stickyHint))
                {
                    hintText.text = stickyHint;
                    hintHideTime = -1f;
                }
                else
                {
                    hintRoot.SetActive(false);
                }
            }
        }

        var current = NearestStep();
        if (current != lastStep)
        {
            lastStep = current;
            SetStepHint(current);
        }

        // The hint depends on the local role; refresh it when roles get assigned.
        var roleStamp = RoleManager.Instance != null && RoleManager.Instance.RoleAssigned
            ? (int)RoleManager.Instance.LocalRole + 1
            : 0;
        if (roleStamp != lastRoleStamp)
        {
            lastRoleStamp = roleStamp;
            SetStepHint(current);
        }

        UpdateStatus();
    }

    private string HintFor(int step)
    {
        var rm = RoleManager.Instance;
        if (rm != null && rm.RoleAssigned)
        {
            if (rm.LocalRole == PlayerRole.Doctor && doctorHints != null && step <= doctorHints.Length)
                return doctorHints[step - 1];

            if (rm.LocalRole == PlayerRole.Nurse && nurseHints != null && step <= nurseHints.Length)
                return nurseHints[step - 1];

            // Coordinator (and anyone unassigned) gets the full combined hint.
        }

        return stepHints[step - 1];
    }

    private void SetStepHint(int step)
    {
        if (step >= 1 && step <= stepHints.Length)
        {
            stickyHint = HintFor(step);
            if (hintText != null && hintRoot != null)
            {
                hintText.text = stickyHint;
                hintRoot.SetActive(true);
                hintHideTime = -1f;
            }
        }
        else
        {
            stickyHint = "";
            if (hintRoot != null) hintRoot.SetActive(false);
        }
    }

    public static void Show(string text, float seconds = 3f)
    {
        if (Instance != null) Instance.ShowHint(text, seconds);
    }

    public void ShowHint(string text, float seconds = 3f)
    {
        if (hintText == null || hintRoot == null) return;
        hintText.text = text;
        hintRoot.SetActive(true);
        hintHideTime = seconds > 0f ? Time.time + seconds : -1f;
    }

    private int NearestStep()
    {
        var cam = Camera.main;
        PatientAgent best = null;
        var bestD = float.MaxValue;
        foreach (var pa in FindObjectsOfType<PatientAgent>())
        {
            if (!pa.gameObject.activeInHierarchy) continue;
            var d = cam != null ? Vector3.Distance(pa.transform.position, cam.transform.position) : 0f;
            if (d < bestD) { bestD = d; best = pa; }
        }
        return best != null ? best.step : Database.CurrentTrial.TargetId;
    }

    private void UpdateStatus()
    {
        var current = NearestStep();

        var role = "Player";
        if (RoleManager.Instance != null)
        {
            if (RoleManager.Instance.RoleAssigned)
            {
                role = string.IsNullOrEmpty(RoleManager.Instance.LocalLabel)
                    ? RoleManager.Instance.LocalRole.ToString()
                    : RoleManager.Instance.LocalLabel;
            }
            else
            {
                role = "Solo";
            }
        }

        // Show every patient's own step (they progress independently).
        var sb = new System.Text.StringBuilder();
        sb.Append(role).Append("   ");
        foreach (var pa in FindObjectsOfType<PatientAgent>())
        {
            if (!pa.gameObject.activeInHierarchy) continue;
            var s = Mathf.Clamp(pa.step, 0, stepCount);
            var bed = string.IsNullOrEmpty(pa.patientBed) ? pa.name : pa.patientBed;
            sb.Append(bed).Append(" ").Append(s).Append("/").Append(stepCount).Append("   ");
        }
        roleStepText.text = sb.ToString();

        // Dots follow the nearest patient.
        for (var i = 0; i < dots.Length; i++)
        {
            if (dots[i] == null) continue;
            var number = i + 1;
            Color color;
            if (current > 0 && number < current) color = Finished;
            else if (current > 0 && number == current) color = Ongoing;
            else color = Unfinished;
            dots[i].color = color;
        }
    }

    private void Build()
    {
        // ----- Top bar -----
        barRoot = new GameObject("TopHudBar", typeof(RectTransform), typeof(Canvas));
        barRoot.transform.SetParent(cam.transform, false);
        var canvas = barRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        canvas.sortingOrder = 700;
        ScreenPanelHost.AddRaycasters(barRoot);
        var rt = barRoot.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(1100f, 86f);
        barRoot.transform.localScale = Vector3.one * 0.001f;

        var bg = new GameObject("BG", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(barRoot.transform, false);
        var brt = bg.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = brt.offsetMax = Vector2.zero;
        var img = bg.GetComponent<Image>();
        img.color = new Color(0.02f, 0.02f, 0.03f, 0.75f);
        img.raycastTarget = false;

        // Role + step text (left)
        var textGo = new GameObject("RoleStep", typeof(RectTransform));
        textGo.transform.SetParent(barRoot.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = new Vector2(0f, 0.5f);
        trt.anchorMax = new Vector2(0f, 0.5f);
        trt.pivot = new Vector2(0f, 0.5f);
        trt.anchoredPosition = new Vector2(16f, 0f);
        trt.sizeDelta = new Vector2(330f, 78f);
        roleStepText = textGo.AddComponent<TextMeshProUGUI>();
        roleStepText.font = TMP_Settings.defaultFontAsset;
        roleStepText.text = "Waiting  ·  Step 0/8";
        roleStepText.fontSize = 30f;
        roleStepText.enableAutoSizing = true;
        roleStepText.fontSizeMin = 14f;
        roleStepText.fontSizeMax = 30f;
        roleStepText.alignment = TextAlignmentOptions.Left;
        roleStepText.color = Color.white;

        // Step dots (center)
        for (var i = 0; i < dots.Length; i++)
        {
            var dotGo = new GameObject("Dot " + (i + 1), typeof(RectTransform), typeof(Image));
            dotGo.transform.SetParent(barRoot.transform, false);
            var drt = dotGo.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.5f, 0.5f);
            drt.anchorMax = new Vector2(0.5f, 0.5f);
            drt.pivot = new Vector2(0.5f, 0.5f);
            drt.sizeDelta = new Vector2(20f, 20f);
            drt.anchoredPosition = new Vector2((i - 3.5f) * 30f, 0f);
            dots[i] = dotGo.GetComponent<Image>();
            dots[i].color = Unfinished;
            dots[i].raycastTarget = false;
        }

        // Q slot (right)
        var qGo = new GameObject("QSlot", typeof(RectTransform), typeof(Image), typeof(Button));
        qGo.transform.SetParent(barRoot.transform, false);
        var qrt = qGo.GetComponent<RectTransform>();
        qrt.anchorMin = new Vector2(1f, 0.5f);
        qrt.anchorMax = new Vector2(1f, 0.5f);
        qrt.pivot = new Vector2(1f, 0.5f);
        qrt.anchoredPosition = new Vector2(-12f, 0f);
        qrt.sizeDelta = new Vector2(190f, 68f);
        qGo.GetComponent<Image>().color = new Color(0.15f, 0.2f, 0.28f, 0.95f);
        var qBtn = qGo.GetComponent<Button>();
        qBtn.onClick.AddListener(() => NotebookPanel.Instance?.ToggleNotebook());

        var qTextGo = new GameObject("Text", typeof(RectTransform));
        qTextGo.transform.SetParent(qGo.transform, false);
        var qtr = qTextGo.GetComponent<RectTransform>();
        qtr.anchorMin = Vector2.zero;
        qtr.anchorMax = Vector2.one;
        qtr.offsetMin = qtr.offsetMax = Vector2.zero;
        var qText = qTextGo.AddComponent<TextMeshProUGUI>();
        qText.font = TMP_Settings.defaultFontAsset;
        qText.text = "N  Notebook";
        qText.fontSize = 24f;
        qText.alignment = TextAlignmentOptions.Center;
        qText.color = Color.white;

        // ----- Bottom hint -----
        hintRoot = new GameObject("BottomHint", typeof(RectTransform), typeof(Canvas));
        hintRoot.transform.SetParent(cam.transform, false);
        var hCanvas = hintRoot.GetComponent<Canvas>();
        hCanvas.renderMode = RenderMode.WorldSpace;
        hCanvas.sortingOrder = 700;
        var hrt = hintRoot.GetComponent<RectTransform>();
        hrt.sizeDelta = new Vector2(1600f, 76f);
        hintRoot.transform.localScale = Vector3.one * 0.001f;

        var hbg = new GameObject("BG", typeof(RectTransform), typeof(Image));
        hbg.transform.SetParent(hintRoot.transform, false);
        var hbrt = hbg.GetComponent<RectTransform>();
        hbrt.anchorMin = Vector2.zero;
        hbrt.anchorMax = Vector2.one;
        hbrt.offsetMin = hbrt.offsetMax = Vector2.zero;
        var himg = hbg.GetComponent<Image>();
        himg.color = new Color(0f, 0f, 0f, 0.6f);
        himg.raycastTarget = false;

        var hTextGo = new GameObject("Text", typeof(RectTransform));
        hTextGo.transform.SetParent(hintRoot.transform, false);
        var htr = hTextGo.GetComponent<RectTransform>();
        htr.anchorMin = Vector2.zero;
        htr.anchorMax = Vector2.one;
        htr.offsetMin = new Vector2(12f, 6f);
        htr.offsetMax = new Vector2(-12f, -6f);
        hintText = hTextGo.AddComponent<TextMeshProUGUI>();
        hintText.font = TMP_Settings.defaultFontAsset;
        hintText.text = "";
        hintText.fontSize = 28f;
        hintText.alignment = TextAlignmentOptions.Center;
        hintText.color = Color.white;
        hintText.enableWordWrapping = false;
        hintText.overflowMode = TextOverflowModes.Overflow;

        hintRoot.SetActive(false);
    }
}
