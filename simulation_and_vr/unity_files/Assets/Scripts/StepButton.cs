using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A single shared "step" button. It shows only while the current trial's target
/// is nearby (or for the whole step, if RequireProximity is off), updates its label
/// to the step description, and advances to the next step when clicked.
/// This replaces per-step buttons so the UI does not stay on screen all the time.
/// </summary>
public class StepButton : MonoBehaviour
{
    [Tooltip("The shared UI button.")]
    public Button Button;

    [Tooltip("Optional label that shows the current step description.")]
    public TMP_Text Label;

    [Tooltip("When true, the button only appears when the player is within InteractDistance of the current step's target.")]
    public bool RequireProximity = true;

    [Tooltip("Distance (metres) at which the button appears when RequireProximity is on.")]
    public float InteractDistance = 3f;

    [Tooltip("Player camera used for the proximity check. Defaults to Camera.main.")]
    public Transform PlayerCamera;

    private Target[] targets;

    private void Awake()
    {
        if (PlayerCamera == null && Camera.main != null) PlayerCamera = Camera.main.transform;
        targets = FindObjectsOfType<Target>(true);
    }

    private void Start()
    {
        if (Button != null) Button.onClick.AddListener(OnClick);
        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (Button != null) Button.onClick.RemoveListener(OnClick);
    }

    private void Update()
    {
        var target = CurrentTarget();
        var show = false;

        if (target != null)
        {
            show = !RequireProximity || IsPlayerNear(target.transform.position);
            if (show && Label != null) Label.text = target.Description;
        }

        SetVisible(show);
    }

    private bool IsPlayerNear(Vector3 position)
    {
        var cam = PlayerCamera != null ? PlayerCamera : (Camera.main != null ? Camera.main.transform : null);
        return cam != null && Vector3.Distance(position, cam.position) <= InteractDistance;
    }

    private Target CurrentTarget()
    {
        var id = Database.CurrentTrial.TargetId;
        if (id == -1) return null;

        if (targets == null || targets.Length == 0) targets = FindObjectsOfType<Target>(true);
        foreach (var t in targets)
            if (t != null && t.Number == id)
                return t;
        return null;
    }

    private void SetVisible(bool visible)
    {
        if (Button != null && Button.gameObject.activeSelf != visible)
            Button.gameObject.SetActive(visible);
    }

    private void OnClick()
    {
        var target = CurrentTarget();
        if (target != null) target.CompleteByRay();
    }
}
