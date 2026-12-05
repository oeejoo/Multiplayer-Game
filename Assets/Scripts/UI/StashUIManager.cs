using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class StashUIManager : MonoBehaviour
{
    public static StashUIManager Instance { get; private set; }

    private static readonly Color[] TeamColors =
    {
        new Color(0.90f, 0.22f, 0.21f), // 0: Merah
        new Color(0.12f, 0.53f, 0.90f), // 1: Biru
        new Color(0.26f, 0.63f, 0.28f), // 2: Hijau
        new Color(0.99f, 0.85f, 0.21f)  // 3: Kuning
    };

    private static readonly string[] TeamNames = { "Merah", "Biru", "Hijau", "Kuning" };

    [Header("Optional Scene References (Auto-built if null)")]
    [SerializeField] private Canvas mainCanvas;

    private OnlineSessionLab onlineSession;
    private Sprite whiteSprite;

    // Panels
    private GameObject mainMenuBackdrop;
    private GameObject connectionPanel;
    private GameObject lobbyPanel;
    private GameObject gameplayHudPanel;
    private GameObject resultPanel;

    // ConnectionPanel controls
    private TMP_InputField ipInputField;
    private Button lanHostButton;
    private Button lanClientButton;
    private TMP_Text onlineStatusText;
    private Button onlineCreateButton;
    private TMP_InputField joinCodeInputField;
    private Button onlineJoinButton;
    private TMP_Text connectionMessageText;

    // LobbyPanel controls
    private TMP_Text lobbyRoomInfoText;
    private Button copyCodeButton;
    private TMP_Text copyFeedbackText;
    private readonly TMP_Text[] lobbySlotTexts = new TMP_Text[4];
    private readonly Image[] lobbySlotBadges = new Image[4];
    private Button startMatchButton;
    private Button lobbyLeaveButton;
    private TMP_Text lobbyStatusText;

    // GameplayHUD controls
    private TMP_Text timerText;
    private TMP_Text goldenAlertText;
    private readonly TMP_Text[] hudScoreTexts = new TMP_Text[4];
    private readonly Image[] hudScoreBadges = new Image[4];
    private TMP_Text bagCountText;
    private Image dashFillImage;
    private TMP_Text dashLabelText;
    private TMP_Text playerStateText;

    // ResultPanel controls
    private TMP_Text resultHeadlineText;
    private TMP_Text resultRankingText;
    private Button playAgainButton;
    private Button resultLeaveButton;

    // Persistent BGM Mute button
    private Button bgmMuteButton;
    private TMP_Text bgmMuteButtonText;

    private string statusMessage = "";
    private float copyFeedbackTimer;
    private float goldenAlertTimer;
    private StashGameManager boundGameManager;
    private NetworkManager boundNetworkManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        whiteSprite = CreateWhiteSprite();
        EnsureEventSystem();
        BuildUIIfNeeded();
    }

    private void Start()
    {
        onlineSession = FindFirstObjectByType<OnlineSessionLab>();
        BindNetworkManagerIfReady();
        RefreshVisibility();
    }

    private void OnDestroy()
    {
        UnbindGameManager();
        UnbindNetworkManager();
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (onlineSession == null)
            onlineSession = FindFirstObjectByType<OnlineSessionLab>();

        BindNetworkManagerIfReady();
        BindGameManagerIfReady();

        if (copyFeedbackTimer > 0f)
        {
            copyFeedbackTimer -= Time.deltaTime;
            if (copyFeedbackTimer <= 0f && copyFeedbackText != null)
            {
                copyFeedbackText.text = "";
                copyFeedbackText.gameObject.SetActive(false);
            }
        }

        if (goldenAlertTimer > 0f)
        {
            goldenAlertTimer -= Time.deltaTime;
            if (goldenAlertTimer <= 0f && goldenAlertText != null)
                goldenAlertText.gameObject.SetActive(false);
        }

        RefreshVisibility();
        UpdateActivePanel();
    }

    private void BindGameManagerIfReady()
    {
        var gm = StashGameManager.Instance;
        if (gm == boundGameManager) return;

        UnbindGameManager();
        boundGameManager = gm;
        if (boundGameManager != null)
        {
            boundGameManager.OnGoldenItemSpawned += HandleGoldenItemSpawned;
            boundGameManager.OnMatchStarted += HandleMatchStarted;
        }
    }

    private void UnbindGameManager()
    {
        if (boundGameManager != null)
        {
            boundGameManager.OnGoldenItemSpawned -= HandleGoldenItemSpawned;
            boundGameManager.OnMatchStarted -= HandleMatchStarted;
            boundGameManager = null;
        }
    }

    private void HandleMatchStarted()
    {
        goldenAlertTimer = 0f;
        if (goldenAlertText != null) goldenAlertText.gameObject.SetActive(false);
    }

    private void HandleGoldenItemSpawned()
    {
        goldenAlertTimer = 4.5f;
        if (goldenAlertText != null)
        {
            goldenAlertText.text = "GOLDEN ITEM MUNCUL DI TENGAH ARENA! (6 POIN)";
            goldenAlertText.gameObject.SetActive(true);
        }
    }

    private void BindNetworkManagerIfReady()
    {
        var nm = NetworkManager.Singleton;
        if (nm == boundNetworkManager) return;

        UnbindNetworkManager();
        boundNetworkManager = nm;
        if (boundNetworkManager != null)
        {
            boundNetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            boundNetworkManager.OnClientStopped += HandleClientStopped;
            boundNetworkManager.OnServerStopped += HandleServerStopped;
        }
    }

    private void UnbindNetworkManager()
    {
        if (boundNetworkManager != null)
        {
            boundNetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            boundNetworkManager.OnClientStopped -= HandleClientStopped;
            boundNetworkManager.OnServerStopped -= HandleServerStopped;
            boundNetworkManager = null;
        }
    }

    private void HandleClientDisconnected(ulong clientId)
    {
        var nm = boundNetworkManager != null ? boundNetworkManager : NetworkManager.Singleton;
        if (nm == null || clientId == nm.LocalClientId || !nm.IsListening)
        {
            HideSessionPanels();
            RefreshVisibility();
        }
    }

    private void HandleClientStopped(bool isHost)
    {
        HideSessionPanels();
        RefreshVisibility();
    }

    private void HandleServerStopped(bool isHost)
    {
        HideSessionPanels();
        RefreshVisibility();
    }

    private void HideSessionPanels()
    {
        if (resultPanel != null) resultPanel.SetActive(false);
        if (gameplayHudPanel != null) gameplayHudPanel.SetActive(false);
        if (lobbyPanel != null) lobbyPanel.SetActive(false);
    }

    private void RefreshVisibility()
    {
        var nm = NetworkManager.Singleton;
        bool listening = nm != null && nm.IsListening;
        var gm = StashGameManager.Instance;
        bool hasValidGameState = listening && gm != null;
        GameState state = hasValidGameState ? gm.State.Value : GameState.Waiting;

        if (mainMenuBackdrop != null) mainMenuBackdrop.SetActive(!listening);
        if (connectionPanel != null) connectionPanel.SetActive(!listening);

        if (!listening)
        {
            HideSessionPanels();
            return;
        }

        bool isGameOver = hasValidGameState && state == GameState.Finished;
        if (lobbyPanel != null) lobbyPanel.SetActive(state == GameState.Waiting);
        if (gameplayHudPanel != null) gameplayHudPanel.SetActive(state == GameState.Running);
        if (resultPanel != null) resultPanel.SetActive(isGameOver);
    }

    private void UpdateActivePanel()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening)
        {
            UpdateConnectionPanel(nm);
            return;
        }

        var gm = StashGameManager.Instance;
        GameState state = gm != null ? gm.State.Value : GameState.Waiting;

        switch (state)
        {
            case GameState.Waiting:
                UpdateLobbyPanel(nm);
                break;
            case GameState.Running:
                UpdateGameplayHud(nm, gm);
                break;
            case GameState.Finished:
                UpdateResultPanel(nm, gm);
                break;
        }
    }

    private void UpdateConnectionPanel(NetworkManager nm)
    {
        bool hasOnline = onlineSession != null;
        if (onlineStatusText != null)
            onlineStatusText.text = hasOnline ? $"Status Online: {onlineSession.Status}" : "OnlineSessionLab tidak ditemukan";

        bool canOnline = hasOnline && onlineSession.Ready && !onlineSession.Busy && !onlineSession.InSession;
        if (onlineCreateButton != null) onlineCreateButton.interactable = canOnline;
        if (onlineJoinButton != null) onlineJoinButton.interactable = canOnline;

        if (connectionMessageText != null)
        {
            string disconnect = nm != null && !string.IsNullOrEmpty(nm.DisconnectReason)
                ? $"Terputus: {nm.DisconnectReason}"
                : "";
            connectionMessageText.text = !string.IsNullOrEmpty(disconnect) ? disconnect : statusMessage;
        }
    }

    private void UpdateLobbyPanel(NetworkManager nm)
    {
        bool isOnlineHost = onlineSession != null && onlineSession.InSession && nm.IsHost && !string.IsNullOrEmpty(onlineSession.JoinCode);
        bool isLanHost = nm.IsHost && (onlineSession == null || !onlineSession.InSession);

        if (lobbyRoomInfoText != null)
        {
            if (isOnlineHost)
                lobbyRoomInfoText.text = $"Mode: Online Host  |  Join Code: <color=#FFD54F>{onlineSession.JoinCode}</color>";
            else if (isLanHost)
                lobbyRoomInfoText.text = $"Mode: LAN Host  |  IP Lokal: <color=#81D4FA>{GetLocalIPv4()}</color>";
            else if (nm.IsClient && !nm.IsConnectedClient)
                lobbyRoomInfoText.text = "Menunggu koneksi ke server...";
            else
                lobbyRoomInfoText.text = "Mode: Client  |  Menunggu Host memulai pertandingan";
        }

        if (copyCodeButton != null)
            copyCodeButton.gameObject.SetActive(isOnlineHost);

        var players = GetSortedPlayers();
        for (int slot = 0; slot < 4; slot++)
        {
            StashPlayerController found = null;
            foreach (var p in players)
            {
                if (p.SlotIndex.Value == slot) { found = p; break; }
            }

            if (lobbySlotBadges[slot] != null)
                lobbySlotBadges[slot].color = found != null ? TeamColors[slot] : new Color(TeamColors[slot].r, TeamColors[slot].g, TeamColors[slot].b, 0.25f);

            if (lobbySlotTexts[slot] != null)
            {
                if (found != null)
                {
                    string you = found.IsOwner ? " <color=#FFD54F>(Anda)</color>" : "";
                    lobbySlotTexts[slot].text = $"Slot {slot + 1} ({TeamNames[slot]}): Pemain ID {found.OwnerClientId}{you}";
                }
                else
                {
                    lobbySlotTexts[slot].text = $"Slot {slot + 1} ({TeamNames[slot]}): <color=#888888>Kosong</color>";
                }
            }
        }

        int playerCount = nm.ConnectedClientsIds.Count;
        if (startMatchButton != null)
        {
            startMatchButton.gameObject.SetActive(nm.IsServer);
            startMatchButton.interactable = nm.IsServer && playerCount >= 2;
        }

        if (lobbyStatusText != null)
        {
            lobbyStatusText.text = playerCount < 2
                ? $"Pemain terhubung: {playerCount}/4 (Minimal 2 pemain untuk mulai)"
                : $"Pemain terhubung: {playerCount}/4 - Siap dimulai!";
        }
    }

    private void UpdateGameplayHud(NetworkManager nm, StashGameManager gm)
    {
        if (gm == null) return;

        int sec = gm.RemainingSeconds.Value;
        if (timerText != null)
        {
            int m = sec / 60;
            int s = sec % 60;
            timerText.text = $"{m:00}:{s:00}";
            timerText.color = sec <= 20 ? new Color(1f, 0.35f, 0.30f) : Color.white;
        }

        var players = GetSortedPlayers();
        StashPlayerController localPlayer = null;

        for (int slot = 0; slot < 4; slot++)
        {
            StashPlayerController p = null;
            foreach (var candidate in players)
            {
                if (candidate.SlotIndex.Value == slot) { p = candidate; break; }
            }

            if (p != null && p.IsOwner) localPlayer = p;

            if (hudScoreBadges[slot] != null)
                hudScoreBadges[slot].gameObject.SetActive(p != null);

            if (hudScoreTexts[slot] != null)
            {
                if (p != null)
                {
                    string you = p.IsOwner ? " (Anda)" : "";
                    string carry = p.IsCarryingGolden.Value ? " [GOLDEN]" : p.CarriedCount.Value > 0 ? $" [+{p.CarriedCount.Value}]" : "";
                    hudScoreTexts[slot].text = $"{TeamNames[slot]} ID {p.OwnerClientId}{you}: <b>{p.Score.Value}</b>{carry}";
                }
                else
                {
                    hudScoreTexts[slot].text = "";
                }
            }
        }

        if (localPlayer == null && nm.SpawnManager != null)
        {
            var localObj = nm.SpawnManager.GetLocalPlayerObject();
            if (localObj != null) localPlayer = localObj.GetComponent<StashPlayerController>();
        }

        if (localPlayer != null)
        {
            if (bagCountText != null)
            {
                if (localPlayer.IsCarryingGolden.Value)
                {
                    bagCountText.text = "Tas: <color=#FFD54F>GOLDEN ITEM (3/3 - 6 Poin!)</color>";
                }
                else
                {
                    int carried = localPlayer.CarriedCount.Value;
                    string comboHint = carried == 2 ? " (+1 Bonus)" : carried == 3 ? " (+2 Bonus!)" : "";
                    bagCountText.text = $"Tas: <b>{carried}/3</b>{comboHint}";
                }
            }

            float cd = localPlayer.DashCooldownRemaining;
            float maxCd = Mathf.Max(0.1f, localPlayer.dashCooldown);
            float fill = 1f - Mathf.Clamp01(cd / maxCd);

            if (dashFillImage != null)
            {
                dashFillImage.fillAmount = fill;
                dashFillImage.color = cd <= 0.01f ? new Color(0.25f, 0.85f, 0.45f) : new Color(0.25f, 0.65f, 0.95f);
            }

            if (dashLabelText != null)
                dashLabelText.text = cd <= 0.01f ? "DASH SIAP [Space / Shift]" : $"Dash Cooldown: {cd:0.0}s";

            if (playerStateText != null)
            {
                if (localPlayer.IsStunned.Value)
                    playerStateText.text = "<color=#FF5252>TERKENA STUN!</color>";
                else if (localPlayer.IsInvulnerable.Value)
                    playerStateText.text = "<color=#40C4FF>KEBAL TABRAK</color>";
                else
                    playerStateText.text = "";
            }
        }
    }

    private void UpdateResultPanel(NetworkManager nm, StashGameManager gm)
    {
        if (gm == null) return;

        if (resultHeadlineText != null)
        {
            if (gm.IsDraw.Value)
                resultHeadlineText.text = "<color=#FFD54F>HASIL: SERI!</color>";
            else if (gm.WinnerId.Value == (int)nm.LocalClientId)
                resultHeadlineText.text = "<color=#69F0AE>ANDA MENANG!</color>";
            else
                resultHeadlineText.text = $"<color=#FF8A65>PEMAIN ID {gm.WinnerId.Value} MENANG!</color>";
        }

        if (resultRankingText != null)
        {
            string raw = gm.Ranking.Value.ToString();
            resultRankingText.text = string.IsNullOrEmpty(raw) ? "Tidak ada data peringkat." : raw.Replace("|", "\n");
        }

        if (playAgainButton != null)
            playAgainButton.gameObject.SetActive(nm.IsServer);
    }

    // Button Callbacks
    private void OnClickLanHost()
    {
        HideSessionPanels();

        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            RefreshVisibility();
            return;
        }
        ConnectionRulesLab.ConfigureLanHost(7777);
        statusMessage = nm.StartHost() ? "Host LAN aktif" : "Host LAN gagal dimulai";
        RefreshVisibility();
    }

    private void OnClickLanClient()
    {
        HideSessionPanels();

        var nm = NetworkManager.Singleton;
        if (nm == null)
        {
            RefreshVisibility();
            return;
        }

        string ip = ipInputField != null && !string.IsNullOrWhiteSpace(ipInputField.text)
            ? ipInputField.text.Trim()
            : "127.0.0.1";
        ConnectionRulesLab.ConfigureLanClient(ip, 7777);

        statusMessage = nm.StartClient() ? "Menghubungkan ke Host LAN..." : "Client LAN gagal dimulai";
        RefreshVisibility();
    }

    private void OnClickOnlineCreate()
    {
        HideSessionPanels();
        if (onlineSession != null) onlineSession.CreateRoom();
        RefreshVisibility();
    }

    private void OnClickOnlineJoin()
    {
        HideSessionPanels();
        if (onlineSession == null)
        {
            RefreshVisibility();
            return;
        }
        string code = joinCodeInputField != null ? joinCodeInputField.text.Trim().ToUpperInvariant() : "";
        onlineSession.JoinRoom(code);
        RefreshVisibility();
    }

    private void OnClickCopyCode()
    {
        if (onlineSession == null || string.IsNullOrEmpty(onlineSession.JoinCode)) return;
        GUIUtility.systemCopyBuffer = onlineSession.JoinCode;
        copyFeedbackTimer = 2f;
        if (copyFeedbackText != null)
        {
            copyFeedbackText.text = "Kode disalin!";
            copyFeedbackText.gameObject.SetActive(true);
        }
    }

    private void OnClickStartMatch()
    {
        var gm = StashGameManager.Instance;
        if (gm == null) return;
        if (!gm.StartMatch())
            statusMessage = "Butuh minimal 2 pemain untuk memulai!";
    }

    private void OnClickLeave()
    {
        HideSessionPanels();

        if (onlineSession != null && onlineSession.InSession)
            onlineSession.Leave();
        else if (NetworkManager.Singleton != null)
            NetworkManager.Singleton.Shutdown();

        statusMessage = "Keluar dari sesi";
        RefreshVisibility();
    }

    private static List<StashPlayerController> GetSortedPlayers()
    {
        var list = new List<StashPlayerController>(FindObjectsByType<StashPlayerController>(FindObjectsSortMode.None));
        list.Sort((a, b) => a.SlotIndex.Value.CompareTo(b.SlotIndex.Value));
        return list;
    }

    private static string GetLocalIPv4()
    {
        try
        {
            string fallback = "127.0.0.1";
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {
                if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                {
                    string s = ip.ToString();
                    if (s.StartsWith("192.168.") || s.StartsWith("10.") || s.StartsWith("172."))
                        return s;
                    fallback = s;
                }
            }
            return fallback;
        }
        catch
        {
            return "127.0.0.1";
        }
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var esGo = new GameObject("EventSystem");
        esGo.AddComponent<EventSystem>();
        esGo.AddComponent<StandaloneInputModule>();
    }

    private void BuildUIIfNeeded()
    {
        if (mainCanvas == null)
        {
            var canvasGo = new GameObject("StashUICanvas");
            canvasGo.transform.SetParent(transform, false);
            mainCanvas = canvasGo.AddComponent<Canvas>();
            mainCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            mainCanvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
        }

        BuildConnectionPanel();
        BuildLobbyPanel();
        BuildGameplayHud();
        BuildResultPanel();
        BuildBgmMuteButton();
        HideSessionPanels();
    }

    private void BuildMainMenuBackdrop()
    {
        mainMenuBackdrop = new GameObject("MainMenuBackdrop");
        mainMenuBackdrop.transform.SetParent(mainCanvas.transform, false);
        var rt = mainMenuBackdrop.AddComponent<RectTransform>();
        StretchFull(rt);

        var bgImg = mainMenuBackdrop.AddComponent<Image>();
        bgImg.sprite = CreateGradientSprite(
            new Color(0.06f, 0.08f, 0.16f, 1f),
            new Color(0.10f, 0.10f, 0.22f, 1f),
            new Color(0.14f, 0.09f, 0.22f, 1f));
        bgImg.color = Color.white;
        bgImg.raycastTarget = true;

        // Aksen geometris / kartu low-poly party di tepi layar (tidak menghalangi panel tengah)
        CreateDecorCard("DecorCard_TopLeft", mainMenuBackdrop.transform,
            new Vector2(0f, 1f), new Vector2(180f, -150f), new Vector2(460f, 460f), 28f,
            new Color(0.15f, 0.18f, 0.30f, 0.50f));
        CreateDecorCard("DecorAccent_TopLeft", mainMenuBackdrop.transform,
            new Vector2(0f, 1f), new Vector2(110f, -120f), new Vector2(220f, 220f), 45f,
            new Color(TeamColors[1].r, TeamColors[1].g, TeamColors[1].b, 0.16f));

        CreateDecorCard("DecorCard_BottomLeft", mainMenuBackdrop.transform,
            new Vector2(0f, 0f), new Vector2(160f, 140f), new Vector2(380f, 380f), -22f,
            new Color(0.14f, 0.16f, 0.28f, 0.45f));
        CreateDecorCard("DecorAccent_BottomLeft", mainMenuBackdrop.transform,
            new Vector2(0f, 0f), new Vector2(250f, 90f), new Vector2(160f, 160f), 18f,
            new Color(TeamColors[2].r, TeamColors[2].g, TeamColors[2].b, 0.14f));

        CreateDecorCard("DecorCard_TopRight", mainMenuBackdrop.transform,
            new Vector2(1f, 1f), new Vector2(-170f, -140f), new Vector2(420f, 420f), -32f,
            new Color(0.16f, 0.15f, 0.30f, 0.48f));
        CreateDecorCard("DecorAccent_TopRight", mainMenuBackdrop.transform,
            new Vector2(1f, 1f), new Vector2(-120f, -190f), new Vector2(190f, 190f), 15f,
            new Color(TeamColors[3].r, TeamColors[3].g, TeamColors[3].b, 0.14f));

        CreateDecorCard("DecorCard_BottomRight", mainMenuBackdrop.transform,
            new Vector2(1f, 0f), new Vector2(-180f, 150f), new Vector2(460f, 460f), 24f,
            new Color(0.15f, 0.14f, 0.28f, 0.50f));
        CreateDecorCard("DecorAccent_BottomRight", mainMenuBackdrop.transform,
            new Vector2(1f, 0f), new Vector2(-110f, 110f), new Vector2(210f, 210f), -45f,
            new Color(TeamColors[0].r, TeamColors[0].g, TeamColors[0].b, 0.15f));
    }

    private void BuildConnectionPanel()
    {
        BuildMainMenuBackdrop();

        connectionPanel = CreatePanel("ConnectionPanel", mainCanvas.transform, new Vector2(780f, 780f), new Color(0.08f, 0.10f, 0.14f, 0.96f));
        var layout = AddVerticalLayout(connectionPanel, 16, new RectOffset(44, 44, 36, 36));
        layout.childAlignment = TextAnchor.MiddleCenter;

        CreateText("Title", connectionPanel.transform, "STASH & DASH", 50, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.84f, 0.2f), 68f);
        CreateText("Subtitle", connectionPanel.transform, "3D Low-Poly Party Multiplayer", 20, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.75f, 0.80f, 0.88f), 34f);

        CreateText("LanHeader", connectionPanel.transform, "--- MODE LAN ---", 22, FontStyles.Bold, TextAlignmentOptions.Center, new Color(0.50f, 0.85f, 1f), 40f);
        lanHostButton = CreateButton("BtnLanHost", connectionPanel.transform, "Mulai Host (LAN)", new Color(0.18f, 0.55f, 0.85f), 54f);
        lanHostButton.onClick.AddListener(OnClickLanHost);

        var lanRow = CreateHorizontalGroup("LanJoinRow", connectionPanel.transform, 14f, 54f);
        ipInputField = CreateInputField("InputLanIP", lanRow.transform, "IP Host (127.0.0.1)", "127.0.0.1", 280f, 54f);
        lanClientButton = CreateButton("BtnLanClient", lanRow.transform, "Gabung sebagai Client (LAN)", new Color(0.24f, 0.65f, 0.38f), 54f);
        lanClientButton.onClick.AddListener(OnClickLanClient);

        CreateText("OnlineHeader", connectionPanel.transform, "--- MODE ONLINE (RELAY) ---", 22, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.78f, 0.35f), 40f);
        onlineStatusText = CreateText("OnlineStatus", connectionPanel.transform, "Menghubungkan ke layanan...", 18, FontStyles.Italic, TextAlignmentOptions.Center, Color.white, 32f);

        onlineCreateButton = CreateButton("BtnOnlineCreate", connectionPanel.transform, "Buat Room Online (Host)", new Color(0.85f, 0.52f, 0.14f), 54f);
        onlineCreateButton.onClick.AddListener(OnClickOnlineCreate);

        var onlineRow = CreateHorizontalGroup("OnlineJoinRow", connectionPanel.transform, 14f, 54f);
        joinCodeInputField = CreateInputField("InputJoinCode", onlineRow.transform, "Kode 6 Huruf", "", 240f, 54f);
        joinCodeInputField.characterLimit = 6;
        joinCodeInputField.onValueChanged.AddListener(val =>
        {
            string upper = val.ToUpperInvariant();
            if (upper != val) joinCodeInputField.text = upper;
        });
        onlineJoinButton = CreateButton("BtnOnlineJoin", onlineRow.transform, "Gabung Room Online", new Color(0.55f, 0.35f, 0.85f), 54f);
        onlineJoinButton.onClick.AddListener(OnClickOnlineJoin);

        connectionMessageText = CreateText("ConnectionMsg", connectionPanel.transform, "", 18, FontStyles.Normal, TextAlignmentOptions.Center, new Color(1f, 0.45f, 0.45f), 50f);
    }

    private void BuildLobbyPanel()
    {
        lobbyPanel = CreatePanel("LobbyPanel", mainCanvas.transform, new Vector2(820f, 600f), new Color(0.08f, 0.10f, 0.14f, 0.92f));
        var layout = AddVerticalLayout(lobbyPanel, 12, new RectOffset(40, 40, 32, 32));
        layout.childAlignment = TextAnchor.MiddleCenter;

        CreateText("LobbyTitle", lobbyPanel.transform, "LOBI PERTANDINGAN", 36, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, 48f);

        var infoRow = CreateHorizontalGroup("RoomInfoRow", lobbyPanel.transform, 12f, 48f);
        lobbyRoomInfoText = CreateText("RoomInfoText", infoRow.transform, "Mode: ...", 22, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, 48f);
        lobbyRoomInfoText.enableAutoSizing = true;
        lobbyRoomInfoText.fontSizeMin = 16f;
        lobbyRoomInfoText.fontSizeMax = 22f;
        copyCodeButton = CreateButton("BtnCopyCode", infoRow.transform, "Copy", new Color(0.25f, 0.55f, 0.85f), 48f, 110f);
        copyCodeButton.onClick.AddListener(OnClickCopyCode);

        copyFeedbackText = CreateText("CopyFeedback", lobbyPanel.transform, "", 18, FontStyles.Italic, TextAlignmentOptions.Center, new Color(0.4f, 1f, 0.6f), 24f);
        copyFeedbackText.gameObject.SetActive(false);

        for (int i = 0; i < 4; i++)
        {
            var slotRow = CreateHorizontalGroup($"SlotRow_{i}", lobbyPanel.transform, 14f, 46f);
            var badgeGo = new GameObject($"Badge_{i}");
            badgeGo.transform.SetParent(slotRow.transform, false);
            var badgeImg = badgeGo.AddComponent<Image>();
            badgeImg.sprite = whiteSprite;
            badgeImg.color = TeamColors[i];
            var badgeLe = badgeGo.AddComponent<LayoutElement>();
            badgeLe.preferredWidth = 30f;
            badgeLe.preferredHeight = 30f;
            lobbySlotBadges[i] = badgeImg;

            lobbySlotTexts[i] = CreateText($"SlotText_{i}", slotRow.transform, $"Slot {i + 1}: Kosong", 22, FontStyles.Normal, TextAlignmentOptions.Left, Color.white, 46f);
            lobbySlotTexts[i].enableAutoSizing = true;
            lobbySlotTexts[i].fontSizeMin = 16f;
            lobbySlotTexts[i].fontSizeMax = 22f;
        }

        lobbyStatusText = CreateText("LobbyStatus", lobbyPanel.transform, "", 18, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.8f, 0.85f, 0.9f), 32f);

        var btnRow = CreateHorizontalGroup("LobbyBtnRow", lobbyPanel.transform, 16f, 52f);
        startMatchButton = CreateButton("BtnStartMatch", btnRow.transform, "Mulai Pertandingan", new Color(0.20f, 0.72f, 0.36f), 52f);
        startMatchButton.onClick.AddListener(OnClickStartMatch);
        lobbyLeaveButton = CreateButton("BtnLobbyLeave", btnRow.transform, "Keluar", new Color(0.78f, 0.24f, 0.24f), 52f, 200f);
        lobbyLeaveButton.onClick.AddListener(OnClickLeave);
    }

    private void BuildGameplayHud()
    {
        gameplayHudPanel = new GameObject("GameplayHUD");
        gameplayHudPanel.transform.SetParent(mainCanvas.transform, false);
        var rt = gameplayHudPanel.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        // Timer di atas tengah
        var timerBg = CreateAnchoredBox("TimerBox", gameplayHudPanel.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -55f), new Vector2(240f, 80f),
            new Color(0.08f, 0.10f, 0.14f, 0.82f));
        timerText = CreateText("TimerText", timerBg.transform, "01:00", 48, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, 80f);
        StretchFull(timerText.rectTransform);

        // Banner Golden Item di bawah timer
        goldenAlertText = CreateText("GoldenAlert", gameplayHudPanel.transform, "", 28, FontStyles.Bold, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.2f), 48f);
        var gRt = goldenAlertText.rectTransform;
        gRt.anchorMin = new Vector2(0.5f, 1f);
        gRt.anchorMax = new Vector2(0.5f, 1f);
        gRt.anchoredPosition = new Vector2(0f, -125f);
        gRt.sizeDelta = new Vector2(900f, 48f);
        goldenAlertText.gameObject.SetActive(false);

        // Daftar skor pemain di kiri atas
        var scoreBox = CreateAnchoredBox("ScoreBoard", gameplayHudPanel.transform,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(215f, -120f), new Vector2(390f, 200f),
            new Color(0.08f, 0.10f, 0.14f, 0.78f));
        AddVerticalLayout(scoreBox, 8, new RectOffset(16, 16, 14, 14));

        for (int i = 0; i < 4; i++)
        {
            var row = CreateHorizontalGroup($"HudScoreRow_{i}", scoreBox.transform, 10f, 36f);
            var badgeGo = new GameObject($"HudBadge_{i}");
            badgeGo.transform.SetParent(row.transform, false);
            var badgeImg = badgeGo.AddComponent<Image>();
            badgeImg.sprite = whiteSprite;
            badgeImg.color = TeamColors[i];
            var le = badgeGo.AddComponent<LayoutElement>();
            le.preferredWidth = 20f;
            le.preferredHeight = 20f;
            hudScoreBadges[i] = badgeImg;

            hudScoreTexts[i] = CreateText($"HudScoreText_{i}", row.transform, "", 20, FontStyles.Normal, TextAlignmentOptions.Left, Color.white, 36f);
            hudScoreTexts[i].enableAutoSizing = true;
            hudScoreTexts[i].fontSizeMin = 15f;
            hudScoreTexts[i].fontSizeMax = 20f;
        }

        // Panel Status Bawah Tengah (Tas & Dash Cooldown)
        var bottomBox = CreateAnchoredBox("BottomStatus", gameplayHudPanel.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(560f, 108f),
            new Color(0.08f, 0.10f, 0.14f, 0.85f));
        AddVerticalLayout(bottomBox, 10, new RectOffset(20, 20, 12, 12));

        var topInfo = CreateHorizontalGroup("BagAndStateRow", bottomBox.transform, 10f, 34f);
        bagCountText = CreateText("BagCountText", topInfo.transform, "Tas: 0/3", 20, FontStyles.Bold, TextAlignmentOptions.Left, Color.white, 34f);
        bagCountText.enableAutoSizing = true;
        bagCountText.fontSizeMin = 16f;
        bagCountText.fontSizeMax = 20f;
        bagCountText.GetComponent<LayoutElement>().flexibleWidth = 1.4f;

        playerStateText = CreateText("PlayerStateText", topInfo.transform, "", 18, FontStyles.Bold, TextAlignmentOptions.Right, Color.white, 34f);
        playerStateText.enableAutoSizing = true;
        playerStateText.fontSizeMin = 14f;
        playerStateText.fontSizeMax = 18f;
        playerStateText.GetComponent<LayoutElement>().flexibleWidth = 0.8f;

        // Bar Dash Cooldown
        var dashBg = new GameObject("DashBarBg");
        dashBg.transform.SetParent(bottomBox.transform, false);
        var dashBgImg = dashBg.AddComponent<Image>();
        dashBgImg.sprite = whiteSprite;
        dashBgImg.color = new Color(0.20f, 0.22f, 0.28f, 1f);
        var dashBgLe = dashBg.AddComponent<LayoutElement>();
        dashBgLe.preferredHeight = 36f;

        var dashFillGo = new GameObject("DashBarFill");
        dashFillGo.transform.SetParent(dashBg.transform, false);
        dashFillImage = dashFillGo.AddComponent<Image>();
        dashFillImage.sprite = whiteSprite;
        dashFillImage.type = Image.Type.Filled;
        dashFillImage.fillMethod = Image.FillMethod.Horizontal;
        dashFillImage.fillAmount = 1f;
        dashFillImage.color = new Color(0.25f, 0.85f, 0.45f);
        StretchFull(dashFillImage.rectTransform);

        dashLabelText = CreateText("DashLabel", dashBg.transform, "DASH SIAP [Space / Shift]", 18, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, 36f);
        StretchFull(dashLabelText.rectTransform, 10f, 2f);
    }

    private void BuildResultPanel()
    {
        resultPanel = CreatePanel("ResultPanel", mainCanvas.transform, new Vector2(720f, 520f), new Color(0.08f, 0.10f, 0.14f, 0.94f));
        var layout = AddVerticalLayout(resultPanel, 16, new RectOffset(40, 40, 36, 36));
        layout.childAlignment = TextAnchor.MiddleCenter;

        CreateText("ResultTitle", resultPanel.transform, "PERTANDINGAN SELESAI", 36, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, 48f);
        resultHeadlineText = CreateText("ResultHeadline", resultPanel.transform, "", 32, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, 44f);
        resultHeadlineText.enableAutoSizing = true;
        resultHeadlineText.fontSizeMin = 22f;
        resultHeadlineText.fontSizeMax = 32f;

        resultRankingText = CreateText("ResultRanking", resultPanel.transform, "", 24, FontStyles.Normal, TextAlignmentOptions.Center, new Color(0.90f, 0.92f, 0.96f), 210f);
        resultRankingText.enableAutoSizing = true;
        resultRankingText.fontSizeMin = 16f;
        resultRankingText.fontSizeMax = 24f;

        var btnRow = CreateHorizontalGroup("ResultBtnRow", resultPanel.transform, 16f, 54f);
        playAgainButton = CreateButton("BtnPlayAgain", btnRow.transform, "Main Lagi", new Color(0.20f, 0.72f, 0.36f), 54f);
        playAgainButton.onClick.AddListener(OnClickStartMatch);
        resultLeaveButton = CreateButton("BtnResultLeave", btnRow.transform, "Keluar", new Color(0.78f, 0.24f, 0.24f), 54f, 200f);
        resultLeaveButton.onClick.AddListener(OnClickLeave);
    }

    private void BuildBgmMuteButton()
    {
        bgmMuteButton = CreateButton("BtnToggleBGM", mainCanvas.transform, "BGM: ON", new Color(0.16f, 0.22f, 0.30f, 0.90f), 40f, 148f);
        var rt = bgmMuteButton.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-96f, -38f);
        rt.sizeDelta = new Vector2(148f, 40f);

        bgmMuteButtonText = bgmMuteButton.GetComponentInChildren<TMP_Text>();
        if (bgmMuteButtonText != null)
            bgmMuteButtonText.fontSize = 18f;

        bgmMuteButton.onClick.AddListener(OnClickToggleBgm);
        RefreshBgmMuteButton();
    }

    private void OnClickToggleBgm()
    {
        var audioMgr = StashAudioManager.Instance ?? FindFirstObjectByType<StashAudioManager>();
        if (audioMgr != null)
        {
            audioMgr.ToggleBgmMute();
        }
        else
        {
            var bgmGo = GameObject.Find("BGMManager");
            var src = bgmGo != null ? bgmGo.GetComponent<AudioSource>() : null;
            if (src != null) src.mute = !src.mute;
        }
        RefreshBgmMuteButton();
    }

    private void RefreshBgmMuteButton()
    {
        if (bgmMuteButton == null) return;

        bool isMuted = false;
        var audioMgr = StashAudioManager.Instance ?? FindFirstObjectByType<StashAudioManager>();
        if (audioMgr != null)
        {
            isMuted = audioMgr.IsBgmMuted;
        }
        else
        {
            var bgmGo = GameObject.Find("BGMManager");
            var src = bgmGo != null ? bgmGo.GetComponent<AudioSource>() : null;
            if (src != null) isMuted = src.mute;
        }

        if (bgmMuteButtonText != null)
            bgmMuteButtonText.text = isMuted ? "BGM: OFF" : "BGM: ON";

        var img = bgmMuteButton.GetComponent<Image>();
        if (img != null)
            img.color = isMuted ? new Color(0.45f, 0.20f, 0.22f, 0.90f) : new Color(0.16f, 0.22f, 0.30f, 0.90f);
    }

    // UI Helper Builders
    private GameObject CreatePanel(string name, Transform parent, Vector2 size, Color bgColor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = bgColor;
        return go;
    }

    private GameObject CreateAnchoredBox(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color bgColor)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = bgColor;
        return go;
    }

    private VerticalLayoutGroup AddVerticalLayout(GameObject go, float spacing, RectOffset padding)
    {
        var vlg = go.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = spacing;
        vlg.padding = padding;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        return vlg;
    }

    private GameObject CreateHorizontalGroup(string name, Transform parent, float spacing, float height)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var hlg = go.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = spacing;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = false;
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        return go;
    }

    private TMP_Text CreateText(string name, Transform parent, string text, float fontSize, FontStyles style, TextAlignmentOptions align, Color color, float height)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.alignment = align;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        return tmp;
    }

    private Button CreateButton(string name, Transform parent, string label, Color bgColor, float height, float preferredWidth = -1f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = bgColor;

        var btn = go.AddComponent<Button>();
        var colors = btn.colors;
        colors.highlightedColor = bgColor * 1.15f;
        colors.pressedColor = bgColor * 0.85f;
        colors.disabledColor = new Color(0.35f, 0.35f, 0.38f, 0.7f);
        btn.colors = colors;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = height;
        if (preferredWidth > 0f)
        {
            le.preferredWidth = preferredWidth;
            le.flexibleWidth = 0f;
        }
        else
        {
            le.flexibleWidth = 1f;
        }

        var tmp = CreateText("Label", go.transform, label, 20, FontStyles.Bold, TextAlignmentOptions.Center, Color.white, height);
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 16f;
        tmp.fontSizeMax = 22f;
        tmp.margin = new Vector4(8f, 2f, 8f, 2f);
        StretchFull(tmp.rectTransform, 10f, 4f);
        return btn;
    }

    private TMP_InputField CreateInputField(string name, Transform parent, string placeholderText, string initialText, float width, float height)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.16f, 0.19f, 0.25f, 1f);

        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        le.preferredHeight = height;
        le.flexibleWidth = 0f;

        var textArea = new GameObject("TextArea");
        textArea.transform.SetParent(go.transform, false);
        var taRt = textArea.AddComponent<RectTransform>();
        StretchFull(taRt, 14f, 6f);
        textArea.AddComponent<RectMask2D>();

        var placeholder = new GameObject("Placeholder");
        placeholder.transform.SetParent(textArea.transform, false);
        var phTmp = placeholder.AddComponent<TextMeshProUGUI>();
        phTmp.text = placeholderText;
        phTmp.fontSize = 18;
        phTmp.fontStyle = FontStyles.Italic;
        phTmp.color = new Color(0.55f, 0.60f, 0.68f);
        phTmp.alignment = TextAlignmentOptions.MidlineLeft;
        StretchFull(phTmp.rectTransform);

        var textObj = new GameObject("Text");
        textObj.transform.SetParent(textArea.transform, false);
        var txtTmp = textObj.AddComponent<TextMeshProUGUI>();
        txtTmp.fontSize = 20;
        txtTmp.color = Color.white;
        txtTmp.alignment = TextAlignmentOptions.MidlineLeft;
        StretchFull(txtTmp.rectTransform);

        var input = go.AddComponent<TMP_InputField>();
        input.textViewport = taRt;
        input.textComponent = txtTmp;
        input.placeholder = phTmp;
        input.text = initialText;
        return input;
    }

    private static void StretchFull(RectTransform rt, float padX = 0f, float padY = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(padX, padY);
        rt.offsetMax = new Vector2(-padX, -padY);
    }

    private void CreateDecorCard(string name, Transform parent, Vector2 anchor, Vector2 anchoredPos, Vector2 size, float angleZ, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.Euler(0f, 0f, angleZ);

        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;
        img.raycastTarget = false;
    }

    private static Sprite CreateGradientSprite(Color topColor, Color midColor, Color bottomColor)
    {
        const int height = 256;
        var tex = new Texture2D(2, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < height; y++)
        {
            float t = y / (float)(height - 1);
            Color c = t < 0.5f
                ? Color.Lerp(bottomColor, midColor, t * 2f)
                : Color.Lerp(midColor, topColor, (t - 0.5f) * 2f);
            c.a = 1f;
            tex.SetPixel(0, y, c);
            tex.SetPixel(1, y, c);
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 2, height), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateWhiteSprite()
    {
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
    }
}
