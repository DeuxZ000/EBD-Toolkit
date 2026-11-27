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
    Doctor
}

/// <summary>
/// Assigns each participant a role (Doctor / Nurse). The peer with the smallest
/// uuid is the host; once the expected number of participants is present, the host
/// randomly assigns roles (half doctors, half nurses) and broadcasts the mapping.
/// Place anywhere in the networked scene.
/// </summary>
public class RoleManager : NetworkedBehaviour
{
    public static RoleManager Instance { get; private set; }

    [Tooltip("How many participants must be present before roles are assigned (2 = one doctor + one nurse).")]
    public int expectedParticipants = 2;

    public PlayerRole LocalRole { get; private set; } = PlayerRole.Nurse;
    public string LocalLabel { get; private set; } = "";
    public bool RoleAssigned { get; private set; }

    private readonly Dictionary<string, string> labelsByUuid = new Dictionary<string, string>();

    /// <summary>Role label for a peer, e.g. "Doctor 1", "Nurse 2".</summary>
    public string GetLabel(string uuid)
    {
        return !string.IsNullOrEmpty(uuid) && labelsByUuid.TryGetValue(uuid, out var label) ? label : "";
    }

    private RoomClient roomClient;

    protected override void Awake()
    {
        base.Awake();
        Instance = this;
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

        if (uuids.Count < expectedParticipants) return;

        // Only the host (smallest uuid) performs the assignment.
        var me = roomClient.Me.uuid;
        if (uuids[0] != me) return;

        // Randomly pick which participants are doctors.
        var shuffled = uuids.OrderBy(_ => UnityEngine.Random.value).ToList();
        var doctorCount = Mathf.Max(1, shuffled.Count / 2);

        var parts = new List<string>();
        var doctorIndex = 0;
        var nurseIndex = 0;
        for (var i = 0; i < shuffled.Count; i++)
        {
            var isDoctor = i < doctorCount;
            var role = isDoctor ? PlayerRole.Doctor : PlayerRole.Nurse;
            var label = isDoctor ? "Doctor " + (++doctorIndex) : "Nurse " + (++nurseIndex);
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
                LocalRole = kv[1] == "Doctor" ? PlayerRole.Doctor : PlayerRole.Nurse;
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

    [Serializable]
    private struct Msg
    {
        public string type;
        public string data;
    }
}
