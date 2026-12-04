using System.Linq;
using Assets.Scripts;
using Ubiq.Messaging;
using Ubiq.Rooms;
using UnityEngine;

/// <summary>Implemented by per-trial panels that must be cleared between conditions.</summary>
public interface ITrialResettable
{
    void ResetTrial();
}

/// <summary>
/// Switches the whole cockpit module per condition (A/B/C/D) in one public scene.
/// - 4 slots (assign cockpit prefabs)
/// - counterbalanced order (conditionOrder)
/// - host-authoritative broadcast
/// - resets per-trial state when switching (ITrialResettable)
/// Press C (experimenter) to start the next condition.
/// </summary>
public class CockpitConditionManager : NetworkedBehaviour
{
    [Header("Cockpit")]
    public Transform cockpitRoot;
    [Tooltip("The original cockpit used for the PRACTICE session; hidden once the first real condition starts.")]
    public GameObject practiceCockpit;
    public GameObject[] cockpitModules = new GameObject[4];
    [Tooltip("If true: instantiate the prefab and destroy the previous. If false: activate/deactivate scene objects.")]
    public bool spawnAsPrefab = true;

    [Header("Order (counterbalance per team)")]
    [Tooltip("When true, conditionOrder is generated from a Latin square using teamIndex.")]
    public bool useLatinSquare = true;
    [Tooltip("Team number; drives the Latin-square row. Set per session/team.")]
    public int teamIndex = 0;
    [Tooltip("Number of layouts (usually 4).")]
    public int layoutCount = 4;
    public int[] conditionOrder = { 0, 1, 2, 3 };

    [Header("Experimenter")]
    public KeyCode nextConditionKey = KeyCode.C;

    public int ConditionPosition { get; private set; } = -1;
    public int CurrentModule { get; private set; } = -1;

    private GameObject active;

    public static CockpitConditionManager Instance { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        Instance = this;
    }

    public bool HasNextCondition => conditionOrder != null && ConditionPosition + 1 < conditionOrder.Length;

    private bool IsHost
    {
        get
        {
            var room = RoomClient.Find(this);
            if (room == null || room.Me == null) return true;
            var me = room.Me.uuid;
            foreach (var p in room.Peers)
                if (p != null && p.uuid != me && string.CompareOrdinal(me, p.uuid) > 0) return false;
            return true;
        }
    }

    private void Start()
    {
        if (cockpitRoot == null)
        {
            var go = GameObject.Find("CockpitRoot");
            if (go != null) cockpitRoot = go.transform;
        }

        if (useLatinSquare)
            conditionOrder = BuildLatinSquare(teamIndex, Mathf.Max(1, layoutCount));

        Debug.Log("[Condition] order = " + string.Join(",", conditionOrder) + " (team " + teamIndex + ")");

        // -1 = practice session (the original cockpit). The first module only starts
        // after the practice's 8 steps are finished.
        ConditionPosition = -1;
        if (practiceCockpit == null) practiceCockpit = GameObject.Find("01_Cockpit");
    }

    /// <summary>Cyclic Latin square: team 0 -> 0,1,2,3 ; team 1 -> 1,2,3,0 ; ...</summary>
    private static int[] BuildLatinSquare(int team, int n)
    {
        var order = new int[n];
        for (var i = 0; i < n; i++) order[i] = ((i + team) % n + n) % n;
        return order;
    }

    private void Update()
    {
        if (nextConditionKey == KeyCode.None || !Input.GetKeyDown(nextConditionKey)) return;

        if (IsHost)
        {
            StartNextCondition();
            return;
        }

        // A coordinator may run on a client that is not the Ubiq host, so forward
        // the request and let the host apply it for everyone.
        var rm = RoleManager.Instance;
        if (rm != null && rm.RoleAssigned && rm.LocalRole == PlayerRole.Coordinator)
        {
            try { context.Send(JsonUtility.ToJson(new Msg { type = "next" })); }
            catch (System.Exception e) { Debug.LogWarning($"[Condition] next request failed: {e.Message}"); }
        }
    }

    /// <summary>Experimenter: start the next layout in the counterbalanced order.</summary>
    public void StartNextCondition()
    {
        if (!IsHost) return;

        ConditionPosition++;
        if (conditionOrder == null || ConditionPosition >= conditionOrder.Length)
        {
            Debug.Log("[Condition] All conditions done.");
            return;
        }

        var module = conditionOrder[ConditionPosition];
        if (isNetworkActive)
            context.Send(JsonUtility.ToJson(new Msg { type = "condition", index = module, pos = ConditionPosition }));

        ApplyCondition(module, ConditionPosition, true);
    }

    /// <summary>Shows the transition page (Practice/Session finished) and waits for Continue.</summary>
    public void ShowTransitionAndWait()
    {
        if (HasNextCondition)
        {
            var label = ConditionPosition < 0
                ? "Practice session finished"
                : "Session " + (ConditionPosition + 1) + " finished";
            SessionTransitionPanel.Show(label, StartNextCondition);
        }
        else
        {
            SessionTransitionPanel.Show("All sessions finished", EndExperiment);
        }
    }

    private void EndExperiment()
    {
        var overview = Resources.FindObjectsOfTypeAll<TrialOverview>().FirstOrDefault();
        if (overview != null) overview.FinishExperiment();
        else Debug.Log("[Condition] All sessions finished.");
    }

    public override void ProcessMessage(ReferenceCountedSceneGraphMessage message)
    {
        var m = JsonUtility.FromJson<Msg>(message.ToString());
        if (m.type == "next")
        {
            if (IsHost) StartNextCondition();
            return;
        }
        if (m.type == "condition") ApplyCondition(m.index, m.pos, true);
    }

    private void ApplyCondition(int module, int pos, bool restartFlow)
    {
        CurrentModule = module;
        ConditionPosition = pos;

        // Practice is over once a real condition starts.
        if (pos >= 0 && practiceCockpit != null && practiceCockpit.activeSelf)
            practiceCockpit.SetActive(false);

        if (active != null)
        {
            if (spawnAsPrefab) Destroy(active);
            else active.SetActive(false);
            active = null;
        }

        if (cockpitModules != null && module >= 0 && module < cockpitModules.Length && cockpitModules[module] != null)
        {
            var parent = cockpitRoot != null ? cockpitRoot : transform;
            if (spawnAsPrefab)
            {
                active = Instantiate(cockpitModules[module], parent);
            }
            else
            {
                active = cockpitModules[module];
                active.transform.SetParent(parent, true);
                active.SetActive(true);
            }
        }
        else
        {
            Debug.LogWarning($"[Condition] cockpitModules[{module}] is empty.");
        }

        ResetAll();
        ExperimentLogger.Log("condition", $"pos={pos} module={module}");
        Debug.Log($"[Condition] pos={pos} module={module}");

        if (restartFlow)
        {
            var spawner = UnityEngine.Object.FindObjectOfType<RoleSpawner>();
            if (spawner != null) spawner.TeleportToSpawn();
            RestartTrialOverview();
        }
    }

    private void RestartTrialOverview()
    {
        var overview = Resources.FindObjectsOfTypeAll<TrialOverview>().FirstOrDefault();
        if (overview != null) overview.RestartFlow();
    }

    private void ResetAll()
    {
        foreach (var mb in Object.FindObjectsOfType<MonoBehaviour>(true))
            if (mb is ITrialResettable r) r.ResetTrial();
    }

    [System.Serializable]
    private struct Msg
    {
        public string type;
        public int index;
        public int pos;
    }
}
