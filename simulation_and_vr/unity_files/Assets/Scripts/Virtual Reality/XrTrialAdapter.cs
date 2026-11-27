using System.Linq;
using Assets.Scripts;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Bridges the desktop-oriented experiment flow onto an XR Origin rig.
/// Attach to the XR Origin root. It does three things:
///   1. Repositions the XR Origin to the trial Spawnpoint whenever a new trial starts.
///   2. Lets the controller trigger complete "press E" targets.
///   3. Disables mouse-only logic (MouseTracker, ReticleClicker) and hides the interaction dot.
/// </summary>
[DisallowMultipleComponent]
public class XrTrialAdapter : MonoBehaviour
{
    [Tooltip("Optional explicit spawn transform. When empty, TrialOverview.Spawnpoint is used.")]
    public Transform SpawnpointOverride;

    [Tooltip("Vertical offset applied to the spawn point when repositioning the XR Origin.")]
    public float SpawnYOffset = 0f;

    [Tooltip("Keyboard fallback used to complete a target (handy with the XR Device Simulator).")]
    public KeyCode FallbackCompleteKey = KeyCode.E;

    [Tooltip("Disable mouse-only components and hide the interaction dot on start.")]
    public bool DisableMouseLogic = true;

    private TrialOverview trialOverview;
    private CharacterController characterController;
    private InputDevice rightHand;
    private bool triggerWasPressed;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (characterController == null)
            characterController = GetComponentInChildren<CharacterController>();
    }

    private void OnEnable()
    {
        Database.NextTrialStarted += OnNextTrialStarted;
    }

    private void OnDisable()
    {
        Database.NextTrialStarted -= OnNextTrialStarted;
    }

    private void Start()
    {
        if (DisableMouseLogic)
            DisableLegacyInput();
    }

    private void Update()
    {
        if (GetTriggerDown())
            CompleteInteractionTarget();
    }

    private TrialOverview FindTrialOverview()
    {
        if (trialOverview == null)
            trialOverview = FindObjectsOfType<TrialOverview>(true).FirstOrDefault();
        return trialOverview;
    }

    private void DisableLegacyInput()
    {
        foreach (var tracker in FindObjectsOfType<MouseTracker>())
            tracker.enabled = false;

        foreach (var clicker in FindObjectsOfType<ReticleClicker>())
            clicker.enabled = false;

        HideInteractionDot();
        RefreshCursor();
    }

    private void HideInteractionDot()
    {
        var overview = FindTrialOverview();
        if (overview == null) return;

        if (overview.interactionDot != null)
            overview.interactionDot.SetActive(false);

        overview.interactionDot = null;
    }

    private static void RefreshCursor()
    {
        if (Application.isEditor)
        {
            // Keep the mouse usable for the XR Device Simulator while testing.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            // Hide the mouse cursor on the real (Quest) build.
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private bool GetTriggerDown()
    {
        if (FallbackCompleteKey != KeyCode.None && Input.GetKeyDown(FallbackCompleteKey))
            return true;

        if (!rightHand.isValid)
            rightHand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

        var pressed = rightHand.isValid &&
                      rightHand.TryGetFeatureValue(CommonUsages.triggerButton, out var value) &&
                      value;

        var down = pressed && !triggerWasPressed;
        triggerWasPressed = pressed;
        return down;
    }

    private void CompleteInteractionTarget()
    {
        var targetId = Database.CurrentTrial.TargetId;
        if (targetId == -1) return;

        var target = FindObjectsOfType<Target>().FirstOrDefault(t => t.Number == targetId);
        if (target != null)
            target.CompleteByInteraction();
    }

    private void OnNextTrialStarted(int targetNumber)
    {
        var overview = FindTrialOverview();
        var spawn = SpawnpointOverride != null
            ? SpawnpointOverride
            : (overview != null ? overview.Spawnpoint : null);

        if (spawn == null)
        {
            Debug.LogWarning("[XrTrialAdapter] No spawn point available; XR Origin not repositioned.");
            return;
        }

        var position = spawn.position + Vector3.up * SpawnYOffset;

        if (characterController != null)
            characterController.enabled = false;

        transform.SetPositionAndRotation(position, spawn.rotation);

        if (characterController != null)
            characterController.enabled = true;

        HideInteractionDot();
        RefreshCursor();

        Debug.Log($"[XrTrialAdapter] XR Origin repositioned to {position} for target #{targetNumber}");
    }
}
