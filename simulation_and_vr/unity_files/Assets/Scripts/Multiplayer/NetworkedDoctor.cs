using Ubiq.Messaging;
using UnityEngine;

/// <summary>
/// Broadcasts the doctor "call" command to every client so each local copy of the
/// doctor NPC starts walking at the same time.
/// Attach to the doctor (next to DoctorAgent) and assign DoctorAgent.network.
/// </summary>
public class NetworkedDoctor : NetworkedBehaviour
{
    [Tooltip("The local doctor agent. Defaults to a DoctorAgent on this object.")]
    public DoctorAgent doctor;

    protected override void Awake()
    {
        base.Awake();
        if (doctor == null) doctor = GetComponent<DoctorAgent>();
    }

    [System.Serializable]
    private struct Command
    {
        public string type;
    }

    /// <summary>
    /// Ask every client (including this one) to send the doctor to the patient.
    /// </summary>
    public void RequestCall()
    {
        Debug.Log($"[NetworkedDoctor] RequestCall (networkActive={isNetworkActive}, doctor={(doctor != null)}).");
        if (isNetworkActive) context.Send(JsonUtility.ToJson(new Command { type = "call" }));
        if (doctor != null) doctor.CallDoctorLocal();
    }

    public override void ProcessMessage(ReferenceCountedSceneGraphMessage message)
    {
        var cmd = JsonUtility.FromJson<Command>(message.ToString());
        if (doctor == null) return;

        if (cmd.type == "call")
        {
            Debug.Log("[NetworkedDoctor] Received call command.");
            doctor.CallDoctorLocal();
        }
    }
}
