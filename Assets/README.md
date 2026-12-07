# Stage 1 (Ancient Temple) untuk The Crown & Catacombs

Paket ini membangun ruangan stage 1 secara otomatis di Unity (2D URP, isometric) dari satu file data.
Semua tampilan masih berupa placeholder berwarna (blockout), bukan art akhir.

## Cara pakai

1. Buat atau buka proyek Unity dengan template **2D (URP)**. Pastikan paket *2D Tilemap Editor* terpasang (ada di template 2D).
2. Salin folder `Assets/Dungeon` dari zip ini ke folder `Assets` proyekmu.
3. Buka scene kosong, lalu pilih menu **Tools > Dungeon > Build Stage 1 (Ancient Temple)**.
4. Muncul objek `Stage1_AncientTemple` di Hierarchy beserta kamera yang sudah diatur. Tekan Play untuk mencoba alurnya.
5. Tambahkan pemain milik tim: beri tag **Player**, Rigidbody2D (Gravity Scale 0), dan collider. Seret ke field **Player** di `StageController` supaya dipindahkan ke titik spawn.

Menjalankan menu itu lagi akan membangun ulang stage dari awal (objek lama diganti).

## Alur yang sudah jalan

- Chest diacak: dari 6 kandidat (A–F), yang aktif sebanyak `Chests Active` (default 1).
- Setelah 1 detik, pintu masuk terkunci dan 5–8 musuh muncul di titik spawn acak (dari 9 titik).
- Semua musuh kalah: kunci muncul di posisi musuh terakhir. Ambil kunci, pintu keluar (lengkung kanan atas) terbuka.
- Pemain melewati pintu keluar: event `On Exit Reached` dipanggil (sambungkan ke pemuat stage 2).
- Saat pemain mati, panggil `StageController.RestartStage()`: chest dan musuh diacak ulang.

Musuh dianggap kalah jika objeknya dihancurkan (Destroy) atau dinonaktifkan. Jika musuh tim memakai cara lain, panggil `Destroy`/`SetActive(false)` saat mati.
Tanpa prefab musuh, yang muncul adalah lingkaran merah. Untuk menguji: klik kanan komponen `StageController` > **Debug: kalahkan semua musuh**.

## Yang bisa diubah tanpa menyentuh kode

- Jumlah chest, jumlah musuh, posisi titik: edit `Assets/Dungeon/Stage1/Stage1Layout.json`, lalu jalankan menu build lagi.
- Prefab musuh, chest, kunci: isi di `StageController` (kolom *Prefab tim*). Kosong = placeholder.
- `Seed`: isi angka selain 0 agar pengacakan selalu sama saat testing.

## Sistem koordinat di JSON

Sama dengan denah isometric yang disetujui: `c` ke arah kanan-bawah, `r` ke arah kiri-bawah, petak (0,0) di sudut paling atas.
Dinding barat laut ada di sisi kiri-atas, dinding timur laut di kanan-atas.

## Hal yang perlu dicek di Unity (belum bisa diuji dari sini)

- **Urutan gambar isometric**: kamera sudah diatur ke *Custom Axis (0,1,0)*. Jika karakter muncul di belakang dinding atau pilar yang seharusnya di belakangnya, cek juga *2D Renderer Data* di URP dan pastikan *Transparency Sort Mode* = Custom Axis dengan Axis 0, 1, 0.
- **Cahaya obor**: memakai Light2D milik URP. Jika objek tampak terang rata atau tanpa cahaya, pastikan material sprite memakai *Sprite-Lit-Default*.
- **Panggung kiri** (dengan patung) saat ini tidak bisa dinaiki, hanya dekorasi bertabrakan. Mengubahnya menjadi lantai yang bisa dilewati membutuhkan keputusan desain dulu.

## Isi paket

- `Editor/DungeonStageBuilder.cs`: pembangun stage (menu Tools > Dungeon).
- `Runtime/StageController.cs`: alur stage dan pengacakan.
- `Runtime/RoomDoor.cs`, `Runtime/KeyPickup.cs`, `Runtime/StagePoint.cs`: pintu, kunci, penanda titik.
- `Stage1/Stage1Layout.json`: data layout stage 1.

## Art pixel (Assets/Dungeon/Art/Stage1)
- Builder otomatis memakai PNG di folder ini; file yang tidak ada diganti placeholder.
- Variasi lantai (floor_a..e) dan dinding retak (wall_broken) dipilih acak tetap per petak; puing/guci (urn_*, rubble_*) acak per dekor.
- Lingkaran ritual memakai 16 petak ritual_{i}_{j} (blok 4x4).
- Pintu keluar memakai door_exit_L/R_closed dan _open (sprite diganti saat kunci dipakai); gerbang masuk memakai gate_low.
- Setelah menyalin folder: jalankan Tools > Dungeon > Build Stage 1 lagi.

## Map 28x28
- Stage1Layout.json sekarang 28x28 (layout lama 14x14 disimpan sebagai Stage1Layout_14x14_lama.json.txt).
- "ritual.size": 8 membuat blok ritual persegi 8x8 (art ritual_{i}_{j}, i dan j 0..7).
- CameraFollow dipasang otomatis ke Main Camera; kamera mengikuti objek bertag Player.
