using System.Collections.Generic;
using System.Linq;
using TMPro;
using Ubiq.Messaging;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Step 4 (Diagnostics, NURSE).
/// The doctor ordered diagnostics in Step 3. The nurse sees the SAME options but
/// does not know which ones the doctor ordered; they must ask, then select and run.
/// The nurse's selection is compared with the doctor's order (transmission fidelity).
/// </summary>
public class DiagnosticsOrderSystem : NetworkedBehaviour, ITrialResettable
{
    [Header("Wiring (auto-filled if empty)")]
    public DoctorEvaluationPanel doctorPanel;
    public Target step4Target;
    public Transform patient;
    public PatientAgent patientAgent;

    [Header("Layout")]
    public float showDistance = 2.6f;
    public float panelDistance = 0.7f;
    public float panelHeight = 1.35f;
    public bool onPatientRight = true;

    [Header("Diagnostics")]
    public float runSeconds = 15f;

    [Tooltip("Used when the doctor panel's options are not available yet. Same list as the doctor sees.")]
    public string[] diagnosticOptions =
    {
        "Bloods (FBC/U&E)",
        "Urine dipstick/culture",
        "ECG",
        "Imaging (CXR)"
    };

    private Camera cam;
    private GameObject panelRoot;
    private TMP_Text titleText;
    private TMP_Text descText;
    private TMP_Text statusText;
    private Button primaryButton;
    private TMP_Text primaryLabel;
    private readonly Dictionary<string, Button> optionButtons = new Dictionary<string, Button>();

    private readonly HashSet<string> selection = new HashSet<string>();
    private readonly HashSet<string> doctorOrder = new HashSet<string>();

    private bool orderSent;
    private bool orderReceived;
    private bool running;
    private bool done;
    private bool completed;
    private float timer;

    private static readonly Color NormalColor = new Color(0.2f, 0.28f, 0.4f);
    private static readonly Color SelectedColor = new Color(0.2f, 0.55f, 0.85f);

    private bool IsDoctor => RoleManager.Instance != null &&
                             RoleManager.Instance.RoleAssigned &&
                             RoleManager.Instance.LocalRole == PlayerRole.Doctor;

    /// <summary>True when there is no other participant in the room (single-player).</summary>
    private bool IsSolo
    {
        get
        {
            var room = Ubiq.Rooms.RoomClient.Find(this);
            if (room == null || room.Me == null) return true;
            var me = room.Me.uuid;
            foreach (var p in room.Peers)
                if (p != null && p.uuid != me) return false;
            return true;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindObjectOfType<DiagnosticsOrderSystem>() != null) return;
        var patient = GameObject.Find("Patient_NPC");
        if (patient != null) patient.AddComponent<DiagnosticsOrderSystem>();
    }

    private void Start()
    {
        SelfWire();
        BuildUI();
    }

    private void SelfWire()
    {
        if (doctorPanel == null) doctorPanel = GetComponent<DoctorEvaluationPanel>();
        if (patient == null) patient = transform;
        if (patientAgent == null) patientAgent = GetComponent<PatientAgent>();
        if (step4Target == null)
        {
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Target>(true))
                if (t.Number == 4) { step4Target = t; break; }
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (cam == null) cam = Camera.main;
        if (cam == null || patient == null) return;

        var stepNumber = step4Target != null ? step4Target.Number : 4;
        var isStep = Database.CurrentTrial.TargetId == stepNumber;
        if (!isStep) { orderSent = false; }

        if (isStep && IsDoctor && !orderSent)
        {
            orderSent = true;
            SendOrder();
        }

        if (isStep && !IsDoctor)
        {
            if (running)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f) { timer = 0f; running = false; done = true; }
            }

            var near = Vector3.Distance(patient.position, cam.transform.position) <= showDistance;
            var arrived = patientAgent == null || patientAgent.HasReachedDestination;
            var show = near && arrived && !completed;

            if (panelRoot != null && panelRoot.activeSelf != show) panelRoot.SetActive(show);
            if (show) { FaceCamera(); UpdateContent(); }
        }
        else if (panelRoot != null && panelRoot.activeSelf)
        {
            panelRoot.SetActive(false);
        }
    }

    private void UpdateContent()
    {
        titleText.text = "4. Diagnostics (Nurse)";
        descText.text = "Ask the doctor which diagnostics to run, then select and run them.";

        if (running)
        {
            primaryButton.interactable = false;
            primaryLabel.text = "Running...";
            statusText.text = $"Remaining: {Mathf.CeilToInt(timer)}s";
        }
        else if (done)
        {
            primaryButton.interactable = selection.Count > 0;
            primaryLabel.text = "Complete Diagnostics";
            statusText.text = "Select the results / finish.";
        }
        else
        {
            primaryButton.interactable = (orderReceived || IsSolo) && selection.Count > 0;
            primaryLabel.text = "Run Diagnostics (" + Mathf.RoundToInt(runSeconds) + " s)";
            statusText.text = orderReceived
                ? "Select the diagnostics the doctor ordered."
                : (IsSolo ? "Solo mode — select and run." : "Waiting for the doctor's order...");
        }

        foreach (var kv in optionButtons)
        {
            var img = kv.Value.GetComponent<Image>();
            if (img != null) img.color = selection.Contains(kv.Key) ? SelectedColor : NormalColor;
        }
    }

    private void OnPrimary()
    {
        if (running) return;

        if (!done)
        {
            if ((!orderReceived && !IsSolo) || selection.Count == 0) return;
            timer = runSeconds;
            running = true;
            NotebookPanel.Add("Diagnostics selected: " + string.Join(", ", selection));
        }
        else
        {
            Complete();
        }
    }

    private void Complete()
    {
        completed = true;

        var solo = doctorOrder.Count == 0;
        var match = solo || selection.SetEquals(doctorOrder);
        var missing = solo ? new List<string>() : doctorOrder.Where(d => !selection.Contains(d)).ToList();
        var extra = solo ? new List<string>() : selection.Where(s => !doctorOrder.Contains(s)).ToList();

        ExperimentLogger.Log("diagnostics",
            $"solo={solo} order=[{string.Join(",", doctorOrder)}] selection=[{string.Join(",", selection)}] " +
            $"match={match} missing=[{string.Join(",", missing)}] extra=[{string.Join(",", extra)}]");

        NotebookPanel.Add(match
            ? "Diagnostics result: " + string.Join(", ", selection) + " — matching."
            : "Diagnostics result: INCONCLUSIVE (wrong tests).");

        if (step4Target != null) step4Target.ForceComplete();
    }

    private void Select(string option)
    {
        if (selection.Contains(option)) selection.Remove(option);
        else selection.Add(option);
    }

    // ----- Networking -----

    [System.Serializable]
    private struct DiagMsg
    {
        public string type;
        public string items;
    }

    private void SendOrder()
    {
        if (doctorPanel == null) return;
        if (!isNetworkActive) return;

        var items = string.Join("|", doctorPanel.OrderedDiagnostics);
        context.Send(JsonUtility.ToJson(new DiagMsg { type = "diag_order", items = items }));
        ApplyOrder(items);
    }

    public override void ProcessMessage(ReferenceCountedSceneGraphMessage message)
    {
        var msg = JsonUtility.FromJson<DiagMsg>(message.ToString());
        if (msg.type == "diag_order") ApplyOrder(msg.items);
    }

    private void ApplyOrder(string items)
    {
        doctorOrder.Clear();
        if (!string.IsNullOrEmpty(items))
            foreach (var i in items.Split('|'))
                if (!string.IsNullOrEmpty(i)) doctorOrder.Add(i);
        orderReceived = true;
    }

    // ----- UI -----

    private void FaceCamera()
    {
        var dir = onPatientRight ? patient.right : -patient.right;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = onPatientRight ? patient.forward : -patient.forward;
        dir.Normalize();

        var pos = patient.position + dir * panelDistance + Vector3.up * panelHeight;
        panelRoot.transform.position = pos;
        panelRoot.transform.rotation = Quaternion.LookRotation(pos - cam.transform.position, Vector3.up);
    }

    private void BuildUI()
    {
        panelRoot = new GameObject("DiagnosticsPanel");
        var canvas = panelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        panelRoot.AddComponent<TrackedDeviceGraphicRaycaster>();
        var rt = panelRoot.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(820f, 760f);
        panelRoot.transform.localScale = Vector3.one * 0.001f;

        NewImage(panelRoot.transform, new Color(0.05f, 0.06f, 0.08f, 0.92f));

        var layoutGo = new GameObject("Layout", typeof(RectTransform), typeof(VerticalLayoutGroup));
        layoutGo.transform.SetParent(panelRoot.transform, false);
        var layoutRt = layoutGo.GetComponent<RectTransform>();
        layoutRt.anchorMin = Vector2.zero;
        layoutRt.anchorMax = Vector2.one;
        layoutRt.offsetMin = new Vector2(30f, 30f);
        layoutRt.offsetMax = new Vector2(-30f, -30f);
        var vlg = layoutGo.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 10f;
        vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth = true;

        titleText = MakeText(layoutGo.transform, "", 36f, TextAlignmentOptions.Center, new Color(0.9f, 0.95f, 1f), 56f);
        descText = MakeText(layoutGo.transform, "", 24f, TextAlignmentOptions.TopLeft, new Color(0.82f, 0.88f, 0.95f), 60f);
        statusText = MakeText(layoutGo.transform, "", 24f, TextAlignmentOptions.TopLeft, new Color(1f, 0.9f, 0.55f), 50f);

        var options = (doctorPanel != null && doctorPanel.diagnosticOptions.Count > 0)
            ? (IEnumerable<string>)doctorPanel.diagnosticOptions
            : diagnosticOptions;

        var built = 0;
        foreach (var opt in options)
        {
            if (string.IsNullOrEmpty(opt)) continue;
            var local = opt;
            optionButtons[opt] = MakeButton(layoutGo.transform, opt, () => Select(local));
            built++;
        }
        Debug.Log($"[DiagnosticsOrderSystem] built {built} diagnostic option buttons.");

        primaryButton = MakeButton(layoutGo.transform, "", OnPrimary);
        primaryButton.GetComponent<LayoutElement>().minHeight = 56f;
        primaryLabel = primaryButton.GetComponentInChildren<TMP_Text>();

        panelRoot.SetActive(false);
    }

    private Image NewImage(Transform parent, Color color)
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
        go.GetComponent<Image>().color = NormalColor;
        var btn = go.GetComponent<Button>();
        btn.onClick.AddListener(onClick);
        go.AddComponent<LayoutElement>().minHeight = 44f;

        var txtGo = new GameObject("Label", typeof(RectTransform));
        txtGo.transform.SetParent(go.transform, false);
        var t = txtGo.AddComponent<TextMeshProUGUI>();
        t.text = label;
        t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = 22f;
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
    }

    public void ResetTrial()
    {
        selection.Clear();
        doctorOrder.Clear();
        orderSent = false;
        orderReceived = false;
        running = false;
        done = false;
        completed = false;
        timer = 0f;
        if (panelRoot != null) panelRoot.SetActive(false);
    }
}
