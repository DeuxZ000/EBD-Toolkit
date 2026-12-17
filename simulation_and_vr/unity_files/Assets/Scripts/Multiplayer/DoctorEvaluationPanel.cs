using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Step 3 (Medical Evaluation, DOCTOR). Generated at runtime in front of the patient.
/// The doctor takes a focused history, selects a working diagnosis and orders
/// diagnostics; "Complete Evaluation" completes the step Target.
/// </summary>
public class DoctorEvaluationPanel : MonoBehaviour, ITrialResettable
{
    [Header("Wiring")]
    public Target stepTarget;
    public Transform patient;
    public PatientAgent patientAgent;

    [Header("Layout")]
    public float showDistance = 3.5f;
    public float panelDistance = 1.1f;
    public float panelHeight = 1.35f;
    [Tooltip("Place the panel on the patient's right side (doctor) instead of left (nurse).")]
    public bool onPatientRight = true;

    [Header("Content")]
    public List<QA> history = new List<QA>();
    public List<string> diagnosisOptions = new List<string>();
    public List<string> diagnosticOptions = new List<string>();

    [System.Serializable]
    public class QA
    {
        public string label;
        public string answer;
    }

    private static readonly Color NormalColor = new Color(0.15f, 0.35f, 0.55f, 1f);
    private static readonly Color SelectedColor = new Color(0.20f, 0.60f, 0.32f, 1f);

    private Camera cam;
    private GameObject panelRoot;
    private GameObject bubbleRoot;
    private TMP_Text answerText;
    private TMP_Text bubbleText;
    private TMP_Text gapText;
    private Button logButton;
    private float nextPermissionHint;
    private readonly Dictionary<string, Button> historyButtons = new Dictionary<string, Button>();
    private readonly Dictionary<string, Button> diagnosisButtons = new Dictionary<string, Button>();
    private readonly Dictionary<string, Button> diagnosticButtons = new Dictionary<string, Button>();
    private readonly HashSet<string> asked = new HashSet<string>();
    private readonly HashSet<string> ordered = new HashSet<string>();

    /// <summary>The diagnostics the doctor has ordered (read by step 4).</summary>
    public IReadOnlyCollection<string> OrderedDiagnostics => ordered;
    private string selectedDiagnosis;
    private bool forceShow;
    private float bubbleHideTime;

    private void Awake()
    {
        InitRefs();
        BuildUI();
    }

    private void Start()
    {
        cam = Camera.main;
    }

    private void InitRefs()
    {
        if (patientAgent == null) patientAgent = GetComponent<PatientAgent>();
        if (patientAgent == null) patientAgent = GetComponentInParent<PatientAgent>();
        if (patient == null && patientAgent != null) patient = patientAgent.transform;
        if (patient == null) patient = transform;
        if (history.Count == 0) SeedDefaults();
    }

    private void SeedDefaults()
    {
        history = new List<QA>
        {
            new QA { label = "Past history", answer = "Diabetes. UTI 3 months ago." },
            new QA { label = "Medications & allergies", answer = "Metformin twice a day. Penicillin - rash." },
            new QA { label = "Family & social", answer = "I live alone... my family checks on me." },
            new QA { label = "Last oral intake", answer = "Yesterday evening... not much." },
            new QA { label = "Risk factors", answer = "No smoking." },
        };
        diagnosisOptions = new List<string>
        {
            "Urinary tract infection",
            "Sepsis / urosepsis",
            "Pneumonia",
            "Other",
        };
        diagnosticOptions = new List<string>
        {
            "Bloods (FBC/U&E)",
            "Urine dipstick/culture",
            "ECG",
            "Imaging (CXR)",
        };
    }

    private void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || patient == null || stepTarget == null || patientAgent == null) return;

        var isStep = patientAgent.step == stepTarget.Number;
        var near = Vector3.Distance(patient.position, cam.transform.position) <= showDistance;
        var arrived = patientAgent.HasReachedDestination;
        var roleOk = RoleManager.Instance == null || !RoleManager.Instance.RoleAssigned || RoleManager.Instance.LocalRole == PlayerRole.Doctor;
        var isCoordinator = RoleManager.Instance != null && RoleManager.Instance.RoleAssigned && RoleManager.Instance.LocalRole == PlayerRole.Coordinator;
        var nearby = isStep && near && arrived && PatientFlowCoordinator.IsFocused(patientAgent);
        var show = (forceShow && isStep) || (nearby && roleOk);

        if (panelRoot != null && panelRoot.activeSelf != show) panelRoot.SetActive(show);

        if (nearby && !roleOk && !isCoordinator && Time.time >= nextPermissionHint)
        {
            nextPermissionHint = Time.time + 1.5f;
            ShowAnswer("No permission — this task is for the Doctor.");
        }

        if (bubbleRoot != null)
        {
            if (bubbleRoot.activeSelf && Time.time > bubbleHideTime) bubbleRoot.SetActive(false);
            if (bubbleRoot.activeSelf)
            {
                // Shift the shortened bubble to the side away from the panel.
                var awayFromPanel = (onPatientRight ? -patient.right : patient.right) * 0.35f;
                bubbleRoot.transform.position = patient.position + Vector3.up * 1.7f + awayFromPanel;
                bubbleRoot.transform.rotation = Quaternion.LookRotation(bubbleRoot.transform.position - cam.transform.position, Vector3.up);
            }
        }
    }

    public void ForceShow(bool show)
    {
        forceShow = show;
        if (!show)
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            if (bubbleRoot != null) bubbleRoot.SetActive(false);
            bubbleHideTime = 0f;
        }
        else if (panelRoot != null)
        {
            panelRoot.SetActive(true);
        }
    }

    private void BuildUI()
    {
        var rt = ScreenPanelHost.CreateWindow("DoctorEvaluationPanel", 950f, 1000f,
            patient != null ? patient : transform, panelDistance, panelHeight, onPatientRight);
        panelRoot = rt.gameObject;
        panelRoot.hideFlags = HideFlags.DontSave;

        NewImage(panelRoot.transform, new Color(0.05f, 0.06f, 0.08f, 0.92f));

        var layoutGo = new GameObject("Layout", typeof(RectTransform), typeof(VerticalLayoutGroup));
        layoutGo.transform.SetParent(panelRoot.transform, false);
        var layoutRt = layoutGo.GetComponent<RectTransform>();
        layoutRt.anchorMin = Vector2.zero; layoutRt.anchorMax = Vector2.one;
        layoutRt.offsetMin = new Vector2(30, 30); layoutRt.offsetMax = new Vector2(-30, -30);
        var vlg = layoutGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 10; vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.childControlHeight = true; vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false; vlg.childForceExpandWidth = true;

        MakeText(layoutGo.transform, "Medical Evaluation", 40, TextAlignmentOptions.Center, new Color(0.9f, 0.95f, 1f), 58);
        gapText = MakeText(layoutGo.transform, "Vitals: unknown — waiting for the nurse's report", 22, TextAlignmentOptions.Left, new Color(1f, 0.82f, 0.45f), 34);

        MakeText(layoutGo.transform, "History", 26, TextAlignmentOptions.Left, new Color(0.7f, 0.8f, 0.9f), 34);
        foreach (var qa in history)
        {
            var local = qa;
            historyButtons[local.label] = MakeButton(layoutGo.transform, local.label, () => OnAsk(local));
        }

        MakeText(layoutGo.transform, "Working diagnosis (choose one)", 26, TextAlignmentOptions.Left, new Color(0.7f, 0.8f, 0.9f), 34);
        foreach (var d in diagnosisOptions)
        {
            var local = d;
            diagnosisButtons[local] = MakeButton(layoutGo.transform, local, () => OnDiagnosis(local));
        }

        MakeText(layoutGo.transform, "Order diagnostics (at least one)", 26, TextAlignmentOptions.Left, new Color(0.7f, 0.8f, 0.9f), 34);
        foreach (var e in diagnosticOptions)
        {
            var local = e;
            diagnosticButtons[local] = MakeButton(layoutGo.transform, local, () => OnDiagnostic(local));
        }

        answerText = MakeText(layoutGo.transform, "", 24, TextAlignmentOptions.TopLeft, new Color(1f, 1f, 0.8f), 60);

        logButton = MakeButton(layoutGo.transform, "Complete Evaluation", OnLogKisim);
        logButton.interactable = false;

        panelRoot.SetActive(false);

        // Speech bubble
        bubbleRoot = new GameObject("DoctorQuestionBubble");
        var bcanvas = bubbleRoot.AddComponent<Canvas>();
        bcanvas.renderMode = RenderMode.WorldSpace;
        var brt = bubbleRoot.GetComponent<RectTransform>();
        brt.sizeDelta = new Vector2(900f, 220f);
        bubbleRoot.transform.localScale = Vector3.one * 0.001f;
        NewImage(bubbleRoot.transform, new Color(0f, 0f, 0f, 0.75f), RoundedRectImage.SpeechBubbleRadius);

        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(bubbleRoot.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(24f, 12f); trt.offsetMax = new Vector2(-24f, -12f);
        bubbleText = textGo.AddComponent<TextMeshProUGUI>();
        bubbleText.font = TMP_Settings.defaultFontAsset;
        bubbleText.fontSize = 30f;
        bubbleText.alignment = TextAlignmentOptions.Center;
        bubbleText.color = Color.white;
        bubbleText.enableWordWrapping = true;
        bubbleText.text = "";
        bubbleRoot.SetActive(false);
    }

    private Image NewImage(Transform parent, Color color, float radius = RoundedRectImage.ContainerRadius)
    {
        var go = new GameObject("BG", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = color;
        RoundedRectImage.Apply(img, radius);
        return img;
    }

    private TMP_Text MakeText(Transform parent, string text, float size, TextAlignmentOptions align, Color color, float height)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.font = TMP_Settings.defaultFontAsset;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = color;
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = height; le.preferredHeight = height;
        return tmp;
    }

    private Button MakeButton(Transform parent, string label, UnityAction onClick)
    {
        var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = NormalColor;
        RoundedRectImage.Apply(img, RoundedRectImage.ButtonRadius);
        var btn = go.GetComponent<Button>();
        btn.onClick.AddListener(onClick);
        go.AddComponent<LayoutElement>().minHeight = 44;

        var txtGo = new GameObject("Label", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        var t = txtGo.AddComponent<TextMeshProUGUI>();
        t.text = label;
        t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = 22;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.enableWordWrapping = true;
        var tr = txtGo.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        return btn;
    }

    // ----- Actions -----

    private void OnAsk(QA qa)
    {
        asked.Add(qa.label);
        if (historyButtons.TryGetValue(qa.label, out var b))
        {
            b.interactable = false;
            b.GetComponent<Image>().color = SelectedColor;
        }
        ShowAnswer(qa.answer);
        RefreshLog();
    }

    private void OnDiagnosis(string option)
    {
        selectedDiagnosis = option;
        foreach (var kv in diagnosisButtons)
            kv.Value.GetComponent<Image>().color = (kv.Key == option) ? SelectedColor : NormalColor;
        ShowAnswer("Working diagnosis: " + option);
        NotebookPanel.Add("Diagnosis: " + option);
        RefreshLog();
    }

    private void OnDiagnostic(string option)
    {
        if (ordered.Contains(option)) ordered.Remove(option);
        else ordered.Add(option);
        if (diagnosticButtons.TryGetValue(option, out var b))
            b.GetComponent<Image>().color = ordered.Contains(option) ? SelectedColor : NormalColor;
        NotebookPanel.Add(ordered.Contains(option) ? "Ordered diagnostic: " + option : "Removed diagnostic: " + option);
        RefreshLog();
    }

    private void ShowAnswer(string text)
    {
        if (answerText != null) answerText.text = text;
        if (bubbleText != null) bubbleText.text = text;
        if (bubbleRoot != null)
        {
            bubbleRoot.SetActive(true);
            bubbleHideTime = Time.time + 4.5f;
        }
    }

    private void RefreshLog()
    {
        if (logButton == null) return;
        var allHistory = true;
        foreach (var qa in history)
            if (!asked.Contains(qa.label)) { allHistory = false; break; }
        logButton.interactable = allHistory && !string.IsNullOrEmpty(selectedDiagnosis) && ordered.Count > 0;
    }

    private void OnLogKisim()
    {
        if (stepTarget != null && patientAgent != null)
        {
            Debug.Log($"[DoctorEvaluationPanel] {patientAgent.patientName} completing step {stepTarget.Number}.");
            patientAgent.CompleteStep(stepTarget.Number);
        }
        if (panelRoot != null) panelRoot.SetActive(false);
        if (bubbleRoot != null) bubbleRoot.SetActive(false);
    }

    private void OnDisable()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        if (bubbleRoot != null) bubbleRoot.SetActive(false);
    }

    /// <summary>Performs the next medical-evaluation action for the first-person operation mode.</summary>
    public bool PerformOperationAction()
    {
        if (patientAgent == null) return false;

        foreach (var qa in history)
        {
            if (!asked.Contains(qa.label))
            {
                OnAsk(qa);
                return true;
            }
        }

        if (string.IsNullOrEmpty(selectedDiagnosis) && diagnosisOptions.Count > 0)
        {
            OnDiagnosis(diagnosisOptions[0]);
            return true;
        }

        if (ordered.Count == 0 && diagnosticOptions.Count > 0)
        {
            OnDiagnostic(diagnosticOptions[0]);
            return true;
        }

        var allHistory = true;
        foreach (var qa in history)
        {
            if (!asked.Contains(qa.label)) { allHistory = false; break; }
        }

        if (allHistory && !string.IsNullOrEmpty(selectedDiagnosis) && ordered.Count > 0)
        {
            OnLogKisim();
            return true;
        }

        return false;
    }

    public void ResetTrial()
    {
        forceShow = false;
        asked.Clear();
        ordered.Clear();
        selectedDiagnosis = null;
        foreach (var b in historyButtons.Values) { b.interactable = true; b.GetComponent<Image>().color = NormalColor; }
        foreach (var b in diagnosisButtons.Values) b.GetComponent<Image>().color = NormalColor;
        foreach (var b in diagnosticButtons.Values) b.GetComponent<Image>().color = NormalColor;
        if (logButton != null) logButton.interactable = false;
        if (answerText != null) answerText.text = "";
        if (panelRoot != null) panelRoot.SetActive(false);
        if (bubbleRoot != null) bubbleRoot.SetActive(false);
    }
}
