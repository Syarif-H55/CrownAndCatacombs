Assets/
├── _Game/                     ← semua milik kelompok kalian (garis bawah supaya selalu di paling atas)
│   ├── Scenes/
│   │   ├── MainMenu.unity
│   │   ├── Stage1_AncientTemple.unity
│   │   ├── Stage2_ShadowFortress.unity
│   │   └── Stage3_Catacombs.unity
│   ├── Scripts/
│   │   ├── Core/              ← GameManager, pindah scene, save, audio manager
│   │   ├── Player/            ← gerak, HP, serangan
│   │   ├── Enemies/           ← AI, spawn, boss Demon King
│   │   ├── Cards/             ← sistem kartu dan efeknya
│   │   ├── Items/             ← potion, chest, drop item
│   │   └── UI/                ← main menu, HUD, pause, game over
│   ├── Prefabs/
│   │   ├── Player/
│   │   ├── Enemies/
│   │   ├── Items/
│   │   └── UI/
│   ├── Art/
│   │   ├── Characters/        ← Alaric, Elanor
│   │   ├── Enemies/           ← monster, Demon King
│   │   ├── Items/             ← kartu, potion, kunci
│   │   ├── UI/                ← logo, tombol, ikon, latar menu
│   │   └── VFX/
│   ├── Animations/            ← Animator Controller + clip, per karakter
│   ├── Audio/
│   │   ├── Music/
│   │   └── SFX/
│   ├── Fonts/
│   ├── Data/                  ← ScriptableObject: data kartu, stat musuh, isi chest
│   └── Materials/
├── Dungeon/                   ← modul builder map (yang sudah ada), biarkan di sini
│   ├── Editor/  Runtime/
│   ├── Stage1/  Stage2/  Stage3/   ← layout JSON per stage
│   ├── Art/Stage1/  Art/Stage2/ ...
│   └── Generated/             ← hasil builder, jangan diedit manual
├── Settings/                  ← aset URP dan 2D Renderer
└── (paket pihak ketiga, misalnya TextMesh Pro, biarkan di root)
