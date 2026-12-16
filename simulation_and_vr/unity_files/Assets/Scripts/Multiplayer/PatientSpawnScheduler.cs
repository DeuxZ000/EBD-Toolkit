using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Spawns the patients one at a time. Only the first patient is available when
/// the scene loads; the remaining patients become active once per
/// <see cref="spawnInterval"/> after the experiment session starts.
/// </summary>
public class PatientSpawnScheduler : MonoBehaviour
{
    public static PatientSpawnScheduler Instance { get; private set; }

    [Tooltip("Seconds between patient spawns.")]
    public float spawnInterval = 60f;

    [Tooltip("Legacy inspector array. Patient order is read from the scene so the first patient is included.")]
    public GameObject[] patients;

    private readonly List<PatientAgent> ordered = new List<PatientAgent>();
    private int activeCount;
    private float nextSpawnTime;
    private bool spawning;
    private bool initialized;

    private void Awake()
    {
        Instance = this;
        ResetSchedule();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Rebuild()
    {
        ordered.Clear();
        ordered.AddRange(Resources.FindObjectsOfTypeAll<PatientAgent>()
            .Where(p => p != null && p.gameObject.scene.IsValid())
            .OrderBy(PatientOrder)
            .ThenBy(p => p.name));
    }

    private static int PatientOrder(PatientAgent patient)
    {
        var name = patient.name;
        var end = name.Length;
        var start = end;
        while (start > 0 && char.IsDigit(name[start - 1])) start--;
        if (start < end && int.TryParse(name.Substring(start), out var number))
            return number;
        return name == "Patient_NPC" ? 1 : 1000;
    }

    /// <summary>Shows only the first patient and stops the spawn timer.</summary>
    public void ResetSchedule()
    {
        Instance = this;
        if (!initialized || ordered.Count == 0) Rebuild();
        initialized = true;
        spawning = false;
        nextSpawnTime = float.PositiveInfinity;

        for (var i = 0; i < ordered.Count; i++)
        {
            var patient = ordered[i];
            if (patient == null) continue;
            var shouldBeActive = i == 0;
            if (patient.gameObject.activeSelf != shouldBeActive)
                patient.gameObject.SetActive(shouldBeActive);
        }

        activeCount = ordered.Count > 0 ? 1 : 0;
    }

    /// <summary>Starts the one-per-minute spawn cycle at the beginning of a session.</summary>
    public void BeginSpawning()
    {
        // Start a fresh cycle from the first patient.
        ResetSchedule();
        if (ordered.Count == 0) return;

        spawning = true;
        nextSpawnTime = Time.time + Mathf.Max(0.1f, spawnInterval);
        Debug.Log($"[PatientSpawnScheduler] First patient active; next spawn in {spawnInterval:F1}s.");
    }

    /// <summary>
    /// Driven by PatientFlowCoordinator so this still works if the historical
    /// PatientSpawnScheduler object is not active while the session page is hidden.
    /// </summary>
    public void Tick()
    {
        if (!spawning || activeCount >= ordered.Count) return;
        if (Time.time < nextSpawnTime) return;

        var patient = ordered[activeCount];
        if (patient != null)
        {
            patient.gameObject.SetActive(true);
            Debug.Log($"[PatientSpawnScheduler] Spawned {patient.name} ({activeCount + 1}/{ordered.Count}).");
        }

        activeCount++;
        nextSpawnTime = Time.time + Mathf.Max(0.1f, spawnInterval);
        if (activeCount >= ordered.Count) spawning = false;
    }
}
