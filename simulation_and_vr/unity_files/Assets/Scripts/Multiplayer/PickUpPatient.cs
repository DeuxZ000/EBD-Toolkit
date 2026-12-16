using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Put this on the "Pick up patient" button. Clicking it sends the nearest
/// patient that has not reached its bed yet to walk to its bed.
/// </summary>
public class PickUpPatient : MonoBehaviour
{
    private void Awake()
    {
        var button = GetComponent<Button>();
        if (button != null) button.onClick.AddListener(PickUp);
    }

    public void PickUp()
    {
        var cam = Camera.main;
        PatientAgent best = null;
        var bestDist = float.MaxValue;

        foreach (var pa in FindObjectsOfType<PatientAgent>())
        {
            if (!pa.gameObject.activeInHierarchy || pa.HasReachedDestination) continue;
            var d = cam != null ? Vector3.Distance(pa.transform.position, cam.transform.position) : 0f;
            if (d < bestDist) { bestDist = d; best = pa; }
        }

        if (best != null) best.InteractLocal();
    }
}
