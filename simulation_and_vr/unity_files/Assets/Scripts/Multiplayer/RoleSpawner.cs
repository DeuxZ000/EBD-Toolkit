using UnityEngine;

/// <summary>
/// Repositions the local XR Origin once the role is assigned, so the doctor starts
/// inside the cockpit and the nurse starts at the patient side.
/// Attach to the XR Origin root and assign the two spawn transforms.
/// </summary>
public class RoleSpawner : MonoBehaviour
{
    public Transform nurseSpawn;
    public Transform doctorSpawn;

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
        var spawn = role == PlayerRole.Doctor ? doctorSpawn : nurseSpawn;
        if (spawn == null)
        {
            Debug.LogWarning($"[RoleSpawner] No spawn set for role {role}; keeping current position.");
            return;
        }

        var position = spawn.position + Vector3.up * yOffset;

        var cc = GetComponent<CharacterController>();
        if (cc == null) cc = GetComponentInChildren<CharacterController>();
        if (cc != null) cc.enabled = false;

        transform.SetPositionAndRotation(position, spawn.rotation);

        if (cc != null) cc.enabled = true;

        Debug.Log($"[RoleSpawner] {role} spawned at {position}");
    }
}
