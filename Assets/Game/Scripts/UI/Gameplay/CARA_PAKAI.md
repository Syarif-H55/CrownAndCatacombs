# Gameplay UI – The Crown & Catacombs

Paket ini berisi UI gameplay sesuai sketsa: HUD (potret, nama, HP), tombol samping, hotbar kartu 1/2/3/Q, serta panel **Character Stats**, **Skills**, dan **Inventory**.
Gayanya sama dengan main menu (pixel art batu, font UnifrakturCook untuk judul).

Semua UI dibuat otomatis lewat menu **Tools > Gameplay UI**, jadi kamu tidak perlu menyusun UI satu per satu.

---

## A. Pasang ke project (sekali saja)

### 1. Pindah ke branch kamu
Tutup Unity dulu, lalu jalankan perintah ini di Terminal:

```bash
cd ~/Documents/CrownAndCatacombs/CrownAndCatacombs
git stash
git checkout main
git pull
git checkout mutia
git merge main
```

Kalau `git stash` menampilkan "No local changes to save", itu normal. Lanjutkan saja ke perintah berikutnya.

### 2. Salin file dari zip
1. Klik dua kali file zip-nya supaya terekstrak. Hasilnya folder **GameplayUI_Mutia** di folder Downloads.
2. Salin isinya ke project lewat Terminal:

```bash
ditto ~/Downloads/GameplayUI_Mutia/Assets ~/Documents/CrownAndCatacombs/CrownAndCatacombs/Assets
```

> ⚠️ **Jangan drag folder `Game` di Finder ke folder `Game` project.** Finder akan **mengganti seluruh folder**, sehingga pekerjaan teman-teman ikut hilang. Perintah `ditto` di atas hanya **menambahkan** file baru.

### 3. Buka project di Unity
Tunggu Unity selesai memproses file baru. Lalu buka **Window > General > Console**. Pastikan tidak ada error merah.

---

## B. Coba di scene tes kamu sendiri

Pakai scene sendiri supaya tidak bentrok dengan scene Stage milik teman.

1. Buka **File > New Scene**, pilih **Basic 2D (URP)** atau **Empty**.
2. Pilih **File > Save As**, lalu simpan sebagai `Assets/Game/Scenes/Test_UI_Mutia.unity`.
3. Klik menu **Tools > Gameplay UI > Build Gameplay UI (HUD + Panels)**.
4. Tekan **Play**, lalu coba tombol-tombol ini:

| Tombol | Fungsi |
|---|---|
| **C** | Buka/tutup Character Stats |
| **I** | Buka/tutup Inventory |
| **K** | Buka/tutup Skills |
| **Esc** | Tutup panel yang sedang terbuka |
| **1, 2, 3, Q** | Pakai kartu di hotbar (ada animasi cooldown) |
| Klik tombol bulat kanan | Sama dengan C / I / K |

Yang bisa dicoba di dalam panel:
- **Data awal game**: Level 1, HP 100/100, semua stat 5, belum ada poin. Isi tas: Iron Sword, kartu Fire Burst, dan 2 Health Potion. Gold 0.
- **Character Stats**: poin didapat saat naik level (3 poin per level). Untuk mencobanya, pilih objek Player atau **PlayerData (UI Demo)** di Hierarchy saat Play, lalu klik kanan komponen **CharacterStats** dan pilih **Debug: Tambah 100 XP**. Setelah itu bagi poinnya dengan **+**, lalu klik **Apply**. Ada juga **Debug: Kena damage 20** untuk mencoba bar HP.
- **Inventory**: ganti tab **All / Weapons / Cards / Items**. Klik **Health Potion**, lalu **Use**, dan HP akan bertambah 30. Kalau HP masih penuh, coba **Debug: Kena damage 20** dulu.
- **Skills**: buka tab **Active Cards**. Klik kartu untuk melepas atau memasangnya ke slot 1/2/3/Q. Di awal game baru ada 1 kartu; kartu lain didapat dari musuh lewat `AddCard`.

Menu Build ini juga menghasilkan:
- Prefab **`Assets/Game/Prefabs/UI/Resources/GameplayUI.prefab`**.
- Data contoh di **`Assets/Game/Data/UI_Demo`** (item dan skill).
- Objek **PlayerData (UI Demo)** di scene tes, berisi data pemain contoh.

### 5. Kirim ke GitHub
Tutup Unity, lalu jalankan:

```bash
git add .
git commit -m "Tambah Gameplay UI: HUD, stats, skills, inventory"
git push
```

Setelah itu buka GitHub dan klik **Compare & pull request** supaya teman kamu bisa mengecek dan melakukan merge.

---

## C. Stage 1, 2, 3: otomatis

Kamu **tidak perlu mengedit scene Stage milik teman**. Saat game berjalan, UI ini otomatis muncul di setiap scene yang punya **StageController** (Stage 1, Stage 2, dan Stage 3 nanti):
- Prefab diambil dari `Assets/Game/Prefabs/UI/Resources/GameplayUI.prefab`.
- Objek bertag **Player** otomatis mendapat **CharacterStats**, **Inventory**, dan **SkillBook** beserta isi awalnya. Isi awal itu diatur di komponen **UIPanelManager** di dalam prefab, bagian *Default Starting Items / Default Basic Skills / Default Cards*.

Cara mencobanya: buka scene **MainMenu**, tekan Play, lalu klik **New Game**. Bisa juga langsung buka scene **Stage1** dan tekan Play.

Kalau suatu saat tim ingin memasang UI secara manual di sebuah scene, cukup drag prefab-nya ke scene itu. Fitur otomatis akan melewati scene yang sudah punya UI.

## D. Nanti mau menambah sesuatu? Begini caranya

### Item baru (potion, senjata, kunci, kartu)
1. Di jendela Project, klik kanan **`Assets/Game/Data`**, lalu pilih **Create > Crown & Catacombs > Item Data**.
2. Isi **Display Name**, **Description**, **Icon** (sprite), **Category**, dan **Heal Amount** (khusus potion).
3. Supaya item sudah ada dari awal: pilih Player, lalu di komponen **Inventory** tambahkan item itu di **Starting Items**.
   Supaya item didapat saat main (misalnya dari chest), panggil kode ini di script chest:
   ```csharp
   player.GetComponent<CrownCatacombs.Gameplay.Inventory>().AddItem(itemData, 1);
   ```

### Kartu / skill baru
1. Pilih **Create > Crown & Catacombs > Skill Data**, lalu atur **Kind = Card**, **Icon**, dan **Cooldown**.
2. Masukkan kartunya ke **SkillBook > Owned Cards** di Player, atau panggil dari kode:
   ```csharp
   player.GetComponent<CrownCatacombs.Gameplay.SkillBook>().AddCard(kartuBaru);
   ```
3. **Efek kartunya** (api, petir, heal) dibuat oleh yang memegang sistem kartu. Mereka cukup mendengarkan event ini:
   ```csharp
   skillBook.OnCardUsed += (slot, kartu) => { /* jalankan efek kartu */ };
   ```

### HP, XP, level (untuk teman yang membuat musuh / player)
```csharp
var stats = player.GetComponent<CrownCatacombs.Gameplay.CharacterStats>();
stats.TakeDamage(10);   // player kena serang -> bar HP berkurang
stats.Heal(20);         // sembuh
stats.AddXP(50);        // musuh kalah -> XP naik, otomatis naik level dan dapat 5 poin
stats.OnDied += () => { /* game over */ };
```
Nilai stat yang bisa dipakai untuk menghitung damage dan kecepatan: `stats.strength`, `stats.agility`, `stats.defense`, `stats.vitality`.

### Supaya player tidak menyerang saat panel terbuka
Tambahkan baris ini di awal Update script serangan player:
```csharp
if (CrownCatacombs.UI.UIPanelManager.IsAnyPanelOpen) return;
```

### Menghubungkan Esc ke pause menu (kalau nanti ada)
Pilih objek **GameplayUI**, lalu di komponen **UIPanelManager** isi event **On Escape Without Panel** dengan fungsi untuk membuka pause menu.

### Mengganti tampilan
- **Posisi, ukuran, warna**: klik dua kali `Prefabs/UI/Resources/GameplayUI.prefab`, lalu edit seperti biasa dan simpan. Panel disembunyikan di mode edit; untuk melihatnya, ubah **Alpha** di komponen **CanvasGroup** panel itu menjadi 1, lalu kembalikan ke 0 setelah selesai.
  Catatan: kalau menu **Build** dijalankan lagi, prefab akan dibuat ulang dan editan manual hilang.
- **Ikon**: ganti PNG di `Assets/Game/Art/UI/Gameplay` (pakai nama file yang sama, ukuran 16x16 px).
- **Tombol keyboard**: komponen **UIPanelManager** (C/I/K/Esc) dan **HotbarUI** (1/2/3/Q).
- **Game tidak berhenti saat panel terbuka**: matikan **Pause While Open** di UIPanelManager.

---

## E. Isi paket

```
Assets/Game/
├── Art/UI/Gameplay/            ikon dan bingkai pixel art (gp_*.png, icon_*.png)
├── Scripts/Editor/
│   └── GameplayUIBuilder.cs    menu Tools > Gameplay UI
└── Scripts/UI/Gameplay/
    ├── Data/                   data pemain (boleh dipakai script teman)
    │   ├── CharacterStats.cs   level, XP, HP, 4 stat
    │   ├── Inventory.cs        isi tas + gold
    │   ├── ItemData.cs         data item (ScriptableObject)
    │   ├── SkillBook.cs        skill + 4 slot kartu
    │   └── SkillData.cs        data skill/kartu (ScriptableObject)
    ├── UIPanelManager.cs       buka/tutup panel, tombol keyboard, pause, data awal Player
    ├── GameplayUIAutoSpawner.cs  memunculkan UI otomatis di scene Stage
    ├── HUDController.cs        HP kiri atas + tombol samping
    ├── HotbarUI.cs             hotbar 1/2/3/Q
    ├── CharacterStatsPanel.cs
    ├── SkillsPanel.cs
    ├── InventoryPanel.cs
    ├── UIPanel.cs, UISlot.cs, UIBar.cs, UIInput.cs   (komponen dasar)
```

Semua script memakai namespace `CrownCatacombs.UI` dan `CrownCatacombs.Gameplay`, jadi tidak akan bentrok dengan nama script teman.

## F. Kalau ada error

Paket ini belum bisa diuji langsung di Unity dari sini. Kalau di Console muncul error merah atau tampilannya berantakan, screenshot saja Console atau tab Game-nya, lalu kirim untuk diperbaiki.
