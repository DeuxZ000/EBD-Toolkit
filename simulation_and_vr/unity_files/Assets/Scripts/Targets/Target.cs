using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Legacy step marker. The concurrent experiment no longer drives the flow from
/// Targets: each PatientAgent owns its 1..8 steps and completes them through its
/// own panels. Targets remain in the scene only so the per-patient coordinator can
/// resolve Step 1..8 references/positions; their visual/trigger/button logic is off.
/// </summary>
[RequireComponent(typeof(Collider), typeof(MeshRenderer))]
public class Target : MonoBehaviour
{
    public int Number;
    public string Description;

    [Tooltip("Legacy field; kept so existing scene references still deserialize.")]
    public bool requireInteraction = false;

    [Tooltip("Legacy field; kept so existing scene references still deserialize.")]
    public bool allowDirectCompletion = true;

    public string interactionHint;
    public UnityEvent onTargetCompleted;
    public bool keepMeshVisible = false;
    public UnityEngine.UI.Button interactionButton;
    public bool buttonCompletesTarget = true;

    private void Start()
    {
        var col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        var meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null) meshRenderer.enabled = false;

        if (interactionButton != null)
            interactionButton.gameObject.SetActive(false);
    }

    // Legacy completion entry points. Kept as no-ops so older scripts compile and
    // cannot accidentally re-enter the removed global-Target flow.
    public void CompleteByInteraction() { }
    public void CompleteByRay() { }
    public void ForceComplete() { }
}
