using Unity.Netcode;
using UnityEngine;

public class LabNetworkMenu : MonoBehaviour
{
    private string message = "";
    private string joinCodeInput = "";
    private OnlineSessionLab online;

    private void Awake()
    {
        online = GetComponent<OnlineSessionLab>();
    }

    private void OnGUI()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null) return;

        GUILayout.BeginArea(new Rect(10, 10, 320, 640), GUI.skin.box);

        if (!nm.IsListening)
        {
            GUILayout.Label("Game Kumpulkan Sphere");

            GUILayout.Label("--- Mode LAN ---");
            if (GUILayout.Button("Mulai Host (LAN)"))
                message = nm.StartHost()
                    ? "Host aktif" : "Host gagal dimulai";
            if (GUILayout.Button("Gabung sebagai Client (LAN)"))
                message = nm.StartClient()
                    ? "Mencoba terhubung..." : "Client gagal dimulai";

            GUILayout.Label("--- Mode Online ---");
            if (online != null)
            {
                GUILayout.Label(online.Status);
                GUI.enabled = online.Ready && !online.Busy;
                if (GUILayout.Button("Buat Room Online (Host)"))
                    online.CreateRoom();

                GUILayout.Label("Kode room:");
                joinCodeInput = GUILayout.TextField(joinCodeInput, 8).ToUpper();
                if (GUILayout.Button("Gabung Room Online"))
                    online.JoinRoom(joinCodeInput);
                GUI.enabled = true;
            }

            if (!string.IsNullOrEmpty(nm.DisconnectReason))
                GUILayout.Label("Terputus: " + nm.DisconnectReason);
        }
        else
        {
            GUILayout.Label("Mode: " + (nm.IsHost ? "Host" : "Client"));

            if (online != null && nm.IsHost
                && !string.IsNullOrEmpty(online.JoinCode))
                GUILayout.Label("Kode room: " + online.JoinCode);

            if (nm.IsClient && !nm.IsConnectedClient)
                GUILayout.Label("Menunggu koneksi ke server...");

            GameInfoPanelLab.Draw(nm);

            NetworkPlayerLab player = null;
            if (nm.IsClient && nm.IsConnectedClient)
            {
                var obj = nm.SpawnManager.GetLocalPlayerObject();
                if (obj != null)
                    player = obj.GetComponent<NetworkPlayerLab>();
            }

            if (player != null)
            {
                GUILayout.Label("Gerakkan pemain milik Anda");
                if (GUILayout.Button("Maju (+Z)")) player.RequestStep(0, 1);
                if (GUILayout.Button("Mundur (-Z)")) player.RequestStep(0, -1);
                if (GUILayout.Button("Kiri (-X)")) player.RequestStep(-1, 0);
                if (GUILayout.Button("Kanan (+X)")) player.RequestStep(1, 0);
            }

            var gm = GameManagerLab.Instance;
            if (nm.IsServer && gm != null && gm.State.Value != GameState.Running)
            {
                string label = gm.State.Value == GameState.Finished
                    ? "Mulai Ulang Pertandingan" : "Mulai Pertandingan";
                if (GUILayout.Button(label))
                    message = gm.StartMatch()
                        ? "Pertandingan dimulai"
                        : "Butuh 2 pemain terhubung";
            }

            if (GUILayout.Button("Putuskan / Hentikan"))
            {
                if (online != null && online.InSession)
                    online.Leave();
                else nm.Shutdown();
                message = "Sesi dihentikan";
            }
        }

        GUILayout.Label(message);
        GUILayout.EndArea();
    }
}