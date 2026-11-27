using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Updates the status dots of the step tracker from the current trial step.
/// Unfinished = red, ongoing = green, finished = orange.
/// </summary>
public class StepTracker : MonoBehaviour
{
    public StepRow[] rows;

    public Color unfinishedColor = new Color32(229, 57, 53, 255);   // red
    public Color ongoingColor = new Color32(67, 160, 71, 255);      // green
    public Color finishedColor = new Color32(251, 140, 0, 255);     // orange

    private void Update()
    {
        var current = Database.CurrentTrial.TargetId;

        foreach (var row in rows)
        {
            if (row == null || row.dot == null) continue;

            Color color;
            if (current > 0 && row.number < current)
                color = finishedColor;
            else if (current > 0 && row.number == current)
                color = ongoingColor;
            else
                color = unfinishedColor;

            row.dot.color = color;
        }
    }
}
