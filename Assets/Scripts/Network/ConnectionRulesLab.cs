using Unity.Netcode;
using UnityEngine;

public class ConnectionRulesLab : MonoBehaviour
{
    public int maxPlayers = 4;

    private void Start()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;
        nm.NetworkConfig.ConnectionApproval = true;
        nm.ConnectionApprovalCallback = Approve;
    }

    private void Approve(
        NetworkManager.ConnectionApprovalRequest request,
        NetworkManager.ConnectionApprovalResponse response)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            response.Approved = false;
            response.Reason = "NetworkManager tidak tersedia";
            return;
        }

        int max = Mathf.Clamp(maxPlayers, 1, 4);
        bool full = nm.ConnectedClientsIds.Count >= max;
        bool running = StashGameManager.Instance != null
            && StashGameManager.Instance.State.Value == GameState.Running;

        response.Approved = !full && !running;
        response.CreatePlayerObject = response.Approved;
        response.Pending = false;

        if (!response.Approved)
            response.Reason = full ? "Room penuh" : "Pertandingan sedang berjalan";
    }
}