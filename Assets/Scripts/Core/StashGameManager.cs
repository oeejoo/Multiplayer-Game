using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

public enum GameState { Waiting, Running, Finished }

public class StashGameManager : NetworkBehaviour
{
    public static StashGameManager Instance { get; private set; }

    public GameObject collectiblePrefab;
    public GameObject goldenItemPrefab;
    public float matchDuration = 60f;
    public int maxCollectibles = 8;
    public float spawnArea = 4.5f;
    public float itemHeight = 0.5f;
    public int goldenThresholdSeconds = 20;

    public NetworkVariable<GameState> State = new(
        GameState.Waiting,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<int> RemainingSeconds = new(
        60,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<int> WinnerId = new(
        -1,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> IsDraw = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<FixedString512Bytes> Ranking = new(
        default,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public event System.Action OnMatchStarted;
    public event System.Action OnMatchEnded;
    public event System.Action OnGoldenItemSpawned;

    private double matchTimer;
    private readonly List<CollectibleItem> activeCollectibles = new();
    private CollectibleItem goldenItem;
    private bool goldenSpawned;
    private int regularTarget;

    public IReadOnlyList<CollectibleItem> ActiveCollectibles => activeCollectibles;

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer && NetworkManager != null)
        {
            NetworkManager.OnClientDisconnectCallback += OnClientDisconnected;
            RemainingSeconds.Value = Mathf.CeilToInt(matchDuration);
        }
    }

    public override void OnNetworkDespawn()
    {
        if (Instance == this) Instance = null;
        if (IsServer && NetworkManager != null)
            NetworkManager.OnClientDisconnectCallback -= OnClientDisconnected;
    }

    private void Update()
    {
        if (!IsServer) return;

        if (State.Value == GameState.Running)
        {
            matchTimer -= Time.deltaTime;
            int sec = Mathf.Max(0, Mathf.CeilToInt((float)matchTimer));
            if (sec != RemainingSeconds.Value) RemainingSeconds.Value = sec;

            if (!goldenSpawned && sec <= goldenThresholdSeconds)
            {
                SpawnGoldenItem();
                goldenSpawned = true;
            }

            if (sec <= 0f) EndMatch();
        }
    }

    public bool StartMatch()
    {
        if (!IsServer) return false;
        if (State.Value == GameState.Running) return false;

        var players = GetPlayerControllers();
        if (players.Count < 2) return false;

        ClearCollectibles();
        foreach (var p in players)
        {
            int slot = (int)(p.OwnerClientId % 4);
            p.ServerResetForMatch(slot);
        }

        WinnerId.Value = -1;
        IsDraw.Value = false;
        Ranking.Value = string.Empty;
        matchTimer = matchDuration;
        RemainingSeconds.Value = Mathf.CeilToInt(matchDuration);
        goldenSpawned = false;
        regularTarget = Mathf.Clamp(players.Count * 2, 6, maxCollectibles);

        State.Value = GameState.Running;

        for (int i = 0; i < regularTarget; i++) SpawnCollectible();

        NotifyMatchStartedRpc();
        return true;
    }

    private void EndMatch()
    {
        State.Value = GameState.Finished;
        RemainingSeconds.Value = 0;
        ClearCollectibles();

        var players = GetPlayerControllers();
        players.Sort((a, b) => b.Score.Value.CompareTo(a.Score.Value));

        var sb = new System.Text.StringBuilder();
        int rank = 0;
        int lastScore = int.MinValue;
        for (int i = 0; i < players.Count; i++)
        {
            int s = players[i].Score.Value;
            if (s != lastScore) { rank = i + 1; lastScore = s; }
            if (i > 0) sb.Append('|');
            sb.Append($"#{rank} ID {players[i].OwnerClientId}: {s}");
        }
        Ranking.Value = sb.ToString();

        bool draw = players.Count > 1 && players[0].Score.Value == players[1].Score.Value;
        IsDraw.Value = draw;
        WinnerId.Value = (players.Count == 0 || draw) ? -1 : (int)players[0].OwnerClientId;

        NotifyMatchEndedRpc();
    }

    public void RegisterCollectible(CollectibleItem item)
    {
        if (item == null) return;
        activeCollectibles.Add(item);
        if (item.IsGolden.Value && goldenItem == null) goldenItem = item;
    }

    public void UnregisterCollectible(CollectibleItem item)
    {
        if (item == null) return;
        activeCollectibles.Remove(item);
        if (goldenItem == item) goldenItem = null;
    }

    private int RegularActiveCount()
    {
        int count = 0;
        foreach (var c in activeCollectibles)
            if (c != null && !c.IsGolden.Value) count++;
        return count;
    }

    private void SpawnCollectible()
    {
        if (collectiblePrefab == null) return;
        if (RegularActiveCount() >= regularTarget) return;

        for (int attempt = 0; attempt < 30; attempt++)
        {
            Vector3 pos = new Vector3(
                Random.Range(-spawnArea, spawnArea),
                itemHeight,
                Random.Range(-spawnArea, spawnArea));
            if (IsCellUsed(pos)) continue;

            var go = Instantiate(collectiblePrefab, pos, Quaternion.identity);
            var item = go.GetComponent<CollectibleItem>();
            if (item == null) { Destroy(go); return; }
            item.IsGolden.Value = false;

            var no = go.GetComponent<NetworkObject>();
            if (no == null) { Destroy(go); return; }
            no.Spawn(true);
            return;
        }
    }

    private void SpawnGoldenItem()
    {
        if (goldenItem != null && goldenItem.IsSpawned) return;
        GameObject prefab = goldenItemPrefab != null ? goldenItemPrefab : collectiblePrefab;
        if (prefab == null) return;

        var go = Instantiate(prefab, new Vector3(0f, itemHeight, 0f), Quaternion.identity);
        var item = go.GetComponent<CollectibleItem>();
        if (item == null) { Destroy(go); return; }
        item.IsGolden.Value = true;

        var no = go.GetComponent<NetworkObject>();
        if (no == null) { Destroy(go); return; }
        no.Spawn(true);
        goldenItem = item;

        NotifyGoldenItemSpawnedRpc();
    }

    public void ServerAttemptPickup(StashPlayerController player)
    {
        if (!IsServer || State.Value != GameState.Running || player == null || !player.IsSpawned) return;
        if (player.CarriedCount.Value >= 3) return;

        double now = NetworkManager != null ? NetworkManager.ServerTime.Time : 0.0;
        CollectibleItem target = null;
        float best = float.MaxValue;

        foreach (var item in activeCollectibles)
        {
            if (!item.CanPickup(now)) continue;
            if (player.IsCarryingGolden.Value) continue;
            if (item.IsGolden.Value)
            {
                if (player.CarriedCount.Value != 0) continue;
                target = item;
                best = 0f;
                break;
            }

            float d = Vector3.Distance(player.transform.position, item.transform.position);
            if (d <= item.PickupRadius && d < best) { target = item; best = d; }
        }

        if (target == null) return;

        if (target.IsGolden.Value)
        {
            player.CarriedCount.Value = 3;
            player.IsCarryingGolden.Value = true;
        }
        else
        {
            player.CarriedCount.Value++;
            player.IsCarryingGolden.Value = false;
        }

        target.Consume();
        if (!target.IsGolden.Value) SpawnCollectible();
    }

    public void ServerSpawnDroppedItems(Vector3 origin, int count)
    {
        if (!IsServer || collectiblePrefab == null || count <= 0) return;
        count = Mathf.Min(count, 2);

        for (int i = 0; i < count; i++)
        {
            Vector3 offset = new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
            var go = Instantiate(collectiblePrefab, origin + offset + Vector3.up * itemHeight, Quaternion.identity);
            var item = go.GetComponent<CollectibleItem>();
            if (item == null) { Destroy(go); continue; }
            item.IsGolden.Value = false;
            item.pickupLockUntil = (NetworkManager != null ? NetworkManager.ServerTime.Time : 0.0) + 0.8;

            var no = go.GetComponent<NetworkObject>();
            if (no == null) { Destroy(go); continue; }
            no.Spawn(true);
        }
    }

    public void ServerSpawnDroppedGolden(Vector3 origin)
    {
        if (!IsServer) return;
        GameObject prefab = goldenItemPrefab != null ? goldenItemPrefab : collectiblePrefab;
        if (prefab == null) return;

        var go = Instantiate(prefab, origin + Vector3.up * itemHeight, Quaternion.identity);
        var item = go.GetComponent<CollectibleItem>();
        if (item == null) { Destroy(go); return; }
        item.IsGolden.Value = true;
        item.pickupLockUntil = (NetworkManager != null ? NetworkManager.ServerTime.Time : 0.0) + 0.8;

        var no = go.GetComponent<NetworkObject>();
        if (no == null) { Destroy(go); return; }
        no.Spawn(true);
    }

    private void ClearCollectibles()
    {
        foreach (var c in activeCollectibles)
            if (c != null && c.IsSpawned) c.NetworkObject.Despawn(false);
        activeCollectibles.Clear();
        goldenItem = null;
        goldenSpawned = false;
    }

    private bool IsCellUsed(Vector3 pos)
    {
        foreach (var c in activeCollectibles)
            if (c != null && c.IsSpawned && Vector3.Distance(c.transform.position, pos) < 1f) return true;
        foreach (var p in GetPlayerControllers())
            if (p != null && p.IsSpawned && Vector3.Distance(p.transform.position, pos) < 1.5f) return true;
        return false;
    }

    public List<StashPlayerController> GetPlayerControllers()
    {
        var list = new List<StashPlayerController>();
        if (NetworkManager == null) return list;
        foreach (var client in NetworkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null) continue;
            var p = client.PlayerObject.GetComponent<StashPlayerController>();
            if (p != null) list.Add(p);
        }
        return list;
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsServer || !IsSpawned) return;
        if (State.Value != GameState.Running) return;

        int remaining = 0;
        foreach (var id in NetworkManager.ConnectedClientsIds)
            if (id != clientId) remaining++;

        if (remaining < 2)
        {
            ClearCollectibles();
            State.Value = GameState.Waiting;
            RemainingSeconds.Value = Mathf.CeilToInt(matchDuration);
        }
    }

    [Rpc(SendTo.Everyone)]
    private void NotifyMatchStartedRpc() { OnMatchStarted?.Invoke(); }

    [Rpc(SendTo.Everyone)]
    private void NotifyMatchEndedRpc() { OnMatchEnded?.Invoke(); }

    [Rpc(SendTo.Everyone)]
    private void NotifyGoldenItemSpawnedRpc() { OnGoldenItemSpawned?.Invoke(); }
}
