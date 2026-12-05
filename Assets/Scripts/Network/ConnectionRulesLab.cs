using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public class ConnectionRulesLab : MonoBehaviour
{
    public int maxPlayers = 4;

    private void Start()
    {
        PrepareNewSession();

        var nm = NetworkManager.Singleton;
        if (nm == null) return;
        nm.NetworkConfig.ConnectionApproval = true;
        nm.ConnectionApprovalCallback = Approve;
    }

    public static void PrepareNewSession()
    {
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening)
        {
            nm.Shutdown();
        }
        if (StashGameManager.Instance != null)
        {
            StashGameManager.Instance.ServerResetSession();
        }
    }

    public static void ConfigureLanHost(ushort port = 7777)
    {
        EnsureNoRelaySession();

        var transport = ResolveTransport();
        if (transport == null) return;

        transport.SetConnectionData("0.0.0.0", port, "0.0.0.0");
    }

    public static void ConfigureLanClient(string ip, ushort port = 7777)
    {
        EnsureNoRelaySession();

        var transport = ResolveTransport();
        if (transport == null) return;

        string address = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim();
        transport.SetConnectionData(address, port);
    }

    private static void EnsureNoRelaySession()
    {
        var online = Object.FindFirstObjectByType<OnlineSessionLab>();
        if (online != null && online.InSession)
        {
            online.Leave();
            return;
        }
        PrepareNewSession();
    }

    private static UnityTransport ResolveTransport()
    {
        var nm = NetworkManager.Singleton;
        return nm != null ? nm.GetComponent<UnityTransport>() : null;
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