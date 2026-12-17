using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Bedside panel for Steps 4-7:
///   4 Diagnostics (Nurse, 1 min)
///   5 Treatment  (Doctor, 1 min)
///   6 Reassessment (Nurse)
///   7 Disposition (Doctor)
/// Step 8 (escort) continues to use the existing Discharge button.
/// Attach to the patient and assign the step Targets.
/// </summary>
public class StepActionPanel : MonoBehaviour, ITrialResettable
{
    [Header("Targets")]
    public Target step4;
    public Target step5;
    public Target step6;
    public Target step7;

    [Header("Scene")]
    public Transform patient;
    public PatientAgent patientAgent;
    public float showDistance = 2.4f;
    public float panelDistance = 0.7f;
    public float panelHeight = 1.35f;
    public bool onPatientRight = true;

    [Header("Durations")]
    public float diagnosticsSeconds = 60f;
    public float treatmentSeconds = 60f;

    private Camera cam;
    private GameObject panelRoot;
    private GameObject bubbleRoot;
    private TMP_Text titleText;
    private TMP_Text descText;
    private TMP_Text statusText;
    private TMP_Text gapText;
    private TMP_Text bubbleText;
    private Button primaryButton;
    private readonly Button[] optionButtons = new Button[3];
    private readonly TMP_Text[] optionLabels = new TMP_Text[3];

    private int lastStep = -1;
    private float timer;
    private bool timerRunning;
    private bool timerDone;
    private bool forceShow;
    private bool vitalsShown;
    private int selectedOption = -1;
    private string status = "";
    private float nextPermissionHint;
    private float bubbleHideTime;

    private static readonly Color NormalColor = new Color(0.2f, 0.28f, 0.4f);
    private static readonly Color SelectedColor = new Color(0.2f, 0.55f, 0.85f);

    private void Start()
    {
        SelfWire();
        BuildUI();
    }

    private void SelfWire()
    {
        if (patientAgent == null) patientAgent = GetComponent<PatientAgent>();
        if (patientAgent == null) patientAgent = GetComponentInParent<PatientAgent>();
        if (patient == null && patientAgent != null) patient = patientAgent.transform;
        if (patient == null) patient = transform;

        if (step4 == null || step5 == null || step6 == null || step7 == null)
        {
            foreach (var t in FindObjectsOfType<Target>(true))
            {
                if (step4 == null && t.Number == 4) step4 = t;
                if (step5 == null && t.Number == 5) step5 = t;
                if (step6 == null && t.Number == 6) step6 = t;
                if (step7 == null && t.Number == 7) step7 = t;
            }
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (cam == null) cam = Camera.main;
        if (cam == null || patient == null || patientAgent == null) return;

        var id = patientAgent.step;
        var target = TargetFor(id);

        if (id != lastStep)
        {
            lastStep = id;
            ResetStep();
        }

        var isStep = target != null;
        var role = RoleManager.Instance;
        var isCoordinator = role != null && role.RoleAssigned && role.LocalRole == PlayerRole.Coordinator;
        var isDoctorStep = id == 5 || id == 7;
        var roleOk = role == null || !role.RoleAssigned ||
                     (isDoctorStep ? role.LocalRole == PlayerRole.Doctor : role.LocalRole == PlayerRole.Nurse);
        var near = Vector3.Distance(patient.position, cam.transform.position) <= showDistance;
        var arrived = patientAgent.HasReachedDestination;
        var nearby = isStep && near && arrived;
        var show = (forceShow && isStep) || (nearby && roleOk && !isCoordinator && PatientFlowCoordinator.IsFocused(patientAgent));

        if (timerRunning)
        {
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                timer = 0f;
                timerRunning = false;
                timerDone = true;
            }
        }

        if (panelRoot != null && panelRoot.activeSelf != show) panelRoot.SetActive(show);

        if (show)
        {
            UpdateContent();
        }

        if (nearby && !roleOk && !isCoordinator && Time.time >= nextPermissionHint)
        {
            nextPermissionHint = Time.time + 1.5f;
            ShowBubble(isDoctorStep
                ? "No permission — this task is for the Doctor."
                : "No permission — this task is for the Nurse.");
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

    private Target TargetFor(int id)
    {
        // Step 4 (Diagnostics) is handled by DiagnosticsOrderSystem.
        // Step 5 (Treatment) is handled by TreatmentOrderSystem.
        if (id == 6) return step6;
        if (id == 7) return step7;
        return null;
    }

    private void ResetStep()
    {
        timerRunning = false;
        timerDone = false;
        timer = 0f;
        vitalsShown = false;
        selectedOption = -1;
        status = "";
        foreach (var b in optionButtons)
            if (b != null) b.gameObject.SetActive(false);
    }

    private void UpdateContent()
    {
        if (patientAgent == null) return;
        var id = patientAgent.step;

        for (var i = 0; i < optionButtons.Length; i++)
            if (optionButtons[i] != null) optionButtons[i].gameObject.SetActive(false);

        switch (id)
        {
            case 4:
                titleText.text = "4. Diagnostics (Nurse)";
                descText.text = "Perform the ordered tests.";
                if (timerRunning)
                {
                    primaryButton.interactable = false;
                    SetPrimaryLabel("Running...");
                    status = $"Remaining: {Mathf.CeilToInt(timer)}s";
                }
                else if (timerDone)
                {
                    primaryButton.interactable = true;
                    SetPrimaryLabel("Complete Diagnostics");
                    status = "Diagnostics complete.";
                }
                else
                {
                    primaryButton.interactable = true;
                    SetPrimaryLabel("Start Diagnostics (1 min)");
                    status = "Not started.";
                }
                break;

            case 5:
                titleText.text = "5. Treatment (Doctor)";
                descText.text = "Explain the diagnosis and treat the patient.";
                if (timerRunning)
                {
                    primaryButton.interactable = false;
                    SetPrimaryLabel("Treating...");
                    status = $"Remaining: {Mathf.CeilToInt(timer)}s";
                }
                else if (timerDone)
                {
                    primaryButton.interactable = true;
                    SetPrimaryLabel("Complete Treatment");
                    status = "Treatment complete.";
                }
                else
                {
                    primaryButton.interactable = true;
                    SetPrimaryLabel("Start Treatment (1 min)");
                    status = "Not started.";
                }
                break;

            case 6:
                titleText.text = "6. Reassessment (Nurse)";
                descText.text = "Reassess the patient after treatment.";
                if (gapText != null) gapText.gameObject.SetActive(false);
                if (vitalsShown)
                {
                    primaryButton.interactable = true;
                    SetPrimaryLabel("Confirm Reassessment");
                    status = "HR 92 · BP 118/76 · SpO2 97% · Temp 37.4 °C";
                }
                else
                {
                    primaryButton.interactable = true;
                    SetPrimaryLabel("Measure Vitals");
                    status = "";
                }
                break;

            case 7:
                titleText.text = "7. Disposition (Doctor)";
                descText.text = "Choose a disposition for the patient.";
                gapText.text = "Reassessment: unknown — waiting for the nurse's report";
                gapText.gameObject.SetActive(true);
                ShowOptions("Discharge", "Admit", "Continue Treatment");
                primaryButton.interactable = selectedOption >= 0;
                SetPrimaryLabel("Confirm Disposition");
                status = selectedOption >= 0 ? "Selected: " + OptionText(selectedOption) : "Choose one option.";
                break;
        }

        statusText.text = status;
    }

    private void SetPrimaryLabel(string text)
    {
        if (primaryButton != null)
            primaryButton.GetComponentInChildren<TMP_Text>().text = text;
    }

    private void ShowOptions(params string[] labels)
    {
        for (var i = 0; i < optionButtons.Length; i++)
        {
            if (optionButtons[i] == null) continue;

            var visible = i < labels.Length;
            optionButtons[i].gameObject.SetActive(visible);
            if (!visible) continue;

            optionLabels[i].text = labels[i];
            optionButtons[i].GetComponent<Image>().color = (i == selectedOption) ? SelectedColor : NormalColor;
        }
    }

    private string OptionText(int index)
    {
        return optionLabels[index] != null ? optionLabels[index].text : "";
    }

    private void OnOption(int index)
    {
        selectedOption = index;
    }

    private void OnPrimary()
    {
        if (patientAgent == null) return;
        var id = patientAgent.step;

        switch (id)
        {
            case 4:
                if (timerRunning) return;
                if (!timerDone)
                {
                    timer = diagnosticsSeconds;
                    timerRunning = true;
                }
                else
                {
                    Complete(step4);
                }
                break;

            case 5:
                if (timerRunning) return;
                if (!timerDone)
                {
                    timer = treatmentSeconds;
                    timerRunning = true;
                }
                else
                {
                    Complete(step5);
                }
                break;

            case 6:
                if (!vitalsShown)
                {
                    vitalsShown = true;
                    ShowBubble("Vitals after treatment: HR 92, BP 118/76, SpO2 97%, Temp 37.4°C.");
                }
                else
                {
                    Complete(step6);
                }
                break;

            case 7:
                if (selectedOption >= 0) Complete(step7);
                break;
        }
    }

    private void Complete(Target target)
    {
        if (target != null && patientAgent != null)
            patientAgent.CompleteStep(target.Number);
        if (panelRoot != null) panelRoot.SetActive(false);
        if (bubbleRoot != null) bubbleRoot.SetActive(false);
    }

    private void ShowBubble(string text)
    {
        if (bubbleText != null) bubbleText.text = text;
        if (bubbleRoot != null)
        {
            bubbleRoot.SetActive(true);
            bubbleHideTime = Time.time + 4.5f;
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
        var rt = ScreenPanelHost.CreateWindow("StepActionPanel", 900f, 780f,
            patient != null ? patient : transform, panelDistance, panelHeight, onPatientRight);
        panelRoot = rt.gameObject;
        panelRoot.hideFlags = HideFlags.DontSave;

        NewImage(panelRoot.transform, new Color(0.05f, 0.06f, 0.08f, 0.92f));

        var layoutGo = new GameObject("Layout", typeof(RectTransform), typeof(VerticalLayoutGroup));
        layoutGo.transform.SetParent(panelRoot.transform, false);
        var layoutRt = layoutGo.GetComponent<RectTransform>();
        layoutRt.anchorMin = Vector2.zero;
        layoutRt.anchorMax = Vector2.one;
        layoutRt.offsetMin = new Vector2(30f, 30f);
        layoutRt.offsetMax = new Vector2(-30f, -30f);
        var vlg = layoutGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 12f;
        vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth = true;

        titleText = MakeText(layoutGo.transform, "", 40f, TextAlignmentOptions.Center, new Color(0.9f, 0.95f, 1f), 58f);
        descText = MakeText(layoutGo.transform, "", 28f, TextAlignmentOptions.TopLeft, new Color(0.82f, 0.88f, 0.95f), 70f);
        gapText = MakeText(layoutGo.transform, "", 22f, TextAlignmentOptions.TopLeft, new Color(1f, 0.82f, 0.45f), 34f);
        statusText = MakeText(layoutGo.transform, "", 26f, TextAlignmentOptions.TopLeft, new Color(1f, 0.9f, 0.55f), 60f);

        for (var i = 0; i < optionButtons.Length; i++)
        {
            var index = i;
            optionButtons[i] = MakeButton(layoutGo.transform, "", () => OnOption(index));
            optionLabels[i] = optionButtons[i].GetComponentInChildren<TMP_Text>();
            optionButtons[i].gameObject.SetActive(false);
        }

        primaryButton = MakeButton(layoutGo.transform, "", OnPrimary);
        primaryButton.GetComponent<LayoutElement>().minHeight = 56f;

        panelRoot.SetActive(false);

        bubbleRoot = new GameObject("StepActionBubble");
        var bcanvas = bubbleRoot.AddComponent<Canvas>();
        bcanvas.renderMode = RenderMode.WorldSpace;
        var brt = bubbleRoot.GetComponent<RectTransform>();
        brt.sizeDelta = new Vector2(900f, 220f);
        bubbleRoot.transform.localScale = Vector3.one * 0.001f;
        NewImage(bubbleRoot.transform, new Color(0f, 0f, 0f, 0.75f), RoundedRectImage.SpeechBubbleRadius);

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
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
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
        tmp.enableWordWrapping = true;
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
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
        go.AddComponent<LayoutElement>().minHeight = 44f;

        var txtGo = new GameObject("Label", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        var t = txtGo.AddComponent<TextMeshProUGUI>();
        t.text = label;
        t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = 24f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.enableWordWrapping = true;
        var tr = txtGo.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        return btn;
    }

    private void OnDisable()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        if (bubbleRoot != null) bubbleRoot.SetActive(false);
    }

    /// <summary>Performs the current step's action for the first-person operation mode.</summary>
    public bool PerformOperationAction()
    {
        if (patientAgent == null) return false;

        if (patientAgent.step == 7 && selectedOption < 0)
            selectedOption = 0;

        OnPrimary();
        return true;
    }

    public void ResetTrial()
    {
        forceShow = false;
        timer = 0f;
        timerRunning = false;
        timerDone = false;
        vitalsShown = false;
        selectedOption = -1;
        status = "";
        if (panelRoot != null) panelRoot.SetActive(false);
    }
}
