using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Collider), typeof(MeshRenderer))]
public class Target : MonoBehaviour
{
    public int Number;
    public string Description;

    [Tooltip("When true, player must press E near the target to complete. When false, walking in completes.")]
    public bool requireInteraction = false;

    [Tooltip("When false, the generic E/trigger completion is ignored; a custom panel must complete this step.")]
    public bool allowDirectCompletion = true;

    [Tooltip("Text to show when E interaction is required. Leave empty for auto-generated.")]
    public string interactionHint;

    [Tooltip("Optional event fired when this target is completed.")]
    public UnityEvent onTargetCompleted;

    [Tooltip("When true, the target's mesh is NOT hidden when not the current target. Use for patient/tangible objects.")]
    public bool keepMeshVisible = false;

    [Tooltip("Optional UI button shown while this target is the active trial. Clicking it completes the target and advances the flow.")]
    public UnityEngine.UI.Button interactionButton;

    [Tooltip("If true (default), the Interaction Button completes this target when clicked. Turn off when the button should only run your own onClick logic (e.g. start the patient walking first).")]
    public bool buttonCompletesTarget = true;

    private Collider col;
    private MeshRenderer meshRenderer;
    private bool playerInTrigger;

    private void Start()
    {
        col = GetComponent<Collider>();
        meshRenderer = GetComponent<MeshRenderer>();
        meshRenderer.enabled = false;
        Database.NextTrialStarted += OnNextTrialStarted;

        if (interactionButton != null)
        {
            if (buttonCompletesTarget) interactionButton.onClick.AddListener(CompleteByRay);
            interactionButton.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        Database.NextTrialStarted -= OnNextTrialStarted;

        if (interactionButton != null && buttonCompletesTarget)
            interactionButton.onClick.RemoveListener(CompleteByRay);
    }

    private void Update()
    {
        if (IsCoordinator()) return;

        if (allowDirectCompletion && requireInteraction && playerInTrigger && Input.GetKeyDown(KeyCode.E))
        {
            Debug.Log($"[Target] E pressed on Target #{Number}");
            CompleteTrial();
        }
    }

    /// <summary>
    /// External (e.g. XR controller) entry point equivalent to pressing E while
    /// standing inside this target. No-op unless interaction is required and the
    /// player is currently inside the trigger.
    /// </summary>
    public void CompleteByInteraction()
    {
        if (IsCoordinator()) return;
        if (!allowDirectCompletion) return;
        if (!requireInteraction || !playerInTrigger) return;
        Debug.Log($"[Target] Interaction complete (external input) on Target #{Number}");
        CompleteTrial();
    }

    /// <summary>
    /// Completion entry point for UI buttons / interaction events. Unlike
    /// <see cref="CompleteByInteraction"/> it does not require the player to be
    /// inside the trigger, but it only fires while this target is the active trial.
    /// </summary>
    public void CompleteByRay()
    {
        if (IsCoordinator()) return;
        if (!requireInteraction) return;
        if (Database.CurrentTrial.TargetId != Number) return;
        Debug.Log($"[Target] Button-selected Target #{Number}");
        CompleteTrial();
    }

    /// <summary>
    /// Completes this target regardless of requireInteraction, but only while it is
    /// the active trial. Used by scripts that finish the step asynchronously
    /// (e.g. after the patient walks to the exit).
    /// </summary>
    public void ForceComplete()
    {
        if (Database.CurrentTrial.TargetId != Number) return;
        Debug.Log($"[Target] Force-complete Target #{Number}");
        CompleteTrial();
    }

    private void SetInteractionButton(bool visible)
    {
        if (interactionButton != null)
            interactionButton.gameObject.SetActive(visible);
    }

    private void OnNextTrialStarted(int targetNumber)
    {
        var isTarget = targetNumber == Number;
        col.enabled = isTarget;
        if (!keepMeshVisible && meshRenderer != null)
            meshRenderer.enabled = isTarget;
        playerInTrigger = false;
        SetInteractionButton(isTarget);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsCoordinator()) return;

        Debug.Log($"[Target] 检测到碰撞：物体 '{other.gameObject.name}' 进入了目标 #{Number} 的范围。");

        if (Database.CurrentTrial.TargetId != Number)
        {
            Debug.LogWarning($"[Target] 目标编号不匹配！当前需要找的是 #{Database.CurrentTrial.TargetId}，而你撞到的是 #{Number}。");
            return;
        }

        var go = other.gameObject;
        if (go.GetComponent<PlayerMovement>() != null || go.GetComponent<CharacterController>() != null)
        {
            if (requireInteraction)
            {
                playerInTrigger = true;
                var hint = string.IsNullOrWhiteSpace(interactionHint)
                    ? $"Press Trigger: {Description}"
                    : interactionHint;
                ShowInteractionPrompt(hint);
            }
            else
            {
                CompleteTrial();
            }
        }
        else
        {
            Debug.LogWarning($"[Target] 碰撞物体 '{go.name}' 没有 PlayerMovement 或 CharacterController 组件，忽略触发。");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject.GetComponent<PlayerMovement>() != null || other.gameObject.GetComponent<CharacterController>() != null)
        {
            playerInTrigger = false;
            HideInteractionPrompt();
        }
    }

    private void CompleteTrial()
    {
        Debug.Log("[Target] 确认玩家到达！正在触发任务结束...");
        HideInteractionPrompt();
        SetInteractionButton(false);
        onTargetCompleted.Invoke();
        var syncManager = FindObjectOfType<TrialSyncManager>();
        if (syncManager != null)
        {
            syncManager.BroadcastTrialEnd();
        }
        else
        {
            Database.EndTrial();
            var trialOverview = Resources.FindObjectsOfTypeAll<TrialOverview>().FirstOrDefault();
            if (trialOverview != null)
            {
                if (trialOverview.showPanelBetweenTasks)
                    trialOverview.gameObject.SetActive(true);
                else
                    trialOverview.AutoStartNextTrial();
            }
        }
    }

    private static bool IsCoordinator()
    {
        var rm = RoleManager.Instance;
        return rm != null && rm.RoleAssigned && rm.LocalRole == PlayerRole.Coordinator;
    }

    private void ShowInteractionPrompt(string hint)
    {
        var hintText = FindObjectOfType<TMPro.TMP_Text>(); // fallback
        var trialOverview = Resources.FindObjectsOfTypeAll<TrialOverview>().FirstOrDefault();
        if (trialOverview != null && trialOverview.HintText != null)
        {
            trialOverview.HintText.text = hint;
            trialOverview.HintText.gameObject.SetActive(true);
        }
    }

    private void HideInteractionPrompt()
    {
        var trialOverview = Resources.FindObjectsOfTypeAll<TrialOverview>().FirstOrDefault();
        if (trialOverview != null && trialOverview.HintText != null)
        {
            trialOverview.HintText.gameObject.SetActive(false);
        }
    }
}
