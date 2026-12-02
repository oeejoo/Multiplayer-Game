using Unity.Netcode;
using UnityEngine;

public class NetworkPlayerLab : NetworkBehaviour
{
    public NetworkVariable<Vector3> Position = new(
        Vector3.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<int> Steps = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<int> Score = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private double nextAllowedTime;

    // Empat posisi awal (sudut arena)
    private static readonly Vector3[] StartSlots =
    {
        new Vector3(-2f, 1f, -2f),
        new Vector3( 2f, 1f, -2f),
        new Vector3(-2f, 1f,  2f),
        new Vector3( 2f, 1f,  2f),
    };

    private Vector3 GetStartPosition()
    {
        return StartSlots[(int)(OwnerClientId % 4)];
    }

    private static bool IsMatchRunning()
    {
        return GameManagerLab.Instance != null
            && GameManagerLab.Instance.State.Value == GameState.Running;
    }

    public override void OnNetworkSpawn()
    {
        Position.OnValueChanged += ApplyPosition;
        if (IsServer) Position.Value = GetStartPosition();
        transform.position = Position.Value;
    }

    public override void OnNetworkDespawn()
    {
        Position.OnValueChanged -= ApplyPosition;
    }

    private void ApplyPosition(Vector3 before, Vector3 after)
    {
        transform.position = after;
    }

    // Dipanggil server saat pertandingan baru (slot = urutan pemain)
    public void ServerResetForMatch(int slot)
    {
        if (!IsServer) return;
        Position.Value = StartSlots[slot % StartSlots.Length];
        Steps.Value = 0;
        Score.Value = 0;
        nextAllowedTime = 0;
    }

    public void RequestStep(int dx, int dz)
    {
        if (!IsSpawned || !IsOwner) return;
        StepRpc(dx, dz);
    }

    [Rpc(SendTo.Server)]
    private void StepRpc(int dx, int dz, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (!IsMatchRunning()) return;
        if (Mathf.Abs(dx) > 1 || Mathf.Abs(dz) > 1) return;
        if (Mathf.Abs(dx) + Mathf.Abs(dz) != 1) return;

        double now = NetworkManager.ServerTime.Time;
        if (now < nextAllowedTime) return;
        nextAllowedTime = now + 0.15;

        Vector3 next = Position.Value + new Vector3(dx, 0f, dz);
        next.x = Mathf.Clamp(next.x, -4f, 4f);
        next.z = Mathf.Clamp(next.z, -4f, 4f);
        if (next == Position.Value) return;

        Position.Value = next;
        Steps.Value++;
        GameManagerLab.Instance.TryCollect(this);
    }

    public void RequestReset()
    {
        if (!IsSpawned || !IsOwner) return;
        ResetRpc();
    }

    [Rpc(SendTo.Server)]
    private void ResetRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (IsMatchRunning()) return;
        Position.Value = GetStartPosition();
        Steps.Value = 0;
        Score.Value = 0;
    }

    private void OnGUI()
    {
        if (!IsSpawned) return;
        if (Camera.main == null) return;

        Vector3 screen = Camera.main.WorldToScreenPoint(
            transform.position + Vector3.up * 1.5f);
        if (screen.z <= 0f) return;

        string label = $"ID {OwnerClientId} | skor {Score.Value}";
        GUI.Label(new Rect(screen.x - 60f,
            Screen.height - screen.y, 220f, 25f), label);
    }
}