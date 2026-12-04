using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Step 2 (Nursing Assessment) panel, generated at runtime in front of the patient.
/// The player measures vitals and asks questions; answers appear as a speech bubble
/// above the patient (local only). Once the required items are done, "Log in KISIM"
/// completes the step Target.
/// </summary>
[ExecuteAlways]
public class PatientAssessmentPanel : MonoBehaviour, ITrialResettable
{
    [Header("Wiring")]
    [Tooltip("The Step 2 Target (Number 2). The panel is shown while this is the active trial.")]
    public Target stepTarget;
    [Tooltip("The patient root. Defaults to the target's parent if empty.")]
    public Transform patient;
    [Tooltip("Optional. When set, the panel only appears after the patient has reached the bed. Defaults to the PatientAgent on the patient.")]
    public PatientAgent patientAgent;

    [Header("Layout")]
    public float showDistance = 3.5f;
    public float panelDistance = 1.1f;
    public float panelHeight = 1.35f;
    public float bubbleHeight = 1.2f;

    [Header("Bubble Appearance")]
    public Color bubbleColor = new Color(0f, 0f, 0f, 0.75f);
    public Color bubbleTextColor = Color.white;
    public float bubbleHideDelay = 4.5f;
    public Vector3 bubbleOffset = Vector3.zero;

    [Header("Vitals")]
    public string vitalsText = "BP 90/60    HR 120    SpO2 94%    RR 24    Temp 38.9 C";

    [Header("Questions")]
    public List<QA> quickAssessment = new List<QA>();
    public List<QA> opqrst = new List<QA>();

    [System.Serializable]
    public class QA
    {
        public string label;
        public string answer;
        public bool required;
    }

    private Camera cam;
    private GameObject panelRoot;
    private GameObject bubbleRoot;
    private TMP_Text answerText;
    private TMP_Text bubbleText;
    private Button logButton;
    private float nextPermissionHint;
    private readonly Dictionary<string, Button> questionButtons = new Dictionary<string, Button>();

    /// <summary>Set when the nurse has finished the bedside items and must now go to the KISIM computer.</summary>
    public static bool AssessmentReadyToLog;
    private readonly HashSet<string> asked = new HashSet<string>();
    private bool vitalsMeasured;
    private float bubbleHideTime;

    private void OnEnable()
    {
        InitRefs();
        BuildUI();
    }

    private void OnDisable()
    {
        DestroyGenerated();
    }

    private void InitRefs()
    {
        if (patient == null && stepTarget != null) patient = stepTarget.transform.parent;
        if (patientAgent == null && patient != null) patientAgent = patient.GetComponent<PatientAgent>();
        if (quickAssessment.Count == 0) SeedDefaults();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (Application.isPlaying) return;
        UnityEditor.EditorApplication.delayCall -= RebuildEditor;
        UnityEditor.EditorApplication.delayCall += RebuildEditor;
    }

    private void RebuildEditor()
    {
        if (this == null || Application.isPlaying) return;
        DestroyGenerated();
        InitRefs();
        BuildUI();
        PositionForPreview();
        UnityEditor.SceneView.RepaintAll();
    }
#endif

    private void Start()
    {
        cam = Camera.main;
    }

    private void SeedDefaults()
    {
        quickAssessment = new List<QA>
        {
            new QA { label = "Chief complaint", answer = "Feverish, shivery, confused... a day or two.", required = true },
            new QA { label = "Allergies", answer = "Penicillin - rash.", required = true },
            new QA { label = "Medications", answer = "Metformin... twice a day.", required = true },
            new QA { label = "Orientation (date)", answer = "I... I am not sure what day it is.", required = true },
        };
        opqrst = new List<QA>
        {
            new QA { label = "OPQRST: Onset", answer = "A day or two... maybe longer.", required = false },
            new QA { label = "OPQRST: Provocation", answer = "Worse since this morning.", required = false },
            new QA { label = "OPQRST: Quality", answer = "Burning when I urinated... a few days ago.", required = false },
            new QA { label = "OPQRST: Region", answer = "Lower abdomen and right flank.", required = false },
            new QA { label = "OPQRST: Severity", answer = "It's nothing serious... maybe a 4, I suppose.", required = false },
            new QA { label = "OPQRST: Time", answer = "It's been getting worse.", required = false },
        };
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            PositionForPreview();
            return;
        }

        if (cam == null) cam = Camera.main;
        if (cam == null || patient == null || stepTarget == null) return;

        var isStep = Database.CurrentTrial.TargetId == stepTarget.Number;
        if (!isStep) AssessmentReadyToLog = false;
        var near = Vector3.Distance(patient.position, cam.transform.position) <= showDistance;
        var arrived = patientAgent == null || patientAgent.HasReachedDestination;
        var roleOk = RoleManager.Instance == null || !RoleManager.Instance.RoleAssigned || RoleManager.Instance.LocalRole == PlayerRole.Nurse;
        var isCoordinator = RoleManager.Instance != null && RoleManager.Instance.RoleAssigned && RoleManager.Instance.LocalRole == PlayerRole.Coordinator;
        var nearby = isStep && near && arrived;
        var show = nearby && roleOk;

        if (panelRoot != null && panelRoot.activeSelf != show) panelRoot.SetActive(show);

        if (nearby && !roleOk && !isCoordinator && Time.time >= nextPermissionHint)
        {
            nextPermissionHint = Time.time + 1.5f;
            ShowAnswer("No permission — this task is for the Nurse.");
        }

        if (show)
        {
            FaceCamera(panelRoot, cam.transform, patient.position + Vector3.up * panelHeight,
                new Vector3(0, 0, panelDistance));
        }

        if (bubbleRoot != null)
        {
            if (bubbleRoot.activeSelf && Time.time > bubbleHideTime) bubbleRoot.SetActive(false);
            if (bubbleRoot.activeSelf)
            {
                bubbleRoot.transform.position = patient.position + Vector3.up * bubbleHeight + bubbleOffset;
                bubbleRoot.transform.rotation = Quaternion.LookRotation(bubbleRoot.transform.position - cam.transform.position, Vector3.up);
            }
        }
    }

    private void FaceCamera(GameObject root, Transform cameraTransform, Vector3 targetPos, Vector3 offset)
    {
        // Place the panel on the patient's left side.
        var left = patient.right;
        left.y = 0f;
        if (left.sqrMagnitude < 0.0001f) left = -patient.forward;
        left.Normalize();

        var pos = patient.position + left * panelDistance + Vector3.up * panelHeight;
        root.transform.position = pos;
        root.transform.rotation = Quaternion.LookRotation(pos - cameraTransform.position, Vector3.up);
    }

    private void PositionForPreview()
    {
        if (patient == null) return;

        var c = cam != null ? cam : Camera.main;
        var camT = c != null ? c.transform : null;

        if (panelRoot != null)
        {
            var left = -patient.right;
            left.y = 0f;
            if (left.sqrMagnitude < 0.0001f) left = -patient.forward;
            left.Normalize();

            panelRoot.transform.position = patient.position + left * panelDistance + Vector3.up * panelHeight;
            panelRoot.transform.rotation = camT != null
                ? Quaternion.LookRotation(panelRoot.transform.position - camT.position, Vector3.up)
                : Quaternion.LookRotation(left, Vector3.up);
            panelRoot.SetActive(true);
        }

        if (bubbleRoot != null)
        {
            bubbleRoot.transform.position = patient.position + Vector3.up * bubbleHeight + bubbleOffset;
            bubbleRoot.transform.rotation = camT != null
                ? Quaternion.LookRotation(bubbleRoot.transform.position - camT.position, Vector3.up)
                : Quaternion.identity;
            bubbleRoot.SetActive(true);
        }
    }

    private void DestroyGenerated()
    {
        DestroyObj(panelRoot);
        DestroyObj(bubbleRoot);
        panelRoot = null;
        bubbleRoot = null;
        answerText = null;
        bubbleText = null;
        logButton = null;
        questionButtons.Clear();
        asked.Clear();
        vitalsMeasured = false;
    }

    private static void DestroyObj(GameObject go)
    {
        if (go == null) return;
        if (Application.isPlaying) Object.Destroy(go);
        else Object.DestroyImmediate(go);
    }

    private void BuildUI()
    {
        // ----- Panel -----
        panelRoot = new GameObject("PatientAssessmentPanel");
        panelRoot.hideFlags = HideFlags.DontSave;
        var canvas = panelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        panelRoot.AddComponent<TrackedDeviceGraphicRaycaster>();
        var rt = panelRoot.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(900, 1000);
        panelRoot.transform.localScale = Vector3.one * 0.001f;

        var bg = NewImage(panelRoot.transform, new Color(0.05f, 0.06f, 0.08f, 0.92f));

        var layoutGo = new GameObject("Layout", typeof(RectTransform), typeof(VerticalLayoutGroup));
        layoutGo.transform.SetParent(panelRoot.transform, false);
        var layoutRt = layoutGo.GetComponent<RectTransform>();
        layoutRt.anchorMin = Vector2.zero; layoutRt.anchorMax = Vector2.one;
        layoutRt.offsetMin = new Vector2(30, 30); layoutRt.offsetMax = new Vector2(-30, -30);
        var vlg = layoutGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 10; vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.childControlHeight = true; vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false; vlg.childForceExpandWidth = true;

        MakeText(layoutGo.transform, "Nursing Assessment", 40, TextAlignmentOptions.Center, new Color(0.9f, 0.95f, 1f), 60);

        MakeButton(layoutGo.transform, "Measure Vitals", OnMeasureVitals);

        MakeText(layoutGo.transform, "Quick Assessment", 26, TextAlignmentOptions.Left, new Color(0.7f, 0.8f, 0.9f), 36);
        foreach (var qa in quickAssessment)
        {
            var local = qa;
            questionButtons[local.label] = MakeButton(layoutGo.transform, local.label, () => OnAsk(local));
        }

        MakeText(layoutGo.transform, "OPQRST (optional)", 26, TextAlignmentOptions.Left, new Color(0.7f, 0.8f, 0.9f), 36);
        foreach (var qa in opqrst)
        {
            var local = qa;
            questionButtons[local.label] = MakeButton(layoutGo.transform, local.label, () => OnAsk(local));
        }

        answerText = MakeText(layoutGo.transform, "", 24, TextAlignmentOptions.TopLeft, new Color(1f, 1f, 0.8f), 70);

        logButton = MakeButton(layoutGo.transform, "Complete Steps 1 & 2", OnLogKisim);
        logButton.interactable = false;

        panelRoot.SetActive(false);

        // ----- Speech bubble above the patient -----
        bubbleRoot = new GameObject("PatientSpeechBubble");
        bubbleRoot.hideFlags = HideFlags.DontSave;
        var bcanvas = bubbleRoot.AddComponent<Canvas>();
        bcanvas.renderMode = RenderMode.WorldSpace;
        var brt = bubbleRoot.GetComponent<RectTransform>();
        brt.sizeDelta = new Vector2(1150f, 220f);
        bubbleRoot.transform.localScale = Vector3.one * 0.001f;
        NewImage(bubbleRoot.transform, bubbleColor);

        // Text box stretches to fill the background (aligned with BG).
        var textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(bubbleRoot.transform, false);
        var trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(24f, 12f);
        trt.offsetMax = new Vector2(-24f, -12f);
        bubbleText = textGo.AddComponent<TextMeshProUGUI>();
        bubbleText.font = TMP_Settings.defaultFontAsset;
        bubbleText.fontSize = 30f;
        bubbleText.alignment = TextAlignmentOptions.Center;
        bubbleText.color = bubbleTextColor;
        bubbleText.enableWordWrapping = true;
        bubbleText.text = "";

        bubbleRoot.SetActive(false);
    }

    private Image NewImage(Transform parent, Color color)
    {
        var go = new GameObject("BG", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = color;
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
        img.color = new Color(0.15f, 0.35f, 0.55f, 1f);
        var btn = go.GetComponent<Button>();
        btn.onClick.AddListener(onClick);
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = 46; le.preferredHeight = 46;

        var txtGo = new GameObject("Label", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        var t = txtGo.AddComponent<TextMeshProUGUI>();
        t.text = label;
        t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = 24;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        var tr = txtGo.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.offsetMin = tr.offsetMax = Vector2.zero;
        return btn;
    }

    // ----- Actions -----

    private void OnMeasureVitals()
    {
        vitalsMeasured = true;
        ShowAnswer(vitalsText);
        NotebookPanel.Add("Vitals: " + vitalsText);
        RefreshLogButton();
    }

    private void OnAsk(QA qa)
    {
        asked.Add(qa.label);
        if (questionButtons.TryGetValue(qa.label, out var btn)) btn.interactable = false;
        ShowAnswer(qa.answer);
        NotebookPanel.Add("Q: " + qa.label + " — " + qa.answer);
        RefreshLogButton();
    }

    private void ShowAnswer(string text)
    {
        if (answerText != null) answerText.text = text;
        if (bubbleText != null) bubbleText.text = text;
        if (bubbleRoot != null)
        {
            bubbleRoot.SetActive(true);
            bubbleHideTime = Time.time + bubbleHideDelay;
        }
    }

    private void RefreshLogButton()
    {
        if (logButton == null) return;
        var allRequired = vitalsMeasured;
        foreach (var qa in quickAssessment)
            if (qa.required && !asked.Contains(qa.label)) { allRequired = false; break; }
        logButton.interactable = allRequired;
    }

    private void OnLogKisim()
    {
        if (stepTarget != null)
        {
            Debug.Log("[PatientAssessmentPanel] Completing Steps 1 & 2 (KISIM removed).");
            stepTarget.CompleteByRay();
        }
        ShowAnswer("Steps 1 & 2 completed.");
    }

    public void ResetTrial()
    {
        vitalsMeasured = false;
        asked.Clear();
        AssessmentReadyToLog = false;
        foreach (var b in questionButtons.Values) b.interactable = true;
        if (logButton != null) logButton.interactable = false;
        if (answerText != null) answerText.text = "";
        if (panelRoot != null) panelRoot.SetActive(false);
        if (bubbleRoot != null) bubbleRoot.SetActive(false);
    }
}
