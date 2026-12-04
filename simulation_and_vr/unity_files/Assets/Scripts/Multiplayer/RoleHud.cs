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
    public string coordinatorText = "Coordinator - guide the team";

    private void Update()
    {
        if (label == null) return;

        var rm = RoleManager.Instance;
        if (rm != null && rm.RoleAssigned)
        {
            // Coordinators get an explicit instruction instead of just the role
            // name; everyone else shows the numbered label ("Doctor 2").
            var roleName = rm.LocalRole == PlayerRole.Coordinator
                ? coordinatorText
                : rm.LocalLabel;

            if (string.IsNullOrEmpty(roleName))
            {
                roleName = rm.LocalRole == PlayerRole.Doctor ? doctorText
                         : rm.LocalRole == PlayerRole.Nurse ? nurseText
                         : coordinatorText;
            }

            label.text = string.Format(format, roleName);
        }
        else
        {
            label.text = waitingText;
        }
    }
}
