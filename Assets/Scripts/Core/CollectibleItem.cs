using Unity.Netcode;
using UnityEngine;

public class CollectibleItem : NetworkBehaviour
{
    public NetworkVariable<bool> IsGolden = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float PickupRadius = 1.2f;
    public double pickupLockUntil;

    public override void OnNetworkSpawn()
    {
        var manager = StashGameManager.Instance;
        if (manager != null) manager.RegisterCollectible(this);
    }

    public override void OnNetworkDespawn()
    {
        var manager = StashGameManager.Instance;
        if (manager != null) manager.UnregisterCollectible(this);
    }

    public bool CanPickup(double now) => IsSpawned && now >= pickupLockUntil;

    public void Consume()
    {
        var manager = StashGameManager.Instance;
        if (manager != null) manager.UnregisterCollectible(this);
        if (IsSpawned) NetworkObject.Despawn(false);
    }
}
