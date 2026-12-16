using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Centralized ED tracking board with up to 4 patient columns. The UI is built in the
/// scene by PatientStatusBoardSetup (editable). Shows public status only:
/// bed, patient, phase, elapsed. No vitals/allergies/orders.
/// </summary>
public class PatientStatusBoard : MonoBehaviour
{
    [Header("Patient slots (max 4)")]
    public PatientAgent[] slots = new PatientAgent[4];

    [Header("Column UI")]
    public TMP_Text[] bedTexts = new TMP_Text[4];
    public TMP_Text[] statusTexts = new TMP_Text[4];
    public TMP_Text[] elapsedTexts = new TMP_Text[4];
    public Image[] statusBars = new Image[4];

    private static readonly string[] StepLabels =
    {
        "Placement", "Assessment", "Evaluation", "Diagnostics",
        "Treatment", "Reassessment", "Disposition", "Discharge"
    };

    private void Update()
    {
        var emptyColor = new Color(0.32f, 0.32f, 0.32f);

        for (var i = 0; i < 4; i++)
        {
            var slot = slots != null && i < slots.Length ? slots[i] : null;
            var has = slot != null && slot.gameObject.activeInHierarchy;
            var step = has ? Mathf.Clamp(slot.step, 0, StepLabels.Length + 1) : 0;
            var label = step > 8 ? "Complete" : (step >= 1 ? StepLabels[step - 1] : "Waiting");
            var activeColor = step >= 1
                ? new Color(0.984f, 0.549f, 0f)
                : new Color(0.6f, 0.6f, 0.6f);

            if (bedTexts != null && i < bedTexts.Length && bedTexts[i] != null)
                bedTexts[i].text = has
                    ? (string.IsNullOrEmpty(slot.patientBed) ? "BED --" : slot.patientBed) + " · " + PatientFlowCoordinator.PatientDisplayName(slot)
                    : "EMPTY";

            if (statusTexts != null && i < statusTexts.Length && statusTexts[i] != null)
                statusTexts[i].text = has ? label : "—";

            if (elapsedTexts != null && i < elapsedTexts.Length && elapsedTexts[i] != null)
            {
                if (has)
                {
                    var elapsed = Database.CurrentTrial.StartTime > 0f
                        ? Mathf.Max(0f, Time.time - Database.CurrentTrial.StartTime)
                        : 0f;
                    elapsedTexts[i].text = $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00}";
                }
                else elapsedTexts[i].text = "";
            }

            if (statusBars != null && i < statusBars.Length && statusBars[i] != null)
                statusBars[i].color = has ? activeColor : emptyColor;
        }
    }
}
