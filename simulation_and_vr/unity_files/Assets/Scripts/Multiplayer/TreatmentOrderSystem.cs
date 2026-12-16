using System;
using TMPro;
using Ubiq.Messaging;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Step 5 (Treatment) as a referential communication task.
///   Doctor: select drug/dose/route (their order) and confirm. The order is
///           broadcast to the nurse client but never displayed there.
///   Nurse : select drug/dose/route and administer. The selection is compared
///           with the doctor's order to measure transmission fidelity.
/// </summary>
public class TreatmentOrderSystem : NetworkedBehaviour, ITrialResettable
{
    [Header("Flow")]
    public Target step5Target;
    public Transform patient;
    public PatientAgent patientAgent;
    public float showDistance = 2.4f;
    public float panelDistance = 0.7f;
    public float panelHeight = 1.35f;
    public bool onPatientRight = true;

    [Header("Order options")]
    public string[] drugs = { "Drug A", "Drug B", "Drug C" };
    public string[] doses = { "1 unit", "2 units", "3 units" };
    public string[] routes = { "IV", "IM" };

    private Camera cam;
    private GameObject panelRoot;
    private TMP_Text titleText;
    private TMP_Text descText;
    private TMP_Text statusText;
    private TMP_Text gapText;
    private Button primaryButton;
    private TMP_Text primaryLabel;
    private readonly Button[][] optionButtons = new Button[3][];

    private readonly int[] localSel = { -1, -1, -1 };     // doctor order / nurse selection
    private readonly int[] receivedOrder = { -1, -1, -1 }; // nurse only
    private bool orderSent;      // doctor
    private bool orderReceived;  // nurse
    private bool completed;      // nurse
    private bool forceShow;
    private bool hintShown;
    private bool receivedHintShown;
    private long orderMs = -1;

    private static readonly Color NormalColor = new Color(0.2f, 0.28f, 0.4f);
    private static readonly Color SelectedColor = new Color(0.2f, 0.55f, 0.85f);

    private bool IsDoctor => RoleManager.Instance != null &&
                             RoleManager.Instance.RoleAssigned &&
                             RoleManager.Instance.LocalRole == PlayerRole.Doctor;

    private bool IsCoordinator => RoleManager.Instance != null &&
                                  RoleManager.Instance.RoleAssigned &&
                                  RoleManager.Instance.LocalRole == PlayerRole.Coordinator;

    public bool OrderSent => orderSent;
    public bool CanAdministerNow => orderReceived || IsSolo;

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
        if (step5Target == null)
        {
            foreach (var t in FindObjectsOfType<Target>(true))
                if (t.Number == 5) { step5Target = t; break; }
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        if (cam == null) cam = Camera.main;
        if (cam == null || patient == null || patientAgent == null) return;

        var stepNumber = step5Target != null ? step5Target.Number : 5;
        var isStep = patientAgent.step == stepNumber;
        var near = Vector3.Distance(patient.position, cam.transform.position) <= showDistance;
        var arrived = patientAgent.HasReachedDestination;
        var focused = PatientFlowCoordinator.IsFocused(patientAgent, IsDoctor);

        // All step-5 panels belong to a patient and only appear once that
        // patient has arrived at the bedside and the viewer is close enough.
        var show = !IsCoordinator && isStep && (forceShow || (focused && near && arrived)) &&
                   !completed && !(IsDoctor && orderSent);

        if (!isStep) { hintShown = false; receivedHintShown = false; }

        if (panelRoot != null && panelRoot.activeSelf != show) panelRoot.SetActive(show);
        if (show)
        {
            UpdateContent();

            if (!hintShown)
            {
                hintShown = true;
                TopHud.Show(IsDoctor
                    ? "Select the treatment order, then tell the nurse."
                    : "Go to the doctor and ask for the treatment order.", 4f);
            }

            if (!IsDoctor && orderReceived && !receivedHintShown)
            {
                receivedHintShown = true;
                TopHud.Show("Order received — select drug / dose / route and administer.", 3f);
            }
        }
    }

    private void UpdateContent()
    {
        titleText.text = IsDoctor ? "5. Treatment (Doctor)" : "5. Treatment (Nurse)";

        if (IsDoctor)
        {
            descText.text = "Choose the treatment order and tell the nurse.";
            gapText.text = "Diagnostics: unknown — waiting for the nurse's report";
            gapText.gameObject.SetActive(true);
            statusText.text = orderSent ? "Order sent to the nurse."
                : (AllSelected() ? "Ready to confirm." : "Select drug / dose / route.");
            primaryLabel.text = orderSent ? "Order Sent" : "Confirm Order";
            primaryButton.interactable = !orderSent && AllSelected();
        }
        else
        {
            descText.text = "Administer the doctor's order.";
            if (gapText != null) gapText.gameObject.SetActive(false);
            statusText.text = orderReceived
                ? "Order received — select drug / dose / route and administer."
                : (IsSolo ? "Solo mode — select and administer." : "Go to the doctor and ask for the treatment order.");
            primaryLabel.text = "Administer";
            primaryButton.interactable = (orderReceived || IsSolo) && !completed && AllSelected();
        }

        RefreshColors();
    }

    private bool AllSelected()
    {
        return localSel[0] >= 0 && localSel[1] >= 0 && localSel[2] >= 0;
    }

    private void Select(int attribute, int value)
    {
        localSel[attribute] = value;
    }

    private void RefreshColors()
    {
        for (var a = 0; a < 3; a++)
        {
            if (optionButtons[a] == null) continue;
            for (var v = 0; v < optionButtons[a].Length; v++)
            {
                var img = optionButtons[a][v].GetComponent<Image>();
                if (img != null) img.color = (localSel[a] == v) ? SelectedColor : NormalColor;
            }
        }
    }

    private void OnPrimary()
    {
        if (IsDoctor)
        {
            if (orderSent || !AllSelected()) return;
            orderSent = true;
            orderMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            SendOrder();
            ExperimentLogger.Log("order",
                $"drug={localSel[0]} dose={localSel[1]} route={localSel[2]}");
            NotebookPanel.Add($"Treatment order: {drugs[localSel[0]]}, {doses[localSel[1]]}, {routes[localSel[2]]}");
        }
        else
        {
            if ((!orderReceived && !IsSolo) || completed || !AllSelected()) return;
            completed = true;

            var execMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var solo = receivedOrder[0] < 0;
            var fd = !solo && localSel[0] == receivedOrder[0];
            var fdo = !solo && localSel[1] == receivedOrder[1];
            var fr = !solo && localSel[2] == receivedOrder[2];
            var trial = solo || (fd && fdo && fr);
            var latency = orderMs > 0 ? execMs - orderMs : -1;
            var error = trial ? "none" : ((!fd ? "drug " : "") + (!fdo ? "dose " : "") + (!fr ? "route" : "")).Trim();

            ExperimentLogger.Log("execute",
                $"solo={solo} order={receivedOrder[0]}/{receivedOrder[1]}/{receivedOrder[2]} " +
                $"exec={localSel[0]}/{localSel[1]}/{localSel[2]} " +
                $"fidelity={trial} drug={fd} dose={fdo} route={fr} " +
                $"latency_ms={latency} error={error}");

            if (patientAgent != null)
                patientAgent.CompleteStep(5);
        }
    }

    // ----- Networking -----

    [Serializable]
    private struct OrderMsg
    {
        public string type;
        public int drug;
        public int dose;
        public int route;
        public long ms;
    }

    private void SendOrder()
    {
        if (!isNetworkActive) return;
        var msg = new OrderMsg
        {
            type = "order",
            drug = localSel[0],
            dose = localSel[1],
            route = localSel[2],
            ms = orderMs
        };
        context.Send(JsonUtility.ToJson(msg));
    }

    public override void ProcessMessage(ReferenceCountedSceneGraphMessage message)
    {
        var msg = JsonUtility.FromJson<OrderMsg>(message.ToString());
        if (msg.type != "order") return;

        receivedOrder[0] = msg.drug;
        receivedOrder[1] = msg.dose;
        receivedOrder[2] = msg.route;
        orderMs = msg.ms;
        orderReceived = true;
    }

    // ----- UI -----

    public void ForceShow(bool show)
    {
        forceShow = show;
        if (!show && panelRoot != null) panelRoot.SetActive(false);
        else if (show && panelRoot != null) panelRoot.SetActive(true);
    }

    private void BuildUI()
    {
        var rt = ScreenPanelHost.CreateWindow("TreatmentOrderPanel", 900f, 820f,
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
        vlg.spacing = 10f;
        vlg.padding = new RectOffset(10, 10, 10, 10);
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth = true;

        titleText = MakeText(layoutGo.transform, "", 38f, TextAlignmentOptions.Center, new Color(0.9f, 0.95f, 1f), 56f);
        descText = MakeText(layoutGo.transform, "", 26f, TextAlignmentOptions.TopLeft, new Color(0.82f, 0.88f, 0.95f), 60f);
        gapText = MakeText(layoutGo.transform, "", 22f, TextAlignmentOptions.TopLeft, new Color(1f, 0.82f, 0.45f), 34f);
        statusText = MakeText(layoutGo.transform, "", 24f, TextAlignmentOptions.TopLeft, new Color(1f, 0.9f, 0.55f), 50f);

        var groups = new[] { "Drug", "Dose", "Route" };
        for (var a = 0; a < 3; a++)
        {
            MakeText(layoutGo.transform, groups[a], 24f, TextAlignmentOptions.Left, new Color(0.7f, 0.8f, 0.9f), 30f);

            var rowGo = new GameObject("Row " + groups[a], typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(layoutGo.transform, false);
            var h = rowGo.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = false;

            var options = a == 0 ? drugs : a == 1 ? doses : routes;
            optionButtons[a] = new Button[options.Length];
            for (var v = 0; v < options.Length; v++)
            {
                var attribute = a;
                var value = v;
                optionButtons[a][v] = MakeButton(rowGo.transform, options[v], () => Select(attribute, value));
            }
        }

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
        RoundedRectImage.Apply(img, RoundedRectImage.ContainerRadius);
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
    }

    /// <summary>Performs the next treatment action for the first-person operation mode.</summary>
    public bool PerformOperationAction()
    {
        if (patientAgent == null || completed) return false;

        if (IsDoctor)
        {
            if (orderSent) return false;
            if (!AllSelected())
            {
                localSel[0] = 0;
                localSel[1] = 0;
                localSel[2] = 0;
                UpdateContent();
            }
            OnPrimary();
            return true;
        }

        if (!orderReceived && !IsSolo) return false;

        if (!AllSelected())
        {
            if (orderReceived)
            {
                for (var i = 0; i < 3; i++) localSel[i] = receivedOrder[i];
            }
            else
            {
                localSel[0] = 0;
                localSel[1] = 0;
                localSel[2] = 0;
            }
            UpdateContent();
        }

        OnPrimary();
        return true;
    }

    public void ResetTrial()
    {
        forceShow = false;
        orderSent = false;
        orderReceived = false;
        completed = false;
        localSel[0] = localSel[1] = localSel[2] = -1;
        receivedOrder[0] = receivedOrder[1] = receivedOrder[2] = -1;
        orderMs = -1;
        hintShown = false;
        receivedHintShown = false;
        if (panelRoot != null) panelRoot.SetActive(false);
        RefreshColors();
    }
}
