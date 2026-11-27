using System;
using System.Linq;
using Ubiq.Rooms;
using UnityEngine;

/// <summary>
/// Joins the shared Ubiq room and logs peer joins/leaves with the running peer count.
/// Attach this to any active GameObject in the multiplayer scene.
/// </summary>
public class MultiplayerBootstrap : MonoBehaviour
{
    [Tooltip("Room GUID shared by all clients.")]
    public string RoomId = "4b5e1f8a-3c2d-4a9e-b1f6-7d8c0e3a9f2b";

    private RoomClient roomClient;

    private void Start()
    {
        roomClient = FindObjectOfType<RoomClient>();
        if (roomClient == null)
        {
            Debug.LogError("[Multiplayer] No RoomClient found in the scene.");
            return;
        }

        roomClient.OnPeerAdded.AddListener(OnPeerAdded);
        roomClient.OnPeerRemoved.AddListener(OnPeerRemoved);

        roomClient.Join(new Guid(RoomId));
        Debug.Log($"[Multiplayer] Joining room {RoomId} ...");
    }

    private void OnDestroy()
    {
        if (roomClient != null)
        {
            roomClient.OnPeerAdded.RemoveListener(OnPeerAdded);
            roomClient.OnPeerRemoved.RemoveListener(OnPeerRemoved);
        }
    }

    private void OnPeerAdded(IPeer peer)
    {
        LogPeers("Peer added", peer);
    }

    private void OnPeerRemoved(IPeer peer)
    {
        LogPeers("Peer removed", peer);
    }

    private void LogPeers(string what, IPeer peer)
    {
        var count = roomClient.Peers.Count();
        var me = roomClient.Me != null ? roomClient.Me.uuid : "?";
        Debug.Log($"[Multiplayer] {what}: {peer.uuid}. Total peers = {count}. Me = {me}");
    }
}
