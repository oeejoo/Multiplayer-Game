using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

public enum GameState { Waiting, Running, Finished }

public class GameManagerLab : NetworkBehaviour
{
    public static GameManagerLab Instance { get; private set; }

    public GameObject collectiblePrefab;
    public float matchDuration = 60f;
    public int maxCollectibles = 5;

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

    // Teks peringkat akhir, dipisah tanda |
    public NetworkVariable<FixedString512Bytes> Ranking = new(
        default,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    private float timer;
    private readonly List<NetworkObject> collectibles = new();

    public override void OnNetworkSpawn()
    {
        Instance = this;
        if (IsServer)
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
        if (!IsServer || State.Value != GameState.Running) return;

        timer -= Time.deltaTime;
        int sec = Mathf.Max(0, Mathf.CeilToInt(timer));
        if (sec != RemainingSeconds.Value)
            RemainingSeconds.Value = sec;

        if (timer <= 0f) EndMatch();
    }

    // Dipanggil Host dari tombol. false jika pemain kurang dari 2.
    public bool StartMatch()
    {
        if (!IsServer) return false;
        var players = GetPlayers();
        if (players.Count < 2) return false;

        ClearCollectibles();
        for (int i = 0; i < players.Count; i++)
            players[i].ServerResetForMatch(i);

        WinnerId.Value = -1;
        IsDraw.Value = false;
        Ranking.Value = "";
        timer = matchDuration;
        RemainingSeconds.Value = Mathf.CeilToInt(matchDuration);
        State.Value = GameState.Running;

        int count = Mathf.Max(maxCollectibles, players.Count * 3);
        for (int i = 0; i < count; i++)
            SpawnCollectible();

        Debug.Log($"Server: pertandingan dimulai, {players.Count} pemain");
        return true;
    }

    private void EndMatch()
    {
        State.Value = GameState.Finished;
        RemainingSeconds.Value = 0;
        ClearCollectibles();

        var players = GetPlayers();
        players.Sort((a, b) => b.Score.Value.CompareTo(a.Score.Value));

        var sb = new System.Text.StringBuilder();
        int rank = 0, lastScore = int.MinValue;
        for (int i = 0; i < players.Count; i++)
        {
            int s = players[i].Score.Value;
            if (s != lastScore) { rank = i + 1; lastScore = s; }
            if (i > 0) sb.Append('|');
            sb.Append($"#{rank} ID {players[i].OwnerClientId} : {s}");
        }
        Ranking.Value = sb.ToString();

        bool draw = players.Count > 1
            && players[0].Score.Value == players[1].Score.Value;
        IsDraw.Value = draw;
        WinnerId.Value = (players.Count == 0 || draw)
            ? -1 : (int)players[0].OwnerClientId;

        Debug.Log($"Server: waktu habis. Peringkat: {sb}");
    }

    // Dipanggil dari NetworkPlayerLab setelah server menggeser pemain
    public void TryCollect(NetworkPlayerLab p)
    {
        if (!IsServer || State.Value != GameState.Running) return;

        Vector3 pos = p.Position.Value;
        for (int i = collectibles.Count - 1; i >= 0; i--)
        {
            var c = collectibles[i];
            if (c == null) { collectibles.RemoveAt(i); continue; }
            if (SameCell(c.transform.position, pos))
            {
                collectibles.RemoveAt(i);
                c.Despawn();
                p.Score.Value++;
                SpawnCollectible();
                Debug.Log($"Server: pemain {p.OwnerClientId} skor {p.Score.Value}");
                break;
            }
        }
    }

    private void SpawnCollectible()
    {
        if (collectiblePrefab == null)
        {
            Debug.LogError("Collectible Prefab belum diisi");
            return;
        }
        for (int attempt = 0; attempt < 30; attempt++)
        {
            var pos = new Vector3(Random.Range(-4, 5), 0.5f, Random.Range(-4, 5));
            if (IsCellUsed(pos)) continue;
            var go = Instantiate(collectiblePrefab, pos, Quaternion.identity);
            var no = go.GetComponent<NetworkObject>();
            no.Spawn(true);
            collectibles.Add(no);
            return;
        }
    }

    private bool IsCellUsed(Vector3 pos)
    {
        foreach (var c in collectibles)
            if (c != null && SameCell(c.transform.position, pos)) return true;
        foreach (var p in GetPlayers())
            if (SameCell(p.Position.Value, pos)) return true;
        return false;
    }

    private static bool SameCell(Vector3 a, Vector3 b)
    {
        return Mathf.RoundToInt(a.x) == Mathf.RoundToInt(b.x)
            && Mathf.RoundToInt(a.z) == Mathf.RoundToInt(b.z);
    }

    private void ClearCollectibles()
    {
        foreach (var c in collectibles)
            if (c != null && c.IsSpawned) c.Despawn();
        collectibles.Clear();
    }

    private List<NetworkPlayerLab> GetPlayers()
    {
        var list = new List<NetworkPlayerLab>();
        foreach (var client in NetworkManager.ConnectedClientsList)
        {
            if (client.PlayerObject == null) continue;
            var p = client.PlayerObject.GetComponent<NetworkPlayerLab>();
            if (p != null) list.Add(p);
        }
        return list;
    }

    // Jika sisa pemain kurang dari 2 saat bertanding, kembali ke Waiting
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
            Debug.Log("Server: pemain kurang dari 2, pertandingan dihentikan");
        }
    }
}