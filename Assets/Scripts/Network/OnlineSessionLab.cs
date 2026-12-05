using System;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

public class OnlineSessionLab : MonoBehaviour
{
    public const int MaxPlayers = 4;

    public string Status { get; private set; } = "Menghubungkan ke layanan...";
    public string JoinCode { get; private set; } = "";
    public bool Ready { get; private set; }
    public bool Busy { get; private set; }
    public bool InSession => session != null;

    private ISession session;

    private async void Start()
    {
        try
        {
            await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            Ready = true;
            Status = "Online siap";
        }
        catch (Exception e)
        {
            Status = "Gagal masuk layanan online";
            Debug.LogException(e);
        }
    }

    // Host: membuat room. SDK otomatis memulai Host lewat Relay.
    public async void CreateRoom()
    {
        PrepareNewSession();
        if (!Ready || Busy || session != null) return;
        Busy = true;
        Status = "Membuat room...";
        try
        {
            var options = new SessionOptions { MaxPlayers = MaxPlayers }
                .WithRelayNetwork();
            session = await MultiplayerService.Instance.CreateSessionAsync(options);
            JoinCode = session.Code;
            Status = "Room dibuat";
        }
        catch (Exception e)
        {
            session = null;
            Status = "Gagal membuat room";
            Debug.LogException(e);
        }
        Busy = false;
    }

    // Client: bergabung memakai kode room. SDK otomatis memulai Client.
    public async void JoinRoom(string code)
    {
        PrepareNewSession();
        if (!Ready || Busy || session != null) return;
        if (string.IsNullOrWhiteSpace(code))
        {
            Status = "Isi kode room dulu";
            return;
        }
        Busy = true;
        Status = "Bergabung ke room...";
        try
        {
            session = await MultiplayerService.Instance
                .JoinSessionByCodeAsync(code.Trim());
            Status = "Bergabung ke room";
        }
        catch (Exception e)
        {
            session = null;
            Status = "Gagal bergabung (cek kode)";
            Debug.LogException(e);
        }
        Busy = false;
    }

    public async void Leave()
    {
        PrepareNewSession();
        if (session == null) return;
        try { await session.LeaveAsync(); }
        catch (Exception e) { Debug.LogException(e); }
        session = null;
        JoinCode = "";
        Status = "Online siap";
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
}