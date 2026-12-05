using System.Collections.Generic;
using UnityEngine;

public class StashAudioManager : MonoBehaviour
{
    public static StashAudioManager Instance { get; private set; }

    [Header("Volume Settings")]
    [Range(0f, 1f)] public float sfxVolume = 0.75f;
    public bool muted;

    [Header("BGM Settings")]
    [Range(0f, 1f)] public float bgmVolume = 0.4f;
    public bool bgmMuted;
    [SerializeField] private AudioSource bgmSource;

    [Header("Optional Audio Clips (Auto-synthesized if null)")]
    [SerializeField] private AudioClip itemPickedClip;
    [SerializeField] private AudioClip dashClip;
    [SerializeField] private AudioClip stunClip;
    [SerializeField] private AudioClip scoreDepositedClip;
    [SerializeField] private AudioClip comboDepositClip;
    [SerializeField] private AudioClip goldenSpawnClip;
    [SerializeField] private AudioClip matchStartClip;
    [SerializeField] private AudioClip matchEndClip;

    private AudioSource sfxSource;
    private StashGameManager boundGameManager;
    private readonly HashSet<StashPlayerController> boundPlayers = new();
    private float nextPlayerScanTime;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
        }

        GenerateFallbackClips();
        BindBgmSource();

        if (bgmSource != null && !bgmMuted && bgmSource.clip != null && !bgmSource.isPlaying)
            bgmSource.Play();
    }

    private void Update()
    {
        BindGameManagerIfNeeded();

        if (Time.unscaledTime >= nextPlayerScanTime)
        {
            nextPlayerScanTime = Time.unscaledTime + 0.5f;
            ScanAndBindPlayers();
        }
    }

    private void OnDestroy()
    {
        UnbindGameManager();
        UnbindAllPlayers();
        if (Instance == this) Instance = null;
    }

    private void BindGameManagerIfNeeded()
    {
        var gm = StashGameManager.Instance;
        if (gm == boundGameManager) return;

        UnbindGameManager();
        boundGameManager = gm;
        if (boundGameManager != null)
        {
            boundGameManager.OnMatchStarted += PlayMatchStart;
            boundGameManager.OnMatchEnded += PlayMatchEnd;
            boundGameManager.OnGoldenItemSpawned += PlayGoldenSpawn;
        }
    }

    private void UnbindGameManager()
    {
        if (boundGameManager == null) return;
        boundGameManager.OnMatchStarted -= PlayMatchStart;
        boundGameManager.OnMatchEnded -= PlayMatchEnd;
        boundGameManager.OnGoldenItemSpawned -= PlayGoldenSpawn;
        boundGameManager = null;
    }

    private void ScanAndBindPlayers()
    {
        boundPlayers.RemoveWhere(p => p == null);

        var players = FindObjectsByType<StashPlayerController>(FindObjectsSortMode.None);
        foreach (var p in players)
        {
            if (p == null || boundPlayers.Contains(p)) continue;
            p.OnItemPicked += PlayItemPicked;
            p.OnDashTriggered += PlayDash;
            p.OnPlayerStunned += PlayStun;
            p.OnScoreDeposited += PlayScoreDeposited;
            boundPlayers.Add(p);
        }
    }

    private void UnbindAllPlayers()
    {
        foreach (var p in boundPlayers)
        {
            if (p == null) continue;
            p.OnItemPicked -= PlayItemPicked;
            p.OnDashTriggered -= PlayDash;
            p.OnPlayerStunned -= PlayStun;
            p.OnScoreDeposited -= PlayScoreDeposited;
        }
        boundPlayers.Clear();
    }

    public void PlayItemPicked() => PlayClip(itemPickedClip, 0.85f);
    public void PlayDash() => PlayClip(dashClip, 0.75f);
    public void PlayStun() => PlayClip(stunClip, 0.90f);
    public void PlayGoldenSpawn() => PlayClip(goldenSpawnClip, 1.0f);
    public void PlayMatchStart() => PlayClip(matchStartClip, 0.90f);
    public void PlayMatchEnd() => PlayClip(matchEndClip, 1.0f);

    public void PlayScoreDeposited(int points)
    {
        if (points >= 3)
            PlayClip(comboDepositClip, 1.0f);
        else
            PlayClip(scoreDepositedClip, 0.90f);
    }

    public bool IsBgmMuted => bgmMuted;

    public void SetBgmMuted(bool isMuted)
    {
        bgmMuted = isMuted;
        BindBgmSource();
        if (bgmSource != null)
        {
            bgmSource.mute = bgmMuted;
            if (!bgmMuted && bgmSource.clip != null && !bgmSource.isPlaying)
                bgmSource.Play();
        }
    }

    public void ToggleBgmMute() => SetBgmMuted(!bgmMuted);

    private void BindBgmSource()
    {
        if (bgmSource == null)
        {
            var child = transform.Find("BGMSource");
            if (child != null)
                bgmSource = child.GetComponent<AudioSource>();
        }

        if (bgmSource == null)
        {
            var sources = GetComponents<AudioSource>();
            foreach (var src in sources)
            {
                if (src != null && src != sfxSource)
                {
                    bgmSource = src;
                    break;
                }
            }
        }

        if (bgmSource == null)
        {
            var bgmGo = GameObject.Find("BGMManager");
            if (bgmGo != null)
                bgmSource = bgmGo.GetComponent<AudioSource>();
        }

        if (bgmSource != null)
        {
            bgmSource.playOnAwake = true;
            bgmSource.spatialBlend = 0f;
            bgmSource.loop = true;
            bgmSource.volume = bgmVolume;
            bgmSource.mute = bgmMuted;
        }
    }

    private void PlayClip(AudioClip clip, float volumeScale)
    {
        if (muted || sfxSource == null || clip == null) return;
        sfxSource.PlayOneShot(clip, sfxVolume * volumeScale);
    }

    private void GenerateFallbackClips()
    {
        if (itemPickedClip == null)
            itemPickedClip = CreateArpeggioClip("SFX_ItemPicked", new[] { 587.33f, 880f }, 0.08f, 0.35f);

        if (dashClip == null)
            dashClip = CreateWhooshClip("SFX_Dash", 0.20f, 0.40f);

        if (stunClip == null)
            stunClip = CreateSweepClip("SFX_Stun", 320f, 95f, 0.28f, 0.45f);

        if (scoreDepositedClip == null)
            scoreDepositedClip = CreateArpeggioClip("SFX_ScoreDeposit", new[] { 523.25f, 659.25f, 783.99f }, 0.07f, 0.35f);

        if (comboDepositClip == null)
            comboDepositClip = CreateArpeggioClip("SFX_ComboDeposit", new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.07f, 0.40f);

        if (goldenSpawnClip == null)
            goldenSpawnClip = CreateArpeggioClip("SFX_GoldenSpawn", new[] { 659.25f, 783.99f, 987.77f, 1318.51f }, 0.11f, 0.42f);

        if (matchStartClip == null)
            matchStartClip = CreateArpeggioClip("SFX_MatchStart", new[] { 440f, 440f, 880f }, 0.12f, 0.35f);

        if (matchEndClip == null)
            matchEndClip = CreateArpeggioClip("SFX_MatchEnd", new[] { 783.99f, 659.25f, 783.99f, 1046.50f }, 0.13f, 0.40f);
    }

    private static AudioClip CreateArpeggioClip(string name, float[] freqs, float noteDuration, float amplitude)
    {
        const int sampleRate = 44100;
        int samplesPerNote = Mathf.Max(1, Mathf.RoundToInt(sampleRate * noteDuration));
        int totalSamples = samplesPerNote * freqs.Length;
        float[] data = new float[totalSamples];

        for (int n = 0; n < freqs.Length; n++)
        {
            float freq = freqs[n];
            int offset = n * samplesPerNote;
            for (int i = 0; i < samplesPerNote; i++)
            {
                float t = i / (float)sampleRate;
                float env = 1f - (i / (float)samplesPerNote);
                data[offset + i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * amplitude;
            }
        }

        var clip = AudioClip.Create(name, totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateSweepClip(string name, float startFreq, float endFreq, float duration, float amplitude)
    {
        const int sampleRate = 44100;
        int totalSamples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] data = new float[totalSamples];
        float phase = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float progress = i / (float)totalSamples;
            float freq = Mathf.Lerp(startFreq, endFreq, progress);
            phase += 2f * Mathf.PI * freq / sampleRate;
            float env = 1f - progress;
            data[i] = Mathf.Sin(phase) * env * amplitude;
        }

        var clip = AudioClip.Create(name, totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateWhooshClip(string name, float duration, float amplitude)
    {
        const int sampleRate = 44100;
        int totalSamples = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] data = new float[totalSamples];
        var rng = new System.Random(1337);
        float lp = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float progress = i / (float)totalSamples;
            float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
            lp = Mathf.Lerp(lp, noise, 0.18f);
            float env = Mathf.Sin(progress * Mathf.PI);
            data[i] = lp * env * amplitude;
        }

        var clip = AudioClip.Create(name, totalSamples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
