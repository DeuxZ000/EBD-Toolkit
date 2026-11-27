using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hides the leftover "FinalCheck" button at the start and only shows it on the
/// last step (default step 8). Auto-adds itself to UbiqNetwork if not present.
/// </summary>
public class FinalCheckGate : MonoBehaviour
{
    [Tooltip("Step number at which to show the button. -1 = never show (hidden always).")]
    public int showAtStep = -1;

    private Button button;
    private bool ready;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (UnityEngine.Object.FindObjectOfType<FinalCheckGate>() != null) return;
        var ubiq = GameObject.Find("UbiqNetwork");
        if (ubiq != null) ubiq.AddComponent<FinalCheckGate>();
    }

    private void Start()
    {
        var go = GameObject.Find("FinalCheck");
        if (go != null) button = go.GetComponent<Button>();
        if (button != null) button.gameObject.SetActive(false);
        ready = true;
    }

    private void Update()
    {
        if (!ready || button == null) return;

        var show = Database.CurrentTrial.TargetId == showAtStep;
        if (button.gameObject.activeSelf != show)
            button.gameObject.SetActive(show);
    }
}
