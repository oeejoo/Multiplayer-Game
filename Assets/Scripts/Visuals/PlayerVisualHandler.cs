using UnityEngine;

public class PlayerVisualHandler : MonoBehaviour
{
    private static readonly Color[] TeamColors =
    {
        new Color(0.90f, 0.22f, 0.21f), // 0: Merah
        new Color(0.12f, 0.53f, 0.90f), // 1: Biru
        new Color(0.26f, 0.63f, 0.28f), // 2: Hijau
        new Color(0.99f, 0.85f, 0.21f)  // 3: Kuning
    };

    [Header("Optional Visual References (Auto-found by name if null)")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private Renderer bodyRenderer;
    [SerializeField] private Renderer headRenderer;
    [SerializeField] private Transform carriedStackRoot;
    [SerializeField] private GameObject[] carriedSlots = new GameObject[3];
    [SerializeField] private GameObject goldenCarriedVisual;
    [SerializeField] private GameObject stunIndicator;
    [SerializeField] private GameObject invulnerableRing;

    private StashPlayerController player;
    private MaterialPropertyBlock mpb;
    private Vector3 lastPosition;
    private float dashVisualTimer;
    private float stackPopTimer;
    private float depositPopTimer;
    private bool subscribed;

    private void Awake()
    {
        player = GetComponent<StashPlayerController>();
        mpb = new MaterialPropertyBlock();
        AutoBindChildren();
    }

    private void Start()
    {
        lastPosition = transform.position;
        TrySubscribe();
        RefreshAllVisuals();
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void AutoBindChildren()
    {
        if (visualRoot == null)
        {
            var found = transform.Find("VisualRoot");
            visualRoot = found != null ? found : transform;
        }

        if (bodyRenderer == null)
        {
            var t = visualRoot.Find("Body");
            if (t != null) bodyRenderer = t.GetComponent<Renderer>();
        }

        if (headRenderer == null)
        {
            var t = visualRoot.Find("Head");
            if (t != null) headRenderer = t.GetComponent<Renderer>();
        }

        if (carriedStackRoot == null)
            carriedStackRoot = visualRoot.Find("CarriedStackRoot");

        if (carriedStackRoot != null)
        {
            for (int i = 0; i < 3; i++)
            {
                if (carriedSlots[i] == null)
                {
                    var slot = carriedStackRoot.Find($"CarriedSlot_{i}");
                    if (slot != null) carriedSlots[i] = slot.gameObject;
                }
            }

            if (goldenCarriedVisual == null)
            {
                var g = carriedStackRoot.Find("GoldenCarriedVisual");
                if (g != null) goldenCarriedVisual = g.gameObject;
            }
        }

        if (stunIndicator == null)
        {
            var s = visualRoot.Find("StunIndicator");
            if (s != null) stunIndicator = s.gameObject;
        }

        if (invulnerableRing == null)
        {
            var r = visualRoot.Find("InvulnerableRing");
            if (r != null) invulnerableRing = r.gameObject;
        }
    }

    private void TrySubscribe()
    {
        if (subscribed || player == null) return;

        player.SlotIndex.OnValueChanged += OnSlotChanged;
        player.CarriedCount.OnValueChanged += OnCarriedChanged;
        player.IsCarryingGolden.OnValueChanged += OnGoldenChanged;
        player.IsStunned.OnValueChanged += OnStunnedChanged;
        player.IsInvulnerable.OnValueChanged += OnInvulnerableChanged;

        player.OnItemPicked += HandleItemPicked;
        player.OnDashTriggered += HandleDashTriggered;
        player.OnPlayerStunned += HandlePlayerStunned;
        player.OnScoreDeposited += HandleScoreDeposited;

        subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!subscribed || player == null) return;

        player.SlotIndex.OnValueChanged -= OnSlotChanged;
        player.CarriedCount.OnValueChanged -= OnCarriedChanged;
        player.IsCarryingGolden.OnValueChanged -= OnGoldenChanged;
        player.IsStunned.OnValueChanged -= OnStunnedChanged;
        player.IsInvulnerable.OnValueChanged -= OnInvulnerableChanged;

        player.OnItemPicked -= HandleItemPicked;
        player.OnDashTriggered -= HandleDashTriggered;
        player.OnPlayerStunned -= HandlePlayerStunned;
        player.OnScoreDeposited -= HandleScoreDeposited;

        subscribed = false;
    }

    private void Update()
    {
        if (player == null) return;
        if (!subscribed && player.IsSpawned)
        {
            TrySubscribe();
            RefreshAllVisuals();
        }

        UpdateFacingDirection();
        UpdateAnimations();
    }

    private void UpdateFacingDirection()
    {
        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        lastPosition = transform.position;

        if (delta.sqrMagnitude > 0.0001f && visualRoot != null)
        {
            Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            visualRoot.rotation = Quaternion.Slerp(visualRoot.rotation, targetRot, Time.deltaTime * 16f);
        }
    }

    private void UpdateAnimations()
    {
        // Dash stretch
        Vector3 targetScale = Vector3.one;
        if (dashVisualTimer > 0f)
        {
            dashVisualTimer -= Time.deltaTime;
            targetScale = new Vector3(0.84f, 0.90f, 1.30f);
        }
        else if (depositPopTimer > 0f)
        {
            depositPopTimer -= Time.deltaTime;
            float pulse = 1f + Mathf.Sin(depositPopTimer * Mathf.PI * 4f) * 0.16f;
            targetScale = new Vector3(pulse, pulse, pulse);
        }

        if (visualRoot != null)
            visualRoot.localScale = Vector3.Lerp(visualRoot.localScale, targetScale, Time.deltaTime * 18f);

        // Carried stack pop & golden rotation
        if (carriedStackRoot != null)
        {
            if (stackPopTimer > 0f)
            {
                stackPopTimer -= Time.deltaTime;
                float s = 1f + Mathf.Sin((stackPopTimer / 0.2f) * Mathf.PI) * 0.25f;
                carriedStackRoot.localScale = Vector3.one * s;
            }
            else
            {
                carriedStackRoot.localScale = Vector3.Lerp(carriedStackRoot.localScale, Vector3.one, Time.deltaTime * 14f);
            }
        }

        if (goldenCarriedVisual != null && goldenCarriedVisual.activeSelf)
            goldenCarriedVisual.transform.Rotate(0f, 120f * Time.deltaTime, 0f, Space.Self);

        // Stun spin & wobble
        if (stunIndicator != null && stunIndicator.activeSelf)
        {
            stunIndicator.transform.Rotate(0f, 240f * Time.deltaTime, 0f, Space.Self);
            if (visualRoot != null)
            {
                float wobble = Mathf.Sin(Time.time * 28f) * 8f;
                Vector3 euler = visualRoot.localEulerAngles;
                visualRoot.localRotation = Quaternion.Euler(0f, euler.y, wobble);
            }
        }

        // Invulnerable ring pulse
        if (invulnerableRing != null && invulnerableRing.activeSelf)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 14f) * 0.12f;
            invulnerableRing.transform.localScale = new Vector3(1.35f * pulse, 0.03f, 1.35f * pulse);
        }
    }

    private void RefreshAllVisuals()
    {
        if (player == null) return;
        ApplyTeamColor(player.SlotIndex.Value);
        UpdateCarriedVisuals(player.CarriedCount.Value, player.IsCarryingGolden.Value);
        UpdateStunVisual(player.IsStunned.Value);
        UpdateInvulnerableVisual(player.IsInvulnerable.Value);
    }

    private void OnSlotChanged(int previous, int next) => ApplyTeamColor(next);
    private void OnCarriedChanged(int previous, int next) => UpdateCarriedVisuals(next, player != null && player.IsCarryingGolden.Value);
    private void OnGoldenChanged(bool previous, bool next) => UpdateCarriedVisuals(player != null ? player.CarriedCount.Value : 0, next);
    private void OnStunnedChanged(bool previous, bool next) => UpdateStunVisual(next);
    private void OnInvulnerableChanged(bool previous, bool next) => UpdateInvulnerableVisual(next);

    private void HandleItemPicked() => stackPopTimer = 0.2f;
    private void HandleDashTriggered() => dashVisualTimer = 0.25f;
    private void HandlePlayerStunned() => UpdateStunVisual(true);
    private void HandleScoreDeposited(int points) => depositPopTimer = 0.35f;

    private void ApplyTeamColor(int slot)
    {
        Color c = TeamColors[Mathf.Abs(slot) % TeamColors.Length];
        ApplyColorToRenderer(bodyRenderer, c);
        ApplyColorToRenderer(headRenderer, c);
    }

    private void ApplyColorToRenderer(Renderer r, Color c)
    {
        if (r == null) return;
        r.GetPropertyBlock(mpb);
        mpb.SetColor("_BaseColor", c);
        mpb.SetColor("_Color", c);
        r.SetPropertyBlock(mpb);
    }

    private void UpdateCarriedVisuals(int count, bool carryingGolden)
    {
        if (goldenCarriedVisual != null)
            goldenCarriedVisual.SetActive(carryingGolden);

        for (int i = 0; i < 3; i++)
        {
            if (carriedSlots[i] != null)
                carriedSlots[i].SetActive(!carryingGolden && i < count);
        }
    }

    private void UpdateStunVisual(bool stunned)
    {
        if (stunIndicator != null)
            stunIndicator.SetActive(stunned);
    }

    private void UpdateInvulnerableVisual(bool invulnerable)
    {
        if (invulnerableRing != null)
            invulnerableRing.SetActive(invulnerable);
    }
}
