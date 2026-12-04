using System.Collections;
using UnityEngine;

/// <summary>
/// Makes a patient walk from its spawn position to its fixed bed as soon as the
/// scene starts, without waiting for a player interaction.
///
/// Used by the additional patient NPCs that are only there to populate the beds.
/// The original patient keeps its step-1 interaction flow.
/// </summary>
[RequireComponent(typeof(PatientAgent))]
public class AutoWalkToBed : MonoBehaviour
{
    [Tooltip("Seconds to wait before starting to walk. Stagger this for several patients.")]
    public float delay = 0f;

    [Tooltip("Optional override. Defaults to the PatientAgent's destination.")]
    public Transform bedOverride;

    private PatientAgent patient;

    private void Awake()
    {
        patient = GetComponent<PatientAgent>();
    }

    private IEnumerator Start()
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        var bed = bedOverride != null ? bedOverride : patient.destination;
        if (bed == null)
        {
            Debug.LogWarning($"[AutoWalkToBed] {name}: no bed destination assigned.");
            yield break;
        }

        patient.MoveTo(bed);
        Debug.Log($"[AutoWalkToBed] {name} walking to {bed.name}.");
    }
}
