using UnityEngine;

/// <summary>
/// Repositions the local XR Origin once the role is assigned so the doctor starts
/// inside the cockpit, the nurse starts at the patient side, and the coordinator
/// starts at an observation point.
///
/// Multiple participants can share a role. Per-slot spawn transforms are used when
/// provided; otherwise everyone sharing a base spawn is offset sideways according
/// to their label number (Doctor 1, Doctor 2, ...).
/// </summary>
public class RoleSpawner : MonoBehaviour
{
    [Header("Base spawn points")]
    public Transform nurseSpawn;
    public Transform doctorSpawn;
    public Transform coordinatorSpawn;

    [Header("Optional per-slot spawn points")]
    [Tooltip("Overrides the base nurse spawn for Nurse 1, Nurse 2, ...")]
    public Transform[] nurseSpawns;

    [Tooltip("Overrides the base doctor spawn for Doctor 1, Doctor 2, ...")]
    public Transform[] doctorSpawns;

    [Tooltip("Overrides the base coordinator spawn for Coordinator 1, ...")]
    public Transform[] coordinatorSpawns;

    [Header("Placement")]
    [Tooltip("Sideways distance between participants sharing the same base spawn point.")]
    public float spawnSpacing = 0.9f;

    [Tooltip("Extra vertical offset applied on top of the spawn transform.")]
    public float yOffset = 0f;

    [Tooltip("Seconds to wait after the role is assigned before teleporting (lets the player read the role).")]
    public float spawnDelay = 3f;

    private bool done;
    private float assignedAt = -1f;

    private void Update()
    {
        if (done) return;

        var rm = RoleManager.Instance;
        if (rm == null || !rm.RoleAssigned) return;

        if (assignedAt < 0f) assignedAt = Time.time;
        if (Time.time - assignedAt < spawnDelay) return;

        done = true;
        TeleportToSpawn();
    }

    /// <summary>Teleports the local XR Origin to the current role's spawn point.</summary>
    public void TeleportToSpawn()
    {
        var rm = RoleManager.Instance;
        var role = rm != null && rm.RoleAssigned ? rm.LocalRole : PlayerRole.Nurse;
        var index = ParseIndex(rm != null ? rm.LocalLabel : null);
        var count = RoleCount(rm, role);

        if (!TryGetPose(role, index, count, out var position, out var rotation))
        {
            Debug.LogWarning($"[RoleSpawner] No spawn set for role {role}; keeping current position.");
            return;
        }

        position += Vector3.up * yOffset;

        var cc = GetComponent<CharacterController>();
        if (cc == null) cc = GetComponentInChildren<CharacterController>();
        if (cc != null) cc.enabled = false;

        transform.SetPositionAndRotation(position, rotation);

        if (cc != null) cc.enabled = true;

        Debug.Log($"[RoleSpawner] {role} {index}/{count} spawned at {position}");
    }

    private bool TryGetPose(PlayerRole role, int index, int count,
                            out Vector3 position, out Quaternion rotation)
    {
        // 1. Explicit per-slot spawn transform.
        var slot = SlotSpawn(role, index);
        if (slot != null)
        {
            position = slot.position;
            rotation = slot.rotation;
            return true;
        }

        // 2. Shared base spawn point, spread sideways by index.
        Transform baseSpawn = role == PlayerRole.Doctor ? doctorSpawn
                           : role == PlayerRole.Nurse ? nurseSpawn
                           : coordinatorSpawn;

        if (baseSpawn != null)
        {
            position = baseSpawn.position;
            rotation = baseSpawn.rotation;

            if (count > 1)
            {
                var offset = (index - 1) - (count - 1) * 0.5f;
                position += baseSpawn.right * offset * spawnSpacing;
            }
            return true;
        }

        // 3. Coordinator convenience: a scene object named CoordinatorSpawnpoint.
        if (role == PlayerRole.Coordinator)
        {
            var found = GameObject.Find("CoordinatorSpawnpoint");
            if (found != null)
            {
                position = found.transform.position;
                rotation = found.transform.rotation;
                return true;
            }

            // 4. Last resort: stand beside/behind the nurses so the coordinator can observe.
            if (nurseSpawn != null)
            {
                position = nurseSpawn.position + nurseSpawn.right * 2.2f - nurseSpawn.forward * 1.2f;
                rotation = nurseSpawn.rotation;
                return true;
            }
        }

        position = default(Vector3);
        rotation = default(Quaternion);
        return false;
    }

    private Transform SlotSpawn(PlayerRole role, int index)
    {
        Transform[] slots = role == PlayerRole.Doctor ? doctorSpawns
                          : role == PlayerRole.Nurse ? nurseSpawns
                          : coordinatorSpawns;

        if (slots != null && index >= 1 && index <= slots.Length)
            return slots[index - 1];

        return null;
    }

    private static int RoleCount(RoleManager rm, PlayerRole role)
    {
        if (rm == null) return 1;

        switch (role)
        {
            case PlayerRole.Doctor: return Mathf.Max(1, rm.doctorCount);
            case PlayerRole.Nurse: return Mathf.Max(1, rm.nurseCount);
            default: return Mathf.Max(1, rm.coordinatorCount);
        }
    }

    private static int ParseIndex(string label)
    {
        if (string.IsNullOrEmpty(label)) return 1;

        var parts = label.Split(' ');
        if (parts.Length > 0 && int.TryParse(parts[parts.Length - 1], out var n) && n > 0)
            return n;

        return 1;
    }
}
