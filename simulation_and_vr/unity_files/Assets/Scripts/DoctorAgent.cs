using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Mobile doctor NPC. The nurse "calls" the doctor, who walks to the patient,
/// stops there for a few seconds (the examination), then walks back to the office.
/// When the doctor is back home, the examination step Target is completed.
/// </summary>
public class DoctorAgent : MonoBehaviour
{
    public enum DoctorState { Idle, ToPatient, Examining, ToOffice }

    [Header("Movement")]
    public NavMeshAgent agent;
    [Tooltip("Where the doctor waits (office).")]
    public Transform officeSpot;
    [Tooltip("Where the doctor stands to examine the patient (bedside).")]
    public Transform patientSpot;
    [Tooltip("Distance at which the doctor is considered 'arrived'.")]
    public float arriveThreshold = 0.35f;
    [Tooltip("Seconds spent examining the patient.")]
    public float examineSeconds = 4f;

    [Header("Task Hook")]
    [Tooltip("The step Target completed once the doctor has returned to the office.")]
    public Target examineTarget;

    [Header("Networking")]
    [Tooltip("Optional. When set, CallDoctor is broadcast to all clients so every doctor copy moves together.")]
    public NetworkedDoctor network;

    [Header("Animation")]
    public Animator animator;
    [Tooltip("When true, switches idle/walk states by name via CrossFade (works with controllers that have no parameters, e.g. City M Animator). When false, drives a float 'Speed' parameter instead.")]
    public bool useStateNameAnimation = true;
    public string idleStateName = "idle_m_2_220f";
    public string walkStateName = "locom_m_basicWalk_30f";
    public float crossFadeDuration = 0.2f;
    public string speedParameter = "Speed";
    public float walkSpeedThreshold = 0.1f;

    public DoctorState CurrentState { get; private set; } = DoctorState.Idle;

    private float examineTimer;
    private bool isWalking;

    private void Start()
    {
        if (agent != null)
        {
            agent.enabled = true;
            if (officeSpot != null) agent.Warp(officeSpot.position);
            if (agent.isOnNavMesh) agent.isStopped = true;
        }

        if (animator != null) animator.SetFloat(speedParameter, 0f);
    }

    /// <summary>
    /// Called by the nurse (e.g. from a Target's onTargetCompleted) to send the doctor to the patient.
    /// </summary>
    public void CallDoctor()
    {
        if (network != null)
        {
            network.RequestCall();
            return;
        }

        CallDoctorLocal();
    }

    /// <summary>
    /// Local-only "call" behaviour. Executed on every client when the command is broadcast.
    /// </summary>
    public void CallDoctorLocal()
    {
        if (CurrentState != DoctorState.Idle) return;
        if (agent == null || patientSpot == null)
        {
            Debug.LogWarning("[DoctorAgent] Cannot move: agent or patientSpot missing.");
            return;
        }

        CurrentState = DoctorState.ToPatient;
        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;
            agent.SetDestination(patientSpot.position);
        }
        Debug.Log("[DoctorAgent] Called: heading to patient.");
    }

    private void Update()
    {
        UpdateAnimation();

        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return;

        switch (CurrentState)
        {
            case DoctorState.ToPatient:
                if (Arrived())
                {
                    CurrentState = DoctorState.Examining;
                    examineTimer = examineSeconds;
                    agent.isStopped = true;
                    Debug.Log("[DoctorAgent] Arrived at patient, examining...");
                }
                break;

            case DoctorState.Examining:
                examineTimer -= Time.deltaTime;
                if (examineTimer <= 0f)
                {
                    CurrentState = DoctorState.ToOffice;
                    agent.isStopped = false;
                    if (officeSpot != null) agent.SetDestination(officeSpot.position);
                    Debug.Log("[DoctorAgent] Examination done, returning to office.");
                }
                break;

            case DoctorState.ToOffice:
                if (Arrived())
                {
                    CurrentState = DoctorState.Idle;
                    agent.isStopped = true;
                    Debug.Log("[DoctorAgent] Back at office. Examination complete.");
                    if (examineTarget != null) examineTarget.CompleteByRay();
                }
                break;
        }
    }

    private bool Arrived()
    {
        if (agent.pathPending) return false;
        return agent.remainingDistance <= arriveThreshold;
    }

    private void UpdateAnimation()
    {
        if (animator == null) return;

        var moving = agent != null && agent.enabled && !agent.isStopped &&
                     agent.isOnNavMesh && agent.velocity.magnitude > walkSpeedThreshold;

        if (useStateNameAnimation)
        {
            if (moving != isWalking)
            {
                isWalking = moving;
                animator.CrossFade(moving ? walkStateName : idleStateName, crossFadeDuration);
            }
        }
        else
        {
            animator.SetFloat(speedParameter, moving ? agent.velocity.magnitude : 0f);
        }
    }
}
