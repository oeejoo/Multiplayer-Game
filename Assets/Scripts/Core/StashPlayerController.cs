using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class StashPlayerController : NetworkBehaviour
{
    public NetworkVariable<int> SlotIndex = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<int> Score = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<int> CarriedCount = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> IsCarryingGolden = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> IsStunned = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<bool> IsInvulnerable = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<float> DashReadyTime = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public NetworkVariable<Vector3> Position = new(
        Vector3.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server);

    public float baseSpeed = 6f;
    public float dashSpeedMultiplier = 2.5f;
    public float dashDuration = 0.25f;
    public float dashCooldown = 2.5f;
    public float pickupRadius = 1.5f;
    public float hitRadius = 1.3f;
    public float arenaHalf = 9.5f;

    public event System.Action OnItemPicked;
    public event System.Action OnDashTriggered;
    public event System.Action OnPlayerStunned;
    public event System.Action<int> OnScoreDeposited;

    public float DashCooldownRemaining
    {
        get
        {
            if (NetworkManager != null)
                return Mathf.Max(0f, DashReadyTime.Value - (float)NetworkManager.ServerTime.Time);
            return Mathf.Max(0f, localDashReadyTime - Time.time);
        }
    }

    private CharacterController characterController;
    private Vector2 moveInput;
    private Vector2 lastSentMoveInput;
    private double lastSentMoveTime;
    private double dashEndTime;
    private double stunEndTime;
    private double invulnerableEndTime;
    private Vector3 knockbackVelocity;
    private double knockbackEndTime;
    private readonly HashSet<ulong> hitThisDash = new();
    private int lastCarriedCount;
    private float localDashReadyTime;

    private void Awake() { characterController = GetComponent<CharacterController>(); }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            SlotIndex.Value = (int)(OwnerClientId % 4);
            Position.Value = GetStartPosition();
            transform.position = Position.Value;
            lastCarriedCount = CarriedCount.Value;
        }

        CarriedCount.OnValueChanged += OnCarriedCountChanged;
        IsStunned.OnValueChanged += OnIsStunnedChanged;
    }

    public override void OnNetworkDespawn()
    {
        CarriedCount.OnValueChanged -= OnCarriedCountChanged;
        IsStunned.OnValueChanged -= OnIsStunnedChanged;
    }

    private void OnCarriedCountChanged(int previous, int next)
    {
        if (next > previous) OnItemPicked?.Invoke();
    }

    private void OnIsStunnedChanged(bool previous, bool next)
    {
        if (next && !previous) OnPlayerStunned?.Invoke();
    }

    private void Update()
    {
        if (!IsServer)
        {
            if (IsSpawned && IsOwner && NetworkManager != null && NetworkManager.IsClient)
                ProcessInput();
            ApplyPosition();
            return;
        }

        ServerUpdate();
    }

    private void ProcessInput()
    {
        if (!IsSpawned || !IsOwner) return;
        var gm = StashGameManager.Instance;
        if (gm == null || gm.State.Value != GameState.Running || IsStunned.Value) return;

        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        Vector2 input = new Vector2(h, v);
        if (input.sqrMagnitude > 1f) input.Normalize();

        bool dash = Input.GetKeyDown(KeyCode.Space)
            || Input.GetKeyDown(KeyCode.LeftShift)
            || Input.GetKeyDown(KeyCode.RightShift);
        if (dash) { DashRpc(); return; }

        bool needSend =
            !Mathf.Approximately(input.x, lastSentMoveInput.x)
            || !Mathf.Approximately(input.y, lastSentMoveInput.y)
            || (lastSentMoveInput.sqrMagnitude > 0f && input.sqrMagnitude == 0f)
            || Time.time - lastSentMoveTime > 0.05f;

        if (needSend)
        {
            SubmitMoveRpc(input.x, input.y);
            lastSentMoveInput = input;
            lastSentMoveTime = Time.time;
        }
    }

    private void ServerUpdate()
    {
        var gm = StashGameManager.Instance;
        if (gm == null) return;

        double now = NetworkManager.ServerTime.Time;

        if (IsStunned.Value && now >= stunEndTime) IsStunned.Value = false;
        if (IsInvulnerable.Value && now >= invulnerableEndTime) IsInvulnerable.Value = false;

        if (gm.State.Value != GameState.Running)
        {
            Position.Value = transform.position;
            return;
        }

        bool dashing = now < dashEndTime;
        if (IsStunned.Value)
        {
            ApplyKnockback(now);
            Position.Value = transform.position;
            AttemptAutomaticDeposit(now);
            return;
        }

        if (dashing) CheckDashHits(now);

        float speed = baseSpeed;
        if (CarriedCount.Value > 0) speed *= 1f - 0.12f * CarriedCount.Value;
        if (dashing) speed *= dashSpeedMultiplier;

        Vector3 delta = new Vector3(moveInput.x, 0f, moveInput.y) * speed * (float)Time.deltaTime;
        Move(delta);
        ClampPosition();
        Position.Value = transform.position;

        AttemptAutomaticPickup(now);
        AttemptAutomaticDeposit(now);
    }

    private void ApplyKnockback(double now)
    {
        if (knockbackVelocity.sqrMagnitude <= 0.0001f || now >= knockbackEndTime)
        {
            knockbackVelocity = Vector3.zero;
            return;
        }

        knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, Mathf.Clamp01((float)Time.deltaTime / 0.25f));
        Move(knockbackVelocity * (float)Time.deltaTime);
    }

    private void CheckDashHits(double now)
    {
        var gm = StashGameManager.Instance;
        if (gm == null) return;

        foreach (var other in gm.GetPlayerControllers())
        {
            if (other == null || other == this || !other.IsSpawned) continue;
            if (other.CarriedCount.Value < 1 || other.IsInvulnerable.Value) continue;
            if (hitThisDash.Contains(other.OwnerClientId)) continue;
            if (Vector3.Distance(transform.position, other.transform.position) > hitRadius) continue;

            hitThisDash.Add(other.OwnerClientId);
            other.ServerApplyHit(transform.position);
        }
    }

    public void ServerApplyHit(Vector3 attackerPosition)
    {
        if (!IsServer) return;
        if (IsStunned.Value || IsInvulnerable.Value) return;

        double now = NetworkManager.ServerTime.Time;
        IsStunned.Value = true;
        stunEndTime = now + 0.6;
        IsInvulnerable.Value = true;
        invulnerableEndTime = now + 2.0;

        Vector3 dir = transform.position - attackerPosition;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        dir.Normalize();

        knockbackVelocity = dir * 8f;
        knockbackEndTime = now + 0.25;

        var gm = StashGameManager.Instance;
        if (gm != null)
        {
            if (IsCarryingGolden.Value)
            {
                gm.ServerSpawnDroppedGolden(transform.position);
                CarriedCount.Value = 0;
                IsCarryingGolden.Value = false;
            }
            else
            {
                int dropCount = Mathf.Min(2, CarriedCount.Value);
                gm.ServerSpawnDroppedItems(transform.position, dropCount);
                CarriedCount.Value -= dropCount;
            }
        }

        NotifyPlayerStunnedRpc();
    }

    [Rpc(SendTo.Server)]
    private void DashRpc(float unused = 0, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;

        var gm = StashGameManager.Instance;
        if (gm == null || gm.State.Value != GameState.Running || IsStunned.Value) return;

        double now = NetworkManager.ServerTime.Time;
        if (now < DashReadyTime.Value) return;

        DashReadyTime.Value = (float)(now + dashCooldown);
        dashEndTime = now + dashDuration;
        hitThisDash.Clear();

        NotifyDashTriggeredRpc();
    }

    [Rpc(SendTo.Server)]
    private void SubmitMoveRpc(float x, float y, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        moveInput = new Vector2(x, y);
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
    }

    private void AttemptAutomaticPickup(double now)
    {
        var gm = StashGameManager.Instance;
        if (gm == null || IsStunned.Value || CarriedCount.Value >= 3 || IsCarryingGolden.Value) return;
        gm.ServerAttemptPickup(this);
    }

    private void AttemptAutomaticDeposit(double now)
    {
        var gm = StashGameManager.Instance;
        if (gm == null || CarriedCount.Value == 0) return;

        var zone = TeamDropZone.GetZoneForSlot(SlotIndex.Value);
        if (zone == null || !zone.Contains(transform.position)) return;

        int points;
        if (IsCarryingGolden.Value)
        {
            points = 6;
            Score.Value += points;
            CarriedCount.Value = 0;
            IsCarryingGolden.Value = false;
        }
        else
        {
            points = CarriedCount.Value == 1 ? 1 : CarriedCount.Value == 2 ? 3 : 5;
            Score.Value += points;
            CarriedCount.Value = 0;
            IsCarryingGolden.Value = false;
        }

        NotifyScoreDepositedRpc(points);
    }

    private void Move(Vector3 delta)
    {
        if (characterController != null) characterController.Move(delta);
        else transform.position += delta;
    }

    private void ClampPosition()
    {
        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x, -arenaHalf, arenaHalf);
        pos.z = Mathf.Clamp(pos.z, -arenaHalf, arenaHalf);
        transform.position = pos;
    }

    private void ApplyPosition() { transform.position = Position.Value; }

    private Vector3 GetStartPosition()
    {
        return StartSlots[(int)(OwnerClientId % 4)];
    }

    public void ServerResetForMatch(int slot)
    {
        if (!IsServer) return;
        SlotIndex.Value = slot;
        Position.Value = StartSlots[slot % StartSlots.Length];
        transform.position = Position.Value;
        Score.Value = 0;
        CarriedCount.Value = 0;
        IsCarryingGolden.Value = false;
        IsStunned.Value = false;
        IsInvulnerable.Value = false;
        DashReadyTime.Value = 0f;
        dashEndTime = 0;
        stunEndTime = 0;
        invulnerableEndTime = 0;
        knockbackVelocity = Vector3.zero;
        knockbackEndTime = 0;
        moveInput = Vector2.zero;
        lastCarriedCount = 0;
        localDashReadyTime = 0f;
    }

    [Rpc(SendTo.Everyone)]
    private void NotifyDashTriggeredRpc() { OnDashTriggered?.Invoke(); }

    [Rpc(SendTo.Everyone)]
    private void NotifyPlayerStunnedRpc() { OnPlayerStunned?.Invoke(); }

    [Rpc(SendTo.Everyone)]
    private void NotifyScoreDepositedRpc(int points) { OnScoreDeposited?.Invoke(points); }

    private static readonly Vector3[] StartSlots =
    {
        new Vector3(-7.5f, 0f, -7.5f),
        new Vector3(7.5f, 0f, -7.5f),
        new Vector3(-7.5f, 0f, 7.5f),
        new Vector3(7.5f, 0f, 7.5f)
    };
}
