# AGENTS.md — Spesifikasi Proyek "Stash & Dash" (3D Low-Poly Multiplayer)

## 1. Ringkasan Proyek & Referensi
- **Engine:** Unity (Netcode for GameObjects + Unity Multiplayer Services / Relay).
- **Genre & Visual:** 3D Low-Poly Top-Down Party Game (2–4 Pemain), kamera top-down statis menyorot seluruh arena `20m x 20m`.
- **Platform:** PC (Keyboard: `WASD`/`Arrow` untuk bergerak, `Space`/`Shift` untuk Dash).
- **Skrip Referensi Lama:** Tersedia di folder `ReferenceScripts/` (di luar `Assets/`, jangan di-compile). Ikuti pola *Server-Authoritative*, penggunaan `NetworkVariable`, `[Rpc(SendTo.Server)]`, serta integrasi `OnlineSessionLab.cs` dan `ConnectionRulesLab.cs` yang sudah ada di `Assets/Scripts/Network/`.

---

## 2. Pembagian Zona Kerja (Strict Ownership)
Untuk mencegah konflik file antara dua AI agent:
- **Zona OpenCode (`Assets/Scripts/Core/` & `Assets/Scripts/Network/`):**
  - Bertanggung jawab penuh atas logika gameplay, sinkronisasi Netcode, fisika/tabrakan, dan aturan koneksi.
  - File: `StashGameManager.cs`, `StashPlayerController.cs`, `CollectibleItem.cs`, `TeamDropZone.cs`, dan penyesuaian referensi di `ConnectionRulesLab.cs`.
  - **DILARANG** menyentuh folder `UI/`, `Visuals/`, `Audio/`, `Editor/`, atau memodifikasi file `.scene`/`.prefab`/`.meta`.
- **Zona Antigravity (`Assets/Scripts/UI/`, `Assets/Scripts/Visuals/`, `Assets/Scripts/Audio/`, `Assets/Scripts/Editor/`):**
  - Bertanggung jawab penuh atas UI Canvas (TextMeshPro), efek audio, visual karakter/tumpukan barang, serta *Editor Script* generator aset low-poly (*kitbashing* primitif Unity + *procedural mesh* untuk Golden Item).
  - File: `StashUIManager.cs`, `PlayerVisualHandler.cs`, `StashAudioManager.cs`, `StashAssetGenerator.cs`.
  - **DILARANG** mengubah logika jaringan atau mengedit file di folder `Core/` maupun `Network/`.

---

## 3. Aturan & Angka Mekanik Inti (Gameplay Rules)
1. **Slot Pemain & Warna:**
   - Maksimal 4 pemain (`OwnerClientId % 4`): Slot 0 = Merah, Slot 1 = Biru, Slot 2 = Hijau, Slot 3 = Kuning.
   - Posisi awal (`StartSlots`) berada di 4 sudut arena `20m x 20m`.
2. **Kapasitas Bawaan & Skor (Risk vs Reward):**
   - Kapasitas maksimal tas: **3 item** (`CarriedCount`: 0 s.d. 3).
   - Penalti kecepatan gerak: **-12% per item** (0 item = 100%, 1 item = 88%, 2 item = 76%, 3 item = 64%).
   - Setor poin hanya sah di **DropZone yang warnanya sama** dengan slot pemain.
   - **Combo Bonus Setor Sekaligus:** 1 item = **1 poin**, 2 item = **3 poin** (+1 bonus), 3 item = **5 poin** (+2 bonus).
3. **Mekanik Dash, Stun & Drop Item:**
   - Tombol `Space`/`Shift` memicu **Dash** selama **0.25 detik**, dengan *cooldown* **2.5 detik**.
   - Jika pemain A melakukan Dash dan menabrak pemain B (yang membawa $\ge 1$ item dan tidak sedang kebal):
     - Pemain B terkena *knockback* ringan dan **Stun selama 0.6 detik**.
     - Pemain B menjatuhkan **maksimal 2 item** ke arah acak di sekitarnya. Item yang jatuh memiliki jeda *pickup* **0.8 detik** sebelum bisa diambil kembali.
     - Pemain B mendapat status **kebal tabrak (*invulnerable*) selama 2.0 detik** setelah terkena stun.
4. **Siklus Pertandingan & Golden Item:**
   - Durasi ronde: **60 detik** (`GameState`: `Waiting`, `Running`, `Finished`). Minimal 2 pemain untuk memulai.
   - Item reguler muncul di zona tengah arena (maksimal 6–8 item aktif bersamaan).
   - Saat sisa waktu **$\le 20$ detik**, muncul **1 Golden Item** di titik tengah arena yang langsung mengisi **3 slot tas** (bernilai **6 poin** jika berhasil disetor).

---

## 4. Kontrak Penghubung (Decoupling Interface: Core -> UI/Visual/Audio)
OpenCode **wajib** mengekspos properti dan event publik berikut agar Antigravity dapat melakukan *subscribe* tanpa menyentuh kode `Core/`:

### Pada `StashGameManager` (`NetworkBehaviour`, Singleton `Instance`):
- `NetworkVariable<GameState> State` (`Waiting`, `Running`, `Finished`)
- `NetworkVariable<int> RemainingSeconds`
- `NetworkVariable<int> WinnerId` & `NetworkVariable<bool> IsDraw`
- `NetworkVariable<FixedString512Bytes> Ranking`
- Method publik: `bool StartMatch()` (dipanggil Host dari tombol UI Lobby/Result).

### Pada `StashPlayerController` (`NetworkBehaviour`):
- `NetworkVariable<int> SlotIndex` (0..3)
- `NetworkVariable<int> Score`
- `NetworkVariable<int> CarriedCount` (0..3)
- `NetworkVariable<bool> IsStunned` & `NetworkVariable<bool> IsInvulnerable`
- `event System.Action OnItemPicked;`
- `event System.Action OnDashTriggered;`
- `event System.Action OnPlayerStunned;`
- `event System.Action<int> OnScoreDeposited;` (parameter: jumlah poin yang didapat)

---

## 5. Spesifikasi UI (Unity UI Canvas + TextMeshPro)
`StashUIManager.cs` menggantikan `LabNetworkMenu.cs` dan `GameInfoPanelLab.cs` dengan 3 panel utama:
1. **ConnectionPanel (`!IsListening`):**
   - **Mode LAN:** Tombol `Mulai Host (LAN)` (otomatis mendeteksi & menampilkan IP lokal PC Host di Lobby), `TMP_InputField` IP Address (default `127.0.0.1`), dan tombol `Gabung sebagai Client (LAN)` yang mengatur `UnityTransport.ConnectionData.Address` sebelum `StartClient()`.
   - **Mode Online:** Status `OnlineSessionLab`, tombol `Buat Room Online (Host)`, `TMP_InputField` Join Code (6 karakter huruf kapital), dan tombol `Gabung Room Online`.
   - Teks notifikasi error/disconnect (`DisconnectReason`).
2. **LobbyPanel (`GameState.Waiting`):** Menampilkan IP Lokal (jika LAN Host) atau Join Code + tombol Copy (jika Online Host), daftar 4 slot pemain, tombol `Mulai Pertandingan` (khusus Host, aktif jika pemain $\ge 2$), dan tombol `Keluar`.
3. **GameplayHUD (`GameState.Running`) & ResultPanel (`GameState.Finished`):** Timer besar, daftar skor pemain berwarna, indikator tas (`0/3`), bar cooldown Dash, serta papan peringkat akhir + tombol `Main Lagi` (khusus Host).