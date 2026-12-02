using Unity.Netcode;
using UnityEngine;

public static class GameInfoPanelLab
{
    public static void Draw(NetworkManager nm)
    {
        var gm = GameManagerLab.Instance;
        if (gm == null)
        {
            GUILayout.Label("Menunggu data permainan...");
            return;
        }

        string status = gm.State.Value switch
        {
            GameState.Waiting => "Menunggu dimulai",
            GameState.Running => "Berjalan",
            _ => "Selesai"
        };
        GUILayout.Label("Status: " + status);
        GUILayout.Label("Waktu: " + gm.RemainingSeconds.Value + " detik");

        foreach (var p in UnityEngine.Object.FindObjectsByType<NetworkPlayerLab>(
            FindObjectsSortMode.None))
            GUILayout.Label($"Pemain ID {p.OwnerClientId}"
                + (p.IsOwner ? " (Anda)" : "") + ": skor " + p.Score.Value);

        if (gm.State.Value == GameState.Finished)
        {
            if (gm.IsDraw.Value)
                GUILayout.Label("HASIL: SERI");
            else if (gm.WinnerId.Value == (int)nm.LocalClientId)
                GUILayout.Label("HASIL: ANDA MENANG");
            else
                GUILayout.Label("HASIL: ANDA KALAH (pemenang ID "
                    + gm.WinnerId.Value + ")");
        }
    }
}