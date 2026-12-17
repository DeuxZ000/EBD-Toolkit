using UnityEngine;

/// <summary>
/// Keeps a world-space patient panel beside its patient, parallel to the
/// patient's side/bed edge. It is anchored to the patient and does not turn
/// toward the camera, so it never acquires a VR-style upward tilt.
/// </summary>
public class WorldPanelBillboard : MonoBehaviour
{
    public Transform patient;
    public float sideDistance = 0.95f;
    public float height = 1.35f;
    public bool onPatientRight = true;
    public float forwardOffset = 0f;

    private Camera cam;
    private Canvas canvas;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
    }

    private void OnEnable()
    {
        AlignToPatient();
    }

    private void LateUpdate()
    {
        AlignToPatient();
    }

    public void AlignToPatient()
    {
        if (patient == null) return;

        var view = PatientViewModeController.Instance;
        if (view != null && view.ActiveCamera != null && view.ActiveCamera.isActiveAndEnabled)
            cam = view.ActiveCamera;
        else if (cam == null || !cam.isActiveAndEnabled)
            cam = Camera.main;
        if (canvas != null && cam != null)
            canvas.worldCamera = cam;

        // Keep the panel beside the patient, but make its plane parallel to the
        // patient's front (normal = patient.forward). Using patient.right as the
        // normal made the flat panel perpendicular to the patient.
        var side = onPatientRight ? patient.right : -patient.right;
        side.y = 0f;
        if (side.sqrMagnitude < 0.0001f)
            side = onPatientRight ? patient.forward : -patient.forward;
        side.y = 0f;
        if (side.sqrMagnitude < 0.0001f)
            side = Vector3.right;
        side.Normalize();

        var normal = patient.forward;
        normal.y = 0f;
        if (normal.sqrMagnitude < 0.0001f)
            normal = Vector3.forward;
        normal.Normalize();

        var pos = patient.position + side * sideDistance + Vector3.up * height
                  + normal * forwardOffset;
        transform.position = pos;

        // The panel plane spans the patient's right/up axes, so it is parallel
        // to the patient's front instead of hanging perpendicular to them.
        // A world-space Canvas faces along local -Z, so point +Z away from the
        // camera's viewing direction (opposite the patient's facing direction).
        transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
    }
}
