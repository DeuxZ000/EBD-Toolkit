using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ubiq.Messaging;
using Ubiq.Rooms;
using UnityEngine;

public enum PlayerRole
{
    Nurse,
    Doctor,
    Coordinator
}

/// <summary>
/// Assigns each participant a role (Doctor / Nurse / Coordinator). The peer with the
/// smallest uuid is the host; once the configured number of participants is present,
/// the host randomly assigns roles and broadcasts the mapping.
/// Place anywhere in the networked scene.
/// </summary>
public class RoleManager : NetworkedBehaviour
{
    public static RoleManager Instance { get; private set; }

    [Header("Role composition")]
    [Tooltip("Number of doctors to assign.")]
    public int doctorCount = 2;

    [Tooltip("Number of nurses to assign.")]
    public int nurseCount = 2;

    [Tooltip("Number of coordinators (observer / experimenter) to assign.")]
    public int coordinatorCount = 1;

    [Tooltip("Fallback used only when the role composition above is all zero.")]
    public int expectedParticipants = 2;

    public PlayerRole LocalRole { get; private set; } = PlayerRole.Nurse;
    public string LocalLabel { get; private set; } = "";
    public bool RoleAssigned { get; private set; }

    /// <summary>Total number of participants required by the role composition.</summary>
    public int RequiredParticipants
    {
        get
        {
            var sum = doctorCount + nurseCount + coordinatorCount;
            return sum > 0 ? sum : Mathf.Max(1, expectedParticipants);
        }
    }

    private readonly Dictionary<string, string> labelsByUuid = new Dictionary<string, string>();

    /// <summary>Role label for a peer, e.g. "Doctor 1", "Nurse 2", "Coordinator".</summary>
    public string GetLabel(string uuid)
    {
        return !string.IsNullOrEmpty(uuid) && labelsByUuid.TryGetValue(uuid, out var label) ? label : "";
    }

    private RoomClient roomClient;

    protected override void Awake()
    {
        base.Awake();
        Instance = this;

        // Scenes saved before the three-role composition existed only serialised
        // expectedParticipants, so the new counts can still be zero. Fall back to
        // the current experiment composition (2 doctors + 2 nurses + 1 coordinator).
        if (doctorCount + nurseCount + coordinatorCount <= 0)
        {
            doctorCount = 2;
            nurseCount = 2;
            coordinatorCount = 1;
        }
    }

    private void Start()
    {
        roomClient = RoomClient.Find(this);
        if (roomClient == null)
        {
            Debug.LogWarning("[RoleManager] No RoomClient; defaulting to single-player Nurse.");
            RoleAssigned = true;
            return;
        }
        StartCoroutine(AssignLoop());
    }

    private IEnumerator AssignLoop()
    {
        while (!RoleAssigned)
        {
            TryAssign();
            yield return new WaitForSeconds(0.5f);
        }
    }

    private void TryAssign()
    {
        if (RoleAssigned || roomClient == null || roomClient.Me == null) return;

        var uuids = roomClient.Peers
            .Select(p => p.uuid)
            .Append(roomClient.Me.uuid)
            .Where(u => !string.IsNullOrEmpty(u))
            .Distinct()
            .OrderBy(u => u, StringComparer.Ordinal)
            .ToList();

        var required = RequiredParticipants;
        if (uuids.Count < required) return;

        // Only the host (smallest uuid) performs the assignment.
        var me = roomClient.Me.uuid;
        if (uuids[0] != me) return;

        // Randomly pick which participants get which role.
        var shuffled = uuids.OrderBy(_ => UnityEngine.Random.value).ToList();

        var parts = new List<string>();
        var doctors = 0;
        var nurses = 0;
        var coordinators = 0;

        for (var i = 0; i < shuffled.Count; i++)
        {
            PlayerRole role;
            string label;

            if (i < doctorCount)
            {
                doctors++;
                role = PlayerRole.Doctor;
                label = "Doctor " + doctors;
            }
            else if (i < doctorCount + nurseCount)
            {
                nurses++;
                role = PlayerRole.Nurse;
                label = "Nurse " + nurses;
            }
            else
            {
                // Extra participants (including the configured coordinator slots)
                // become observers so they can never complete clinical steps.
                coordinators++;
                role = PlayerRole.Coordinator;
                label = coordinators > 1 ? "Coordinator " + coordinators : "Coordinator";
            }

            parts.Add(shuffled[i] + "=" + role + "=" + label);
        }

        var data = string.Join(";", parts);

        if (isNetworkActive) context.Send(JsonUtility.ToJson(new Msg { type = "roles", data = data }));
        Apply(data);
    }

    public override void ProcessMessage(ReferenceCountedSceneGraphMessage message)
    {
        var msg = JsonUtility.FromJson<Msg>(message.ToString());
        if (msg.type == "roles") Apply(msg.data);
    }

    private void Apply(string data)
    {
        if (roomClient == null || roomClient.Me == null) return;
        var me = roomClient.Me.uuid;

        var found = false;
        foreach (var part in data.Split(';'))
        {
            var kv = part.Split('=');
            if (kv.Length < 3) continue;

            labelsByUuid[kv[0]] = kv[2];
            if (kv[0] == me)
            {
                LocalRole = ParseRole(kv[1]);
                LocalLabel = kv[2];
                found = true;
            }
        }

        if (found)
        {
            RoleAssigned = true;
            Debug.Log($"[RoleManager] Assigned: {LocalRole} ({LocalLabel})");
        }
    }

    private static PlayerRole ParseRole(string value)
    {
        if (string.Equals(value, "Doctor", StringComparison.OrdinalIgnoreCase)) return PlayerRole.Doctor;
        if (string.Equals(value, "Coordinator", StringComparison.OrdinalIgnoreCase)) return PlayerRole.Coordinator;
        return PlayerRole.Nurse;
    }

    [Serializable]
    private struct Msg
    {
        public string type;
        public string data;
    }
}
