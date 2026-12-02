using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class TeamDropZone : NetworkBehaviour
{
    public static readonly List<TeamDropZone> All = new();

    public NetworkVariable<int> SlotIndex = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float radius = 2f;

    public override void OnNetworkSpawn()
    {
        All.Add(this);
        if (IsServer && SlotIndex.Value == -1) SlotIndex.Value = DeriveSlot(transform.position);
    }

    public override void OnNetworkDespawn() { All.Remove(this); }

    public static TeamDropZone GetZoneForSlot(int slot)
    {
        foreach (var z in All)
            if (z.SlotIndex.Value == slot) return z;
        return null;
    }

    public bool Contains(Vector3 position)
    {
        Vector3 d = position - transform.position;
        d.y = 0f;
        return d.sqrMagnitude <= radius * radius;
    }

    private static int DeriveSlot(Vector3 pos)
    {
        bool left = pos.x < 0f;
        bool front = pos.z < 0f;
        if (left && front) return 0;
        if (!left && front) return 1;
        if (left && !front) return 2;
        return 3;
    }
}
