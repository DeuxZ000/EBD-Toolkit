using Ubiq.Messaging;
using UnityEngine;

/// <summary>
/// Broadcasts patient interaction commands to every client so each local copy of the
/// patient NPC performs the same movement (instead of only the client that triggered it).
/// Attach to the patient (next to PatientAgent) and assign PatientAgent.network.
/// </summary>
public class NetworkedPatient : NetworkedBehaviour
{
    [Tooltip("The local patient agent. Defaults to a PatientAgent on this object.")]
    public PatientAgent patient;

    protected override void Awake()
    {
        // Must call the base registration, otherwise context/isNetworkActive stay unset.
        base.Awake();

        if (patient == null) patient = GetComponent<PatientAgent>();
    }

    private void Start()
    {
        // If the NetworkScene was not ready during Awake, register now (all Awakes have run).
        if (!isNetworkActive)
        {
            var ns = NetworkScene.Find(this);
            if (ns != null)
            {
                context = NetworkScene.Register(this);
                isNetworkActive = true;
                Debug.Log("[NetworkedPatient] Registered in Start (Awake ran too early).");
            }
            else
            {
                Debug.LogError("[NetworkedPatient] No NetworkScene found. Is NetworkScene active and in the scene?");
            }
        }

        Debug.Log($"[NetworkedPatient] networkActive={isNetworkActive}, id={context.Id}");
    }

    [System.Serializable]
    private struct Command
    {
        public string type;
    }

    /// <summary>
    /// Ask every client (including this one) to move the patient to the bed.
    /// </summary>
    public void RequestInteract()
    {
        Debug.Log($"[NetworkedPatient] RequestInteract (networkActive={isNetworkActive}, patient={(patient != null)}).");
        if (isNetworkActive) context.Send(JsonUtility.ToJson(new Command { type = "interact" }));
        if (patient != null) patient.InteractLocal();
    }

    /// <summary>
    /// Ask every client (including this one) to escort the patient to the exit.
    /// </summary>
    public void RequestDischarge()
    {
        if (isNetworkActive) context.Send(JsonUtility.ToJson(new Command { type = "discharge" }));
        if (patient != null) patient.DischargeToExitLocal();
    }

    public override void ProcessMessage(ReferenceCountedSceneGraphMessage message)
    {
        var cmd = JsonUtility.FromJson<Command>(message.ToString());
        if (patient == null) return;

        switch (cmd.type)
        {
            case "interact":
                Debug.Log("[NetworkedPatient] Received interact command.");
                patient.InteractLocal();
                break;
            case "discharge":
                Debug.Log("[NetworkedPatient] Received discharge command.");
                patient.DischargeToExitLocal();
                break;
        }
    }
}
