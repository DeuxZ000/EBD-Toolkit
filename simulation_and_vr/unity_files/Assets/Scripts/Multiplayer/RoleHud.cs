using TMPro;
using UnityEngine;

/// <summary>
/// Updates a pre-built HUD text with the locally assigned role. The HUD itself lives
/// in the scene/prefab (Canvas + background + text) so it can be adjusted in the Editor.
/// </summary>
public class RoleHud : MonoBehaviour
{
    [Tooltip("Text element that shows the role.")]
    public TMP_Text label;

    [Tooltip("Shown until a role is assigned.")]
    public string waitingText = "Waiting for role assignment...";

    [Tooltip("Format string; {0} is replaced by the role name.")]
    public string format = "You have been assigned: {0}";

    public string doctorText = "Doctor";
    public string nurseText = "Nurse";

    private void Update()
    {
        if (label == null) return;

        var rm = RoleManager.Instance;
        if (rm != null && rm.RoleAssigned)
            label.text = string.Format(format, rm.LocalRole == PlayerRole.Doctor ? doctorText : nurseText);
        else
            label.text = waitingText;
    }
}
