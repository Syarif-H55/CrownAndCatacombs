using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using CrownCatacombs.Stage;

namespace CrownCatacombs.EditorTools
{
    // Membangun stage 3 (Crystal Sanctum) dari Stage3Layout.json: arena boss di atas bukit batu-kristal,
    // dengan sub ruangan kecil di luar tepi SW. Sprite boss dan putri TIDAK dibuat di sini (dikerjakan terpisah oleh tim):
    // taruh boss_crystal_golem.png / princess.png di Art/Stage3, atau ganti prefab/sprite-nya langsung.
    // Sistem koordinat sama dengan stage 1 dan 2:
    //   c = ke arah tenggara (kanan-bawah), r = ke arah barat daya (kiri-bawah).
    //   Dinding NW di c = -1, NE di r = -1, tepi jurang SW di r = N, tepi jurang SE di c = N.
    // Builder ini berdiri sendiri: tidak mengubah builder stage 1/2, tidak menyentuh root stage lain,
    // dan semua hasil generate disimpan di Assets/Dungeon/Generated/Stage3.
    // DTO bersama (CellDto, PillarDto, ChestDto, TorchDto, PropDto, DaisDto, RitualDto, DoorDto) dipakai ulang dari DungeonStageBuilder.cs.
    public static class DungeonStage3Builder
    {
        // ---------- Struktur data JSON tambahan stage 3 ----------
        [Serializable] public class Stage3WallMountDto { public string wall; public float pos; }
        [Serializable] public class Stage3GapDto { public string wall; public int from; public int to; }
        [Serializable] public class Stage3StairsDto { public int from; public int to; }
        [Serializable] public class Stage3BossDto { public float cx; public float cy; public int hp; public float awakenRadius; public bool awakenOnStart; }
        [Serializable] public class Stage3CageDto { public int c; public int r; public float openRadius; }
        [Serializable] public class Stage3SubRoomDto { public int c0; public int c1; public int r0; public int r1; public int bridgeFrom; public int bridgeTo; }
        // Ornamen kristal di tepi dinding. wall = NW/NE/SW/SE, pos = posisi sepanjang dinding,
        // line = garis dinding (0 = bawaan: NW/NE -0.5, SW/SE N+0.5), kind = spire / small / cluster.
        [Serializable] public class Stage3OrnamentDto { public string wall; public float pos; public float line; public string kind; }

        [Serializable]
        public class Stage3LayoutDto
        {
            // Field yang sama dengan LayoutDto (stage 1)
            public int gridSize;
            public int minEnemies;
            public int maxEnemies;
            public int chestsActive;
            public DaisDto dais;                 // dais bertangga di dinding NE (rata, satu tingkat)
            public RitualDto ritual;             // lingkaran sihir tempat boss muncul
            public PillarDto[] pillars;
            public CellDto[] decor;              // puing batu (padat)
            public int[] alcoveRows;
            public int[] gateRows;
            public DoorDto exitDoor;             // boleh null: stage terakhir tidak punya pintu keluar
            public DoorDto entrance;
            public CellDto playerSpawn;
            public CellDto[] enemySpawns;        // dikosongkan: satu-satunya musuh adalah boss (lihat field boss)
            public ChestDto[] chestSpots;
            public TorchDto[] torches;

            // Tambahan stage 3
            public PropDto[] props;              // coffin (peti batu 2 petak), crystal (gugusan kristal), dll.
            public Stage3WallMountDto[] windows; // jendela gotik di dinding NW / NE
            public Stage3GapDto[] cliffGaps;     // celah reruntuhan di dinding rendah tepi jurang (SW / SE)
            public Stage3StairsDto daisStairs;   // anak tangga di depan dais (r = dais.r1 + 1)
            public Stage3BossDto boss;
            public Stage3CageDto cage;
            public Stage3SubRoomDto subRoom;     // sub ruangan kecil di luar tepi SW, dimasuki lewat jembatan reruntuhan
            public Stage3OrnamentDto[] wallCrystals;
        }

        const string LayoutPath = "Assets/Dungeon/Stage3/Stage3Layout.json";
        const string GenDir = "Assets/Dungeon/Generated/Stage3";
        const string ArtDir = "Assets/Dungeon/Art/Stage3";
        const string ArtFallbackDir = "Assets/Dungeon/Art/Stage1";
        const string RootName = "Stage3_CrystalSanctum";
        static readonly string[] OtherRoots = { "Stage1_AncientTemple", "Stage2_ShadowFortress" };
        const int PxW = 64;                      // PPU = 64: tile lantai 64x32 px
        const int WallHeightPx = 48;             // tinggi dinding stage 3 (px)
        // false = dinding memakai art Art/Stage3 atau placeholder bata 48 px (bukan art dinding tinggi stage 1).
        const bool UseStage1WallArt = false;
        // false = kamera diam memperlihatkan seluruh arena (sesuai GDD: kamera tetap per ruangan).
        const bool UseCameraFollow = false;

        // Palet "ungu gelap" (dipilih tim): batu ungu gelap, kristal ungu menyala, sangkar emas sebagai titik fokus.
        const float GlobalIntensity = 0.30f;
        static readonly Color GlobalColor = new Color(0.40f, 0.31f, 0.78f);
        static readonly Color TorchColor = new Color(0.62f, 0.50f, 1f);
        static readonly Color TorchSpriteTint = new Color(0.82f, 0.72f, 1f);
        static readonly Color RitualColor = new Color(0.62f, 0.34f, 1f);
        static readonly Color CrystalColor = new Color(0.58f, 0.40f, 1f);
        static readonly Color CageColor = new Color(1f, 0.86f, 0.55f);
        static readonly Color CameraBg = new Color(0.024f, 0.016f, 0.047f);
        // Art lantai/dais dari Art/Stage1 berwarna batu kuil; diwarnai ungu lewat warna Tilemap supaya senada.
        static readonly Color FloorTint = new Color(0.74f, 0.66f, 0.96f);
        static readonly Color SolidTint = new Color(0.86f, 0.80f, 1f);

        static int N;

        // Placeholder & sprite hasil generate
        static Sprite sFloorA, sFloorB, sRitual, sRitualRing, sWallTall, sWallLow, sWallGate;
        static Sprite sDais, sStep, sDecor, sProp, sCoffin;
        static Sprite sDoorExit, sEnemy, sChest, sKey, sTorch;
        static Sprite sBoss, sPrincess;          // opsional: hanya dari Art/Stage3 (karakter dibuat terpisah oleh tim)
        static Sprite sCageClosed, sCageOpen, sWindow, sCrystal, sCrystalSpire, sCrystalSmall, sPortal, sShard, sSparkle;
        static Sprite[] sCliffColumns;          // tebing batu memanjang ke bawah (prosedural)
        static Sprite[] sPeaks;                  // puncak batu-kristal isometrik di bawah stage
        const float PeakScale = 1.45f;
        const int ColumnH = 640;                 // tinggi sprite tebing (px) = 10 unit, cukup sampai bawah layar
        const float CameraAspect = 16f / 9f;
        static Material litMat, unlitMat;

        // Art (null = placeholder)
        static bool artTorchLoaded;
        static int ritualN = 8;
        static Sprite[] artFloors, artDecor;
        static Sprite[,] artRitual;
        static Sprite artDoorClosedL, artDoorClosedR, artDoorOpenL, artDoorOpenR;
        static readonly Dictionary<string, Sprite> propSprites = new Dictionary<string, Sprite>();
        static readonly List<string> artFromStage1 = new List<string>();
        static readonly float[] FloorWeights = { 0.38f, 0.32f, 0.14f, 0.10f, 0.06f };

        const int CoffinW = 96, CoffinH = 80, CoffinFloorY = 26;

        // ---------- Konversi koordinat ----------

        static Vector3Int ToCell(int c, int r) { return new Vector3Int(N - 1 - r, N - 1 - c, 0); }

        static Vector3 FloorToWorld(float c, float r)
        {
            float xf = N - r;
            float yf = N - c;
            return new Vector3((xf - yf) * 0.5f, (xf + yf) * 0.25f, 0f);
        }

        static Vector3 CellCenter(int c, int r) { return FloorToWorld(c + 0.5f, r + 0.5f); }

        static T[] Arr<T>(T[] a) { return a ?? new T[0]; }

        // Petak lantai di luar grid utama (sub ruangan + jembatan) juga dihitung "di dalam" untuk penempatan objek.
        static readonly HashSet<Vector2Int> extraCells = new HashSet<Vector2Int>();
        static bool InGrid(int c, int r) { return (c >= 0 && c < N && r >= 0 && r < N) || extraCells.Contains(new Vector2Int(c, r)); }

        // JsonUtility mengubah null menjadi objek kosong (semua 0), jadi keberadaan data dicek dari isinya.
        static bool HasDais(DaisDto d) { return d != null && d.c1 > d.c0 && d.r1 >= d.r0 && (d.c1 > 0 || d.r1 > 0); }
        static bool HasDoor(DoorDto d) { return d != null && !string.IsNullOrEmpty(d.wall) && d.to >= d.from; }
        static bool HasRitual(RitualDto rt) { return rt != null && (rt.size > 0 || rt.radius > 0f); }

        // ---------- Menu ----------

        [MenuItem("Tools/Dungeon/Build Stage 3 (Crystal Sanctum)")]
        public static void BuildStage3()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (json == null) { Debug.LogError("File layout tidak ditemukan: " + LayoutPath); return; }
            Stage3LayoutDto layout;
            try { layout = JsonUtility.FromJson<Stage3LayoutDto>(json.text); }
            catch (Exception ex) { Debug.LogError("Stage3Layout.json tidak bisa dibaca: " + ex.Message); return; }
            if (layout == null || layout.gridSize <= 0 || !HasDoor(layout.entrance) || layout.playerSpawn == null || layout.boss == null || layout.cage == null)
            {
                Debug.LogError("Stage3Layout.json tidak lengkap (gridSize, entrance, playerSpawn, boss, dan cage wajib diisi).");
                return;
            }
            N = layout.gridSize;

            foreach (var other in OtherRoots)
                if (GameObject.Find(other) != null)
                    Debug.LogWarning("Scene ini juga berisi '" + other + "'. Objek itu tidak disentuh, tapi sebaiknya Stage 3 dibangun di scene Stage3 sendiri.");

            Directory.CreateDirectory(GenDir);
            AssetDatabase.Refresh();

            litMat = FindMaterial("Sprite-Lit-Default");
            unlitMat = FindMaterial("Sprite-Unlit-Default");
            if (litMat == null)
                Debug.LogWarning("Material Sprite-Lit-Default tidak ditemukan. URP kemungkinan belum terpasang, jadi cahaya 2D tidak akan bekerja.");
            if (unlitMat == null) unlitMat = litMat;

            GenerateSprites();
            ritualN = (layout.ritual != null && layout.ritual.size > 0) ? layout.ritual.size : 8;
            LoadArt(HasRitual(layout.ritual));
            LoadSpecialArt();

            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(RootName);

            var gridGO = new GameObject("Grid");
            gridGO.transform.SetParent(root.transform, false);
            var grid = gridGO.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);

            var floor = MakeTilemap(gridGO.transform, "Floor", -1, false, false);
            var solid = MakeTilemap(gridGO.transform, "Solid (walls, props)", 1, true, true);
            floor.color = FloorTint;
            solid.color = SolidTint;

            var tFloorA = MakeTile("FloorA", sFloorA, false);
            var tFloorB = MakeTile("FloorB", sFloorB, false);
            var tRitual = MakeTile("Ritual", sRitual, false);
            var tRitualRing = MakeTile("RitualRing", sRitualRing, false);
            var tWallTall = MakeTile("WallTall", sWallTall, true);
            var tWallLow = MakeTile("WallLow", sWallLow, true);
            var tDecor = MakeTile("Decor", sDecor, true);
            var tFloorVar = new Tile[artFloors.Length];
            for (int i = 0; i < artFloors.Length; i++) tFloorVar[i] = MakeTile("FloorVar" + i, artFloors[i], false);
            var tDecorVar = new Tile[artDecor.Length];
            for (int i = 0; i < artDecor.Length; i++) tDecorVar[i] = MakeTile("DecorVar" + i, artDecor[i], true);

            // Petak yang bisa dipijak (untuk collider batas) dan jejak lantai+dinding (untuk bukit di bawah stage).
            var walk = new HashSet<Vector2Int>();
            var footprint = new HashSet<Vector2Int>();
            var doorCells = new HashSet<Vector2Int>();

            // ---------- Lantai + lingkaran ritual ----------
            bool hasRitual = HasRitual(layout.ritual);
            var ritualMin = hasRitual ? RitualMin(layout.ritual) : Vector2Int.zero;
            for (int c = 0; c < N; c++)
            {
                for (int r = 0; r < N; r++)
                {
                    TileBase t = PickFloor(c, r, tFloorA, tFloorB, tFloorVar);
                    if (hasRitual)
                    {
                        float dx = (c + 0.5f) - layout.ritual.cx, dy = (r + 0.5f) - layout.ritual.cy;
                        if (artRitual != null && layout.ritual.size > 0)
                        {
                            if (InRitualSquare(layout.ritual, dx, dy)) t = RitualTile(c, r, ritualMin, tRitual);
                        }
                        else
                        {
                            // Placeholder: lingkaran gelap dengan cincin terang.
                            float d = Mathf.Sqrt(dx * dx + dy * dy);
                            float rad = layout.ritual.radius > 0f ? layout.ritual.radius : layout.ritual.size * 0.5f;
                            if (d <= rad) t = d >= rad - 0.9f ? tRitualRing : tRitual;
                        }
                    }
                    floor.SetTile(ToCell(c, r), t);
                    walk.Add(new Vector2Int(c, r));
                    footprint.Add(new Vector2Int(c, r));
                }
            }

            // ---------- Sub ruangan + jembatan ----------
            var sub = layout.subRoom;
            bool hasSub = HasSubRoom(sub);
            extraCells.Clear();
            if (hasSub)
            {
                for (int c = sub.c0; c <= sub.c1; c++)
                    for (int r = sub.r0; r <= sub.r1; r++)
                    {
                        floor.SetTile(ToCell(c, r), PickFloor(c, r, tFloorA, tFloorB, tFloorVar));
                        walk.Add(new Vector2Int(c, r));
                        footprint.Add(new Vector2Int(c, r));
                        extraCells.Add(new Vector2Int(c, r));
                    }
                for (int c = sub.bridgeFrom; c <= sub.bridgeTo; c++)
                {
                    floor.SetTile(ToCell(c, N), PickFloor(c, N, tFloorA, tFloorB, tFloorVar));
                    extraCells.Add(new Vector2Int(c, N));
                    walk.Add(new Vector2Int(c, N));
                    footprint.Add(new Vector2Int(c, N));
                }
            }

            // ---------- Dinding ----------
            var gaps = Arr(layout.cliffGaps);
            // Belakang (tinggi): NW di c = -1, NE di r = -1.
            for (int r = -1; r < N; r++)
            {
                if (IsDoorAt(layout.entrance, "NW", r) || IsDoorAt(layout.exitDoor, "NW", r)) { doorCells.Add(new Vector2Int(-1, r)); continue; }
                PlaceWall(solid, footprint, -1, r, tWallTall);
            }
            for (int c = 0; c < N; c++)
            {
                if (IsDoorAt(layout.entrance, "NE", c) || IsDoorAt(layout.exitDoor, "NE", c)) { doorCells.Add(new Vector2Int(c, -1)); continue; }
                PlaceWall(solid, footprint, c, -1, tWallTall);
            }
            // Depan (rendah, tepi jurang): SW di r = N, SE di c = N, dengan celah reruntuhan.
            for (int c = -1; c <= N; c++)
            {
                if (IsDoorAt(layout.entrance, "SW", c) || IsDoorAt(layout.exitDoor, "SW", c)) { doorCells.Add(new Vector2Int(c, N)); continue; }
                if (hasSub && c >= sub.bridgeFrom && c <= sub.bridgeTo) continue;     // jembatan ke sub ruangan
                if (IsGap(gaps, "SW", c)) continue;
                PlaceWall(solid, footprint, c, N, tWallLow);
            }
            for (int r = -1; r < N; r++)
            {
                if (IsDoorAt(layout.entrance, "SE", r) || IsDoorAt(layout.exitDoor, "SE", r)) { doorCells.Add(new Vector2Int(N, r)); continue; }
                if (IsGap(gaps, "SE", r)) continue;
                PlaceWall(solid, footprint, N, r, tWallLow);
            }
            if (hasSub)
            {
                // Dinding sub ruangan: bata tinggi di sisi NW (c = -1), dinding rendah tepi jurang di depan (SW dan SE).
                for (int r = sub.r0; r <= sub.r1; r++) PlaceWall(solid, footprint, sub.c0 - 1, r, tWallTall);
                for (int c = sub.c0 - 1; c <= sub.c1 + 1; c++) PlaceWall(solid, footprint, c, sub.r1 + 1, tWallLow);
                for (int r = sub.r0; r <= sub.r1; r++) PlaceWall(solid, footprint, sub.c1 + 1, r, tWallLow);
            }
            Vector3 camCenter; float camSize, minX, maxX;
            ComputeCamera(footprint, out camCenter, out camSize, out minX, out maxX);
            BuildHill(root.transform, footprint, camCenter.y - camSize, minX, maxX);
            BuildBounds(root.transform, walk, doorCells);

            var occupied = new Dictionary<Vector2Int, string>();

            // ---------- Dais bertangga (NE) ----------
            float daisHeight;
            var elevation = BuildDais(root.transform, solid, layout.dais, layout.daisStairs, out daisHeight);

            // ---------- Puing, properti, jendela ----------
            foreach (var p in Arr(layout.pillars))
                if (Claim(occupied, p.c, p.r, "pillar")) solid.SetTile(ToCell(p.c, p.r), tDecor);
            foreach (var d in Arr(layout.decor))
                if (Claim(occupied, d.c, d.r, "rubble")) solid.SetTile(ToCell(d.c, d.r), PickDecor(d.c, d.r, tDecor, tDecorVar));
            BuildFloorProps(root.transform, Arr(layout.props), occupied);
            BuildWindows(root.transform, Arr(layout.windows));
            BuildWallCrystals(root.transform, Arr(layout.wallCrystals));

            // ---------- Sangkar Tuan Putri ----------
            var cage = BuildCage(root.transform, layout.cage, layout.dais, daisHeight, occupied);

            // ---------- Pintu ----------
            var entranceDoor = BuildDoor(root.transform, solid, "EntranceDoor", layout.entrance, false, false, false);
            RoomDoor exitDoor = HasDoor(layout.exitDoor) ? BuildDoor(root.transform, solid, "ExitDoor", layout.exitDoor, true, true, true) : null;

            // ---------- Titik ----------
            var pointsRoot = new GameObject("Points").transform;
            pointsRoot.SetParent(root.transform, false);
            var playerSpawn = MakePoint(pointsRoot, "PlayerSpawn", "P", StagePointKind.PlayerSpawn,
                CellCenter(layout.playerSpawn.c, layout.playerSpawn.r), true);
            var bossSpawn = MakePoint(pointsRoot, "BossSpawn", "BOSS", StagePointKind.EnemySpawn,
                FloorToWorld(layout.boss.cx, layout.boss.cy), true);
            var chestList = new List<Transform>();
            foreach (var ch in Arr(layout.chestSpots))
            {
                WarnIfBlocked(occupied, ch.c, ch.r, "ChestSpot_" + ch.id);
                chestList.Add(MakePoint(pointsRoot, "ChestSpot_" + ch.id, ch.id, StagePointKind.ChestSpot, CellCenter(ch.c, ch.r), ch.fromSketch));
            }
            if (Arr(layout.enemySpawns).Length > 0)
                Debug.LogWarning("Stage 3: enemySpawns diabaikan. Satu-satunya musuh adalah boss di field 'boss'.");

            // ---------- Boss (prefab, di-spawn oleh StageController) ----------
            var bossPrefab = BuildBossPrefab(layout.boss);

            // ---------- Cahaya ----------
            BuildLights(root.transform, Arr(layout.torches), layout.ritual, hasRitual);

            // ---------- Controller ----------
            var ctrlGO = new GameObject("StageController");
            ctrlGO.transform.SetParent(root.transform, false);
            var sc = ctrlGO.AddComponent<StageController>();
            sc.enemySpawns = new[] { bossSpawn };
            sc.chestSpots = chestList.ToArray();
            sc.playerSpawn = playerSpawn;
            sc.entranceDoor = entranceDoor;
            sc.exitDoor = exitDoor;
            sc.elevation = elevation;
            sc.minEnemies = 1;
            sc.maxEnemies = 1;
            sc.chestsActive = layout.chestsActive;
            sc.enemyPrefabs = bossPrefab != null ? new[] { bossPrefab } : new GameObject[0];
            sc.requireKey = true;
            sc.enemyPlaceholder = sEnemy;
            sc.chestPlaceholder = sChest;
            sc.keyPlaceholder = sKey;
            if (sc.onStageCleared == null) sc.onStageCleared = new UnityEvent();
            if (sc.onStageStarted == null) sc.onStageStarted = new UnityEvent();
            UnityEventTools.AddPersistentListener(sc.onStageCleared, cage.NotifyBossDefeated);
            UnityEventTools.AddPersistentListener(sc.onStageStarted, cage.ResetProgress);
            cage.stage = sc;   // setelah putri bebas, stage selesai (StageFlow lanjut ke scene berikut / main menu)
            EditorUtility.SetDirty(sc);
            EditorUtility.SetDirty(cage);

            SetupCamera(camCenter, camSize);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = root;
            if (artFromStage1.Count > 0)
                Debug.Log("Stage 3: " + artFromStage1.Count + " art diambil dari " + ArtFallbackDir + ": " + string.Join(", ", artFromStage1));
            Debug.Log("Stage 3 (Crystal Sanctum) selesai dibangun. Tambahkan pemain (tag Player) dan isi field 'Player' di StageController.");
        }

        // ---------- Petak terisi ----------

        static bool Claim(Dictionary<Vector2Int, string> occ, int c, int r, string what)
        {
            if (!InGrid(c, r)) { Debug.LogWarning("Stage 3: " + what + " di (" + c + "," + r + ") di luar grid, dilewati."); return false; }
            var key = new Vector2Int(c, r);
            string other;
            if (occ.TryGetValue(key, out other)) { Debug.LogWarning("Stage 3: " + what + " di (" + c + "," + r + ") menumpuk dengan " + other + ", dilewati."); return false; }
            occ[key] = what;
            return true;
        }

        static void WarnIfBlocked(Dictionary<Vector2Int, string> occ, int c, int r, string what)
        {
            string other;
            if (occ.TryGetValue(new Vector2Int(c, r), out other))
                Debug.LogWarning("Stage 3: " + what + " di (" + c + "," + r + ") berada di petak " + other + ".");
        }

        static bool IsGap(Stage3GapDto[] gaps, string wall, int idx)
        {
            foreach (var g in gaps) if (g != null && g.wall == wall && idx >= g.from && idx <= g.to) return true;
            return false;
        }

        // ---------- Tilemap & tile ----------

        static Tilemap MakeTilemap(Transform parent, string name, int order, bool individual, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tm = go.AddComponent<Tilemap>();
            var tr = go.AddComponent<TilemapRenderer>();
            tr.sortingOrder = order;
            if (individual) tr.mode = TilemapRenderer.Mode.Individual;
            if (litMat != null) tr.sharedMaterial = litMat;
            if (collider) go.AddComponent<TilemapCollider2D>();
            return tm;
        }

        static Tile MakeTile(string name, Sprite sprite, bool solid)
        {
            var t = ScriptableObject.CreateInstance<Tile>();
            t.sprite = sprite;
            t.colliderType = solid ? Tile.ColliderType.Grid : Tile.ColliderType.None;
            AssetDatabase.CreateAsset(t, GenDir + "/Tile_" + name + ".asset");
            return t;
        }

        static SpriteRenderer AddRenderer(GameObject go, Sprite sprite, int order, bool glow)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            var m = glow ? unlitMat : litMat;
            if (m != null) sr.sharedMaterial = m;
            return sr;
        }

        // ---------- Dinding, bukit, batas ----------

        static bool HasSubRoom(Stage3SubRoomDto d)
        {
            return d != null && d.c1 >= d.c0 && d.r1 >= d.r0 && d.r0 > 0 && d.bridgeTo >= d.bridgeFrom;
        }

        static void PlaceWall(Tilemap solid, HashSet<Vector2Int> footprint, int c, int r, TileBase t)
        {
            solid.SetTile(ToCell(c, r), t);
            footprint.Add(new Vector2Int(c, r));
        }

        // Bukit batu-kristal di bawah stage (hiasan, tanpa collider):
        //  1. Tebing: di bawah setiap petak lantai/dinding yang sisi SW atau SE-nya menghadap jurang dipasang
        //     sprite tebing setinggi 10 unit, jadi badan bukit selalu menyentuh dasar layar.
        //  2. Puncak batu-kristal isometrik (sisi kiri gelap, kanan terang, sama seperti stage) yang mengikuti
        //     garis diagonal tepi stage, dimulai tepat di bawah tepi lantai.
        static void BuildHill(Transform parent, HashSet<Vector2Int> footprint, float camBottom, float minX, float maxX)
        {
            var hillRoot = new GameObject("CrystalHill").transform;
            hillRoot.SetParent(parent, false);
            foreach (var f in footprint)
            {
                bool sw = !footprint.Contains(new Vector2Int(f.x, f.y + 1));
                bool se = !footprint.Contains(new Vector2Int(f.x + 1, f.y));
                if (!sw && !se) continue;

                Vector3 bottom = FloorToWorld(f.x + 1f, f.y + 1f);    // titik paling bawah petak
                uint h = Hash(f.x, f.y, 31);
                var col = new GameObject("Cliff_" + f.x + "_" + f.y);
                col.transform.SetParent(hillRoot, false);
                col.transform.position = bottom;
                AddRenderer(col, sCliffColumns[h % (uint)sCliffColumns.Length], -3, false);

                if (sPeaks != null && sPeaks.Length > 0 && Hash(f.x, f.y, 34) % 2 == 0)
                {
                    uint hp = Hash(f.x, f.y, 35);
                    float drop = -0.05f + (hp % 4) * 0.18f;
                    var pk = new GameObject("Peak_" + f.x + "_" + f.y);
                    pk.transform.SetParent(hillRoot, false);
                    pk.transform.position = bottom + new Vector3(((int)(hp % 5) - 2) * 0.12f, -drop, 0f);
                    pk.transform.localScale = new Vector3(PeakScale, PeakScale, 1f);
                    var psr = AddRenderer(pk, sPeaks[(hp / 4) % (uint)sPeaks.Length], -2, false);
                    psr.flipX = (hp / 7) % 2 == 0;
                }
            }
        }

        // Kamera diam yang memuat seluruh stage (arena + sub ruangan) dan menyisakan bukit sampai dasar layar.
        static void ComputeCamera(HashSet<Vector2Int> footprint, out Vector3 center, out float size, out float minX, out float maxX)
        {
            minX = float.MaxValue; maxX = float.MinValue;
            float maxY = float.MinValue, minY = float.MaxValue;
            foreach (var f in footprint)
            {
                minX = Mathf.Min(minX, FloorToWorld(f.x, f.y + 1).x);
                maxX = Mathf.Max(maxX, FloorToWorld(f.x + 1, f.y).x);
                maxY = Mathf.Max(maxY, FloorToWorld(f.x, f.y).y);
                minY = Mathf.Min(minY, FloorToWorld(f.x + 1, f.y + 1).y);
            }
            float topY = maxY + BlockHeight(sWallTall) + 0.9f;   // dinding + kristal di atasnya
            float bottomY = minY - 1.6f;                         // bukit tetap terlihat di bawah titik terendah
            float width = (maxX - minX) + 0.6f;
            size = Mathf.Max(5f, Mathf.Max((topY - bottomY) * 0.5f, width * 0.5f / CameraAspect));
            center = new Vector3((minX + maxX) * 0.5f, topY - size, 0f);
        }

        // Collider batas di sekeliling semua petak yang bisa dipijak (arena, jembatan, sub ruangan), supaya pemain
        // tidak jatuh lewat celah reruntuhan. Petak pintu dikecualikan (pintu punya collider sendiri).
        static void BuildBounds(Transform parent, HashSet<Vector2Int> walk, HashSet<Vector2Int> doorCells)
        {
            var onR = new Dictionary<int, List<int>>();   // tepi di garis r = kunci, isi = indeks c
            var onC = new Dictionary<int, List<int>>();   // tepi di garis c = kunci, isi = indeks r
            foreach (var w in walk)
            {
                TryEdge(walk, doorCells, onR, new Vector2Int(w.x, w.y - 1), w.y, w.x);
                TryEdge(walk, doorCells, onR, new Vector2Int(w.x, w.y + 1), w.y + 1, w.x);
                TryEdge(walk, doorCells, onC, new Vector2Int(w.x - 1, w.y), w.x, w.y);
                TryEdge(walk, doorCells, onC, new Vector2Int(w.x + 1, w.y), w.x + 1, w.y);
            }

            var go = new GameObject("WalkBounds");
            go.transform.SetParent(parent, false);
            foreach (var kv in onR)
                foreach (var run in Runs(kv.Value))
                    AddEdge(go, FloorToWorld(run.x, kv.Key), FloorToWorld(run.y + 1, kv.Key));
            foreach (var kv in onC)
                foreach (var run in Runs(kv.Value))
                    AddEdge(go, FloorToWorld(kv.Key, run.x), FloorToWorld(kv.Key, run.y + 1));
        }

        static void TryEdge(HashSet<Vector2Int> walk, HashSet<Vector2Int> doors, Dictionary<int, List<int>> map, Vector2Int neighbour, int line, int index)
        {
            if (walk.Contains(neighbour) || doors.Contains(neighbour)) return;
            List<int> list;
            if (!map.TryGetValue(line, out list)) { list = new List<int>(); map[line] = list; }
            list.Add(index);
        }

        // Gabungkan indeks berurutan menjadi rentang (x = awal, y = akhir).
        static List<Vector2Int> Runs(List<int> idx)
        {
            idx.Sort();
            var runs = new List<Vector2Int>();
            int i = 0;
            while (i < idx.Count)
            {
                int a = idx[i], b = a;
                while (i + 1 < idx.Count && idx[i + 1] <= b + 1) { i++; b = Mathf.Max(b, idx[i]); }
                runs.Add(new Vector2Int(a, b));
                i++;
            }
            return runs;
        }

        // ---------- Dais NE ----------

        // Dais rata satu tingkat di depan dinding NE, dengan anak tangga di sisi depan (r = r1 + 1).
        // Sisi kiri, kanan, dan depan (kecuali tangga) diberi EdgeCollider2D supaya pemain hanya naik lewat tangga.
        static ElevationMap BuildDais(Transform stageRoot, Tilemap solid, DaisDto d, Stage3StairsDto stairs, out float height)
        {
            var go = new GameObject(HasDais(d) ? "Dais" : "Elevation (rata)");
            go.transform.SetParent(stageRoot, false);
            var em = go.AddComponent<ElevationMap>();
            em.origin = stageRoot;
            em.gridSize = N;
            em.hiC1 = -1;
            em.midC1 = -1;

            if (!HasDais(d))
            {
                em.c0 = 0; em.c1 = -1; em.r0 = 0; em.r1 = -1;
                em.hiHeight = em.midHeight = em.lowHeight = 0f;
                height = 0f;
                return em;
            }

            var tDais = MakeTile("Dais", sDais, false);
            var tStep = MakeTile("Step", sStep, false);
            for (int c = d.c0; c <= d.c1; c++)
                for (int r = d.r0; r <= d.r1; r++)
                    if (InGrid(c, r)) solid.SetTile(ToCell(c, r), tDais);

            int sFrom = stairs != null && stairs.to >= stairs.from && (stairs.from > 0 || stairs.to > 0) ? stairs.from : (d.c0 + d.c1) / 2;
            int sTo = stairs != null && stairs.to >= stairs.from && (stairs.from > 0 || stairs.to > 0) ? stairs.to : sFrom;
            int sr = d.r1 + 1;
            for (int c = sFrom; c <= sTo; c++)
                if (InGrid(c, sr)) solid.SetTile(ToCell(c, sr), tStep);

            var edges = new GameObject("DaisEdges");
            edges.transform.SetParent(go.transform, false);
            AddEdge(edges, FloorToWorld(d.c0, d.r0), FloorToWorld(d.c0, d.r1 + 1));             // sisi kiri
            AddEdge(edges, FloorToWorld(d.c1 + 1, d.r0), FloorToWorld(d.c1 + 1, d.r1 + 1));     // sisi kanan
            if (sFrom > d.c0) AddEdge(edges, FloorToWorld(d.c0, d.r1 + 1), FloorToWorld(sFrom, d.r1 + 1));
            if (sTo < d.c1) AddEdge(edges, FloorToWorld(sTo + 1, d.r1 + 1), FloorToWorld(d.c1 + 1, d.r1 + 1));

            height = BlockHeight(sDais);
            em.c0 = d.c0; em.c1 = d.c1; em.r0 = d.r0; em.r1 = d.r1;
            em.hiHeight = em.midHeight = em.lowHeight = height;
            return em;
        }

        static void AddEdge(GameObject go, Vector3 a, Vector3 b)
        {
            var e = go.AddComponent<EdgeCollider2D>();
            e.points = new Vector2[] { a, b };
        }

        // ---------- Sangkar ----------

        static PrincessCage BuildCage(Transform stageRoot, Stage3CageDto dto, DaisDto dais, float daisHeight, Dictionary<Vector2Int, string> occ)
        {
            Claim(occ, dto.c, dto.r, "cage");
            var go = new GameObject("PrincessCage");
            go.transform.SetParent(stageRoot, false);
            go.transform.position = CellCenter(dto.c, dto.r);

            // Sorting Group: urutan gambar dihitung dari kaki sangkar di lantai, sama seperti pemain di atas dais.
            var sg = go.AddComponent<SortingGroup>();
            sg.sortingOrder = 2;

            var visual = new GameObject("CageVisual");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localPosition = new Vector3(0f, daisHeight, 0f);
            var cageSr = AddRenderer(visual, sCageClosed, 0, false);

            var princess = new GameObject("PrincessVisual");
            princess.transform.SetParent(go.transform, false);
            princess.transform.localPosition = new Vector3(0f, daisHeight + 0.04f, 0f);
            var psr = AddRenderer(princess, sPrincess, 2, false);   // kosong sampai tim memasang sprite/animasi putri
            psr.spriteSortPoint = SpriteSortPoint.Pivot;
            princess.SetActive(false);

            var glow = new GameObject("CageGlow");
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = new Vector3(0f, daisHeight + 0.6f, 0f);
            AddLight2D(glow, "Point", 0.6f, 1.6f, CageColor);

            var pc = go.AddComponent<PolygonCollider2D>();
            pc.points = DiamondPoints(go.transform.position, dto.c, dto.r, 1, 1);

            // Titik tujuan putri: di lantai, tepat di bawah anak tangga.
            var target = new GameObject("PrincessWalkTarget");
            target.transform.SetParent(stageRoot, false);
            float tr = HasDais(dais) ? dais.r1 + 2.3f : dto.r + 1.8f;
            target.transform.position = FloorToWorld(dto.c + 0.5f, tr);

            var cage = go.AddComponent<PrincessCage>();
            cage.cageRenderer = cageSr;
            cage.closedSprite = sCageClosed;
            cage.openSprite = sCageOpen;
            cage.sparkleSprite = sSparkle;
            cage.glowMaterial = unlitMat;
            cage.princessVisual = princess;
            cage.walkTarget = target.transform;
            cage.openRadius = dto.openRadius > 0f ? dto.openRadius : 1.5f;
            return cage;   // cage.stage diisi setelah StageController dibuat
        }

        // ---------- Boss ----------

        static GameObject BuildBossPrefab(Stage3BossDto dto)
        {
            var go = new GameObject("Boss_CrystalGolem");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.mass = 50f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.bodyType = RigidbodyType2D.Kinematic;
            var col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.42f;
            col.offset = new Vector2(0f, 0.08f);

            // Portal di bawah kaki (unlit supaya menyala di ruangan gelap).
            var portal = new GameObject("Portal");
            portal.transform.SetParent(go.transform, false);
            portal.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            var portalSr = AddRenderer(portal, sPortal, 0, true);

            // Sprite boss di objek anak (ElevationFollower hanya mengangkat objek anak).
            // Karakter boss dibuat terpisah: tanpa boss_crystal_golem.png di Art/Stage3 dipakai penanda bulat merah (placeholder).
            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            var bodySr = AddRenderer(visual, sBoss != null ? sBoss : sEnemy, 1, false);
            if (sBoss == null) visual.transform.localScale = new Vector3(2f, 2f, 1f);

            var glow = new GameObject("Glow");
            glow.transform.SetParent(go.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            var light = AddLight2D(glow, "Point", 1.0f, 2.6f, RitualColor);

            var boss = go.AddComponent<Stage3Boss>();
            boss.maxHp = dto.hp > 0 ? dto.hp : 300;
            boss.awakenRadius = dto.awakenRadius > 0f ? dto.awakenRadius : 2.6f;
            boss.awakenOnStart = dto.awakenOnStart;
            boss.visual = visual.transform;
            boss.bodyRenderer = bodySr;
            boss.portalRenderer = portalSr;
            boss.shardSprite = sShard;
            boss.glowMaterial = unlitMat;
            boss.glowLight = light as Behaviour;

            string path = GenDir + "/Boss_CrystalGolem.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            if (prefab == null) Debug.LogError("Stage 3: gagal menyimpan prefab boss ke " + path);
            return prefab;
        }

        // ---------- Properti lantai & jendela ----------

        static void BuildFloorProps(Transform parent, PropDto[] props, Dictionary<Vector2Int, string> occ)
        {
            if (props.Length == 0) return;
            var propsRoot = new GameObject("Props").transform;
            propsRoot.SetParent(parent, false);

            foreach (var p in props)
            {
                if (p.type == "coffin") { BuildCoffin(propsRoot, p, occ); continue; }
                if (!Claim(occ, p.c, p.r, "prop " + p.type)) continue;

                var go = new GameObject("Prop_" + p.type + "_" + p.c + "_" + p.r);
                go.transform.SetParent(propsRoot, false);
                go.transform.position = CellCenter(p.c, p.r);
                bool crystal = p.type == "crystal";
                var sr = AddRenderer(go, crystal ? sCrystal : PropSprite(p.type), 1, false);
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                if (crystal) sr.flipX = Hash(p.c, p.r, 4) % 2 == 0;

                var pc = go.AddComponent<PolygonCollider2D>();
                var pts = DiamondPoints(go.transform.position, p.c, p.r, 1, 1);
                if (crystal) for (int i = 0; i < pts.Length; i++) pts[i] *= 0.8f;
                pc.points = pts;

                if (crystal)
                {
                    var l = new GameObject("CrystalGlow");
                    l.transform.SetParent(go.transform, false);
                    l.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    AddLight2D(l, "Point", 0.6f, 1.6f, CrystalColor);
                }
            }
        }

        static Sprite PropSprite(string type)
        {
            Sprite s;
            if (!string.IsNullOrEmpty(type) && propSprites.TryGetValue(type, out s) && s != null) return s;
            Debug.LogWarning("Stage 3: sprite prop_" + type + ".png belum ada, memakai placeholder.");
            return sProp;
        }

        // Peti batu memanjang 2 petak. Di dinding NE (r = 0) sejajar sumbu c (sprite dibalik), selain itu sejajar sumbu r.
        static void BuildCoffin(Transform parent, PropDto p, Dictionary<Vector2Int, string> occ)
        {
            bool alongC = p.r == 0 && p.c != 0;
            int c2 = alongC ? p.c + 1 : p.c;
            int r2 = alongC ? p.r : p.r + 1;
            if (!InGrid(c2, r2) || occ.ContainsKey(new Vector2Int(c2, r2)))
            {
                Debug.LogWarning("Stage 3: petak kedua peti di (" + c2 + "," + r2 + ") terisi atau di luar grid, peti dilewati.");
                return;
            }
            if (!Claim(occ, p.c, p.r, "coffin")) return;
            occ[new Vector2Int(c2, r2)] = "coffin";

            var go = new GameObject("Prop_coffin_" + p.c + "_" + p.r);
            go.transform.SetParent(parent, false);
            go.transform.position = alongC ? FloorToWorld(p.c + 1f, p.r + 0.5f) : FloorToWorld(p.c + 0.5f, p.r + 1f);
            var sr = AddRenderer(go, sCoffin, 1, false);
            sr.flipX = alongC;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            var pc = go.AddComponent<PolygonCollider2D>();
            pc.points = alongC
                ? DiamondPoints(go.transform.position, p.c, p.r, 2, 1)
                : DiamondPoints(go.transform.position, p.c, p.r, 1, 2);
        }

        // Jendela gotik kaca patri di permukaan dinding. Sprite digambar miring untuk dinding NW; di dinding NE dibalik.
        static void BuildWindows(Transform parent, Stage3WallMountDto[] windows)
        {
            if (windows.Length == 0) return;
            var root = new GameObject("Windows").transform;
            root.SetParent(parent, false);
            float wallH = BlockHeight(sWallTall);
            for (int i = 0; i < windows.Length; i++)
            {
                var w = windows[i];
                bool nw = w.wall == "NW";
                var go = new GameObject("Window_" + w.wall + "_" + (i + 1));
                go.transform.SetParent(root, false);
                go.transform.position = (nw ? FloorToWorld(0f, w.pos) : FloorToWorld(w.pos, 0f)) + new Vector3(0f, wallH * 0.5f, 0f);
                var sr = AddRenderer(go, sWindow, 2, true);
                sr.flipX = !nw;

                var l = new GameObject("WindowGlow");
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(0f, -0.1f, 0f);
                AddLight2D(l, "Point", 0.35f, 1.3f, RitualColor);
            }
        }

        // Ornamen kristal yang mencuat dari atas dinding (seperti di sketsa). Pivot di dasar kristal di puncak dinding,
        // jadi bagian bawahnya tertutup tepi atas dinding dan kristal terlihat tumbuh dari balik dinding.
        static void BuildWallCrystals(Transform parent, Stage3OrnamentDto[] items)
        {
            if (items.Length == 0) return;
            var root = new GameObject("WallCrystals").transform;
            root.SetParent(parent, false);
            float tallH = BlockHeight(sWallTall), lowH = BlockHeight(sWallLow);
            for (int i = 0; i < items.Length; i++)
            {
                var o = items[i];
                bool back = o.wall == "NW" || o.wall == "NE";
                float line = Mathf.Approximately(o.line, 0f) ? (back ? -0.5f : N + 0.5f) : o.line;
                bool lineIsC = o.wall == "NW" || o.wall == "SE";
                Vector3 p = lineIsC ? FloorToWorld(line, o.pos) : FloorToWorld(o.pos, line);
                p += new Vector3(0f, back ? tallH : lowH * 0.8f, 0f);

                Sprite sp = o.kind == "spire" ? sCrystalSpire : (o.kind == "small" ? sCrystalSmall : sCrystal);
                var go = new GameObject("WallCrystal_" + o.wall + "_" + (i + 1));
                go.transform.SetParent(root, false);
                go.transform.position = p;
                var sr = AddRenderer(go, sp, 1, false);
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                sr.flipX = Hash(i, (int)(o.pos * 10f), 13) % 2 == 0;

                if (o.kind != "small")
                {
                    var l = new GameObject("CrystalGlow");
                    l.transform.SetParent(go.transform, false);
                    l.transform.localPosition = new Vector3(0f, 0.4f, 0f);
                    AddLight2D(l, "Point", 0.55f, 1.5f, CrystalColor);
                }
            }
        }

        // ---------- Pintu ----------

        static bool IsDoorAt(DoorDto d, string wall, int idx)
        {
            return HasDoor(d) && d.wall == wall && idx >= d.from && idx <= d.to;
        }

        static Vector2Int DoorCell(string wall, int i)
        {
            switch (wall)
            {
                case "NE": return new Vector2Int(i, -1);
                case "NW": return new Vector2Int(-1, i);
                case "SW": return new Vector2Int(i, N);
                default: return new Vector2Int(N, i);
            }
        }

        static RoomDoor BuildDoor(Transform parent, Tilemap solid, string name, DoorDto dto, bool startLocked, bool isExit, bool withTrigger)
        {
            var doorGO = new GameObject(name);
            doorGO.transform.SetParent(parent, false);
            var door = doorGO.AddComponent<RoomDoor>();
            door.startLocked = startLocked;

            var blockers = new List<Collider2D>();
            var cellList = new List<Vector3Int>();
            var closedTiles = new List<TileBase>();
            var openTiles = new List<TileBase>();
            bool useArt = isExit && dto.wall == "NE" && artDoorClosedL != null;
            bool backWall = dto.wall == "NE" || dto.wall == "NW";

            for (int i = dto.from; i <= dto.to; i++)
            {
                var cr = DoorCell(dto.wall, i);
                var cell = new GameObject(name + "_cell" + i);
                cell.transform.SetParent(doorGO.transform, false);
                cell.transform.position = CellCenter(cr.x, cr.y);

                bool leftCell = i == dto.from;
                Sprite closedSprite = useArt ? (leftCell ? artDoorClosedL : artDoorClosedR) : (isExit ? sDoorExit : (backWall ? sWallGate : sWallLow));
                cellList.Add(ToCell(cr.x, cr.y));
                closedTiles.Add(MakeTile(name + "_closed" + i, closedSprite, false));
                openTiles.Add(useArt ? MakeTile(name + "_open" + i, leftCell ? artDoorOpenL : artDoorOpenR, false) : null);

                var pc = cell.AddComponent<PolygonCollider2D>();
                pc.points = DiamondPoints(cell.transform.position, cr.x, cr.y, 1, 1);
                blockers.Add(pc);
            }

            if (withTrigger)
            {
                var trig = doorGO.AddComponent<PolygonCollider2D>();
                trig.isTrigger = true;
                int span = dto.to - dto.from + 1;
                var start = DoorCell(dto.wall, dto.from);
                bool alongC = dto.wall == "NE" || dto.wall == "SW";
                trig.points = alongC ? DiamondPoints(Vector3.zero, start.x, start.y, span, 1) : DiamondPoints(Vector3.zero, start.x, start.y, 1, span);
                door.passTrigger = trig;
            }

            door.tilemap = solid;
            door.cells = cellList.ToArray();
            door.closedTiles = closedTiles.ToArray();
            door.openTiles = openTiles.ToArray();
            door.blockers = blockers.ToArray();
            door.SetLocked(startLocked);
            return door;
        }

        static Vector2[] DiamondPoints(Vector3 origin, int c, int r, int w, int d)
        {
            Vector3 a = FloorToWorld(c, r) - origin;
            Vector3 b = FloorToWorld(c + w, r) - origin;
            Vector3 cc = FloorToWorld(c + w, r + d) - origin;
            Vector3 dd = FloorToWorld(c, r + d) - origin;
            return new Vector2[] { a, b, cc, dd };
        }

        static Transform MakePoint(Transform parent, string name, string label, StagePointKind kind, Vector3 pos, bool fromSketch)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sp = go.AddComponent<StagePoint>();
            sp.kind = kind;
            sp.label = label;
            sp.fromSketch = fromSketch;
            return go.transform;
        }

        // ---------- Cahaya ----------

        static void BuildLights(Transform parent, TorchDto[] torches, RitualDto ritual, bool hasRitual)
        {
            var torchRoot = new GameObject("Torches").transform;
            torchRoot.SetParent(parent, false);
            float wallH = BlockHeight(sWallTall);
            for (int i = 0; i < torches.Length; i++)
            {
                var t = torches[i];
                Vector3 floorPos = (t.wall == "NW") ? FloorToWorld(0f, t.pos) : FloorToWorld(t.pos, 0f);
                var go = new GameObject("Torch_" + (i + 1));
                go.transform.SetParent(torchRoot, false);
                go.transform.position = floorPos + new Vector3(0f, wallH * 0.62f, 0f);
                var sr = AddRenderer(go, sTorch, 2, false);
                sr.color = TorchSpriteTint;
                AddLight2D(go, "Point", 0.9f, 3.2f, TorchColor);
            }

            if (hasRitual)
            {
                var glow = new GameObject("RitualGlow");
                glow.transform.SetParent(torchRoot, false);
                glow.transform.position = FloorToWorld(ritual.cx, ritual.cy) + new Vector3(0f, 0.2f, 0f);
                float rad = ritual.radius > 0f ? ritual.radius : ritual.size * 0.5f;
                AddLight2D(glow, "Point", 0.85f, rad * 0.9f, RitualColor);
            }

            var globalGO = new GameObject("GlobalLight");
            globalGO.transform.SetParent(parent, false);
            AddLight2D(globalGO, "Global", GlobalIntensity, 0f, GlobalColor);
        }

        // Light2D hanya ada di URP. Dipanggil lewat refleksi supaya skrip ini tetap bisa dikompilasi tanpa URP.
        static Component AddLight2D(GameObject go, string lightType, float intensity, float outerRadius, Color color)
        {
            var t = FindType("UnityEngine.Rendering.Universal.Light2D");
            if (t == null)
            {
                Debug.LogWarning("Light2D (URP) tidak ditemukan. Cahaya tidak dibuat.");
                return null;
            }
            try
            {
                var l = go.AddComponent(t);
                var enumType = t.GetNestedType("LightType");
                if (enumType != null) SetProp(l, "lightType", Enum.Parse(enumType, lightType));
                SetProp(l, "intensity", intensity);
                SetProp(l, "color", color);
                if (lightType == "Point")
                {
                    SetProp(l, "pointLightOuterRadius", outerRadius);
                    SetProp(l, "pointLightInnerRadius", outerRadius * 0.2f);
                }
                return l;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Gagal mengatur Light2D: " + ex.Message);
                return null;
            }
        }

        static Type FindType(string fullName)
        {
            foreach (var t in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
                if (t.FullName == fullName) return t;
            return Type.GetType(fullName + ", Unity.RenderPipelines.Universal.Runtime");
        }

        static Material FindMaterial(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Material"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("/" + name + ".mat") || path == name + ".mat")
                    return AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            return null;
        }

        static void SetProp(object o, string name, object value)
        {
            var p = o.GetType().GetProperty(name);
            if (p != null && p.CanWrite) p.SetValue(o, value);
        }

        // ---------- Kamera ----------

        static void SetupCamera(Vector3 center, float size)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
                cam = camGO.AddComponent<Camera>();
            }
            // Kamera diam memuat arena + sub ruangan (dihitung di ComputeCamera, asumsi layar 16:9).
            cam.orthographic = true;
            cam.orthographicSize = size;
            cam.transform.position = new Vector3(center.x, center.y, -10f);
            cam.backgroundColor = CameraBg;
            cam.clearFlags = CameraClearFlags.SolidColor;

            var follow = cam.GetComponent<CameraFollow>();
            if (UseCameraFollow) { if (follow == null) cam.gameObject.AddComponent<CameraFollow>(); }
            else if (follow != null) follow.enabled = false;

            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = new Vector3(0f, 1f, 0f);
            GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
            GraphicsSettings.transparencySortAxis = new Vector3(0f, 1f, 0f);
            SetupRenderer2DSort();
        }

        static void SetupRenderer2DSort()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Renderer2DData"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var obj = AssetDatabase.LoadMainAssetAtPath(path);
                if (obj == null) continue;
                var so = new SerializedObject(obj);
                var mode = so.FindProperty("m_TransparencySortMode");
                var axis = so.FindProperty("m_TransparencySortAxis");
                if (mode == null || axis == null)
                {
                    Debug.LogWarning("Atur manual: " + path + " > Transparency Sort Mode = Custom Axis, Axis = (0, 1, 0).");
                    continue;
                }
                mode.intValue = 3;
                axis.vector3Value = new Vector3(0f, 1f, 0f);
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(obj);
            }
            AssetDatabase.SaveAssets();
        }

        // ---------- Art loader ----------

        static uint Hash(int a, int b, int salt)
        {
            uint h = 2166136261u;
            h = (h ^ (uint)(a + 100)) * 16777619u;
            h = (h ^ (uint)(b + 100)) * 16777619u;
            h = (h ^ (uint)salt) * 16777619u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return h;
        }

        static string ResolveArt(string file, bool allowStage1)
        {
            string p3 = ArtDir + "/" + file + ".png";
            if (File.Exists(p3)) return p3;
            if (!allowStage1) return null;
            string p1 = ArtFallbackDir + "/" + file + ".png";
            if (File.Exists(p1))
            {
                if (!artFromStage1.Contains(file)) artFromStage1.Add(file);
                return p1;
            }
            return null;
        }

        // mode: 0 = pivot dasar petak (blok), 1 = tengah, 2 = custom py.
        // File yang juga dipakai stage 1 harus memakai mode yang sama seperti di DungeonStageBuilder (pengaturan pivot ada di .meta).
        static Sprite Art(string file, Sprite fallback, int mode, float py = 0.5f, bool allowStage1 = true)
        {
            string path = ResolveArt(file, allowStage1);
            if (path == null) return fallback;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var probe = new Texture2D(2, 2);
            probe.LoadImage(File.ReadAllBytes(path));
            int h = probe.height;
            UnityEngine.Object.DestroyImmediate(probe);
            var sp = ImportSprite(path, new Vector2(0.5f, mode == 0 ? 16f / h : (mode == 1 ? 0.5f : py)));
            return sp != null ? sp : fallback;
        }

        static Sprite ImportSprite(string path, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = PxW;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            imp.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            imp.SetTextureSettings(settings);
            imp.spritePivot = pivot;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void LoadArt(bool withRitual)
        {
            artFromStage1.Clear();
            propSprites.Clear();
            artRitual = null;

            sFloorA = Art("floor_a", sFloorA, 1);
            sFloorB = Art("floor_b", sFloorB, 1);
            var fl = new List<Sprite> { sFloorA, sFloorB };
            foreach (var n in new[] { "floor_c", "floor_d", "floor_e" })
            {
                var sp = Art(n, null, 1);
                if (sp != null) fl.Add(sp);
            }
            artFloors = fl.ToArray();

            sWallTall = Art("wall_tall", sWallTall, 0, 0.5f, UseStage1WallArt);
            sWallLow = Art("wall_low", sWallLow, 0, 0.5f, UseStage1WallArt);
            sWallGate = Art("wall_gate", sWallGate, 0, 0.5f, UseStage1WallArt);
            sDais = Art("dais", sDais, 0);
            sStep = Art("step", sStep, 0);

            foreach (var n in new[] { "statue", "altar_l", "altar_r", "candles", "urn_a", "urn_b" })
            {
                var sp = Art("prop_" + n, null, 0);
                if (sp != null) propSprites[n] = sp;
            }
            sCoffin = Art("prop_coffin", sCoffin, 2, (float)CoffinFloorY / CoffinH, false);

            if (withRitual)
            {
                var ra = new Sprite[ritualN, ritualN];
                bool any = false;
                for (int i = 0; i < ritualN; i++)
                    for (int j = 0; j < ritualN; j++)
                    {
                        ra[i, j] = Art("ritual_" + i + "_" + j, null, 1);
                        if (ra[i, j] != null) any = true;
                    }
                artRitual = any ? ra : null;
            }

            var dc = new List<Sprite>();
            foreach (var n in new[] { "rubble_a", "rubble_b" })
            {
                var sp = Art(n, null, 0);
                if (sp != null) dc.Add(sp);
            }
            if (dc.Count == 0) dc.Add(sDecor);
            artDecor = dc.ToArray();

            artDoorClosedL = Art("door_exit_L_closed", null, 0);
            artDoorClosedR = Art("door_exit_R_closed", null, 0);
            artDoorOpenL = Art("door_exit_L_open", null, 0);
            artDoorOpenR = Art("door_exit_R_open", null, 0);
            if (artDoorClosedL == null || artDoorClosedR == null || artDoorOpenL == null || artDoorOpenR == null)
                artDoorClosedL = artDoorClosedR = artDoorOpenL = artDoorOpenR = null;

            sChest = Art("chest", sChest, 0);
            sKey = Art("key", sKey, 2, 0.2f);
            var torch = Art("torch", null, 1);
            if (torch != null) { sTorch = torch; artTorchLoaded = true; }
            else artTorchLoaded = false;
        }

        // Art khusus stage 3. Kalau tim menaruh PNG dengan nama sama di Art/Stage3, file itu yang dipakai.
        // Kalau belum ada, PNG bawaan (pixel art di bawah) ditulis ke Generated/Stage3 lalu diimpor.
        static void LoadSpecialArt()
        {
            // Karakter (opsional, hanya kalau tim sudah menaruh PNG-nya di Art/Stage3).
            sBoss = Optional("boss_crystal_golem", new Vector2(0.5f, 5f / 96f));
            sPrincess = Optional("princess", new Vector2(0.5f, 1.5f / 48f));

            sCageClosed = Special("cage_closed", new Vector2(0.5f, 10f / 68f));
            sCageOpen = Special("cage_open", new Vector2(0.5f, 10f / 68f));
            sWindow = Special("gothic_window", new Vector2(0.5f, 0.5f));
            sCrystal = Special("crystal_cluster", new Vector2(0.5f, 6f / 56f));
            sCrystalSpire = Special("crystal_spire", new Vector2(0.5f, 2f / 64f));
            sCrystalSmall = Special("crystal_small", new Vector2(0.5f, 2f / 32f));
            var peaks = new List<Sprite>();
            foreach (var n in new[] { "iso_peak_a", "iso_peak_b", "iso_peak_c" })
            {
                var sp = Special(n, new Vector2(0.5f, 1f));
                if (sp != null) peaks.Add(sp);
            }
            sPeaks = peaks.ToArray();
            // Tebing: pakai Art/Stage3/cliff_column.png kalau ada, kalau tidak dibuat prosedural (2 variasi).
            var custom = Optional("cliff_column", new Vector2(0.5f, (ColumnH - 16f) / ColumnH));
            sCliffColumns = custom != null
                ? new[] { custom }
                : new[] { CliffColumnSprite("cliffColumnA", 41), CliffColumnSprite("cliffColumnB", 87) };
            sPortal = Special("portal_ring", new Vector2(0.5f, 0.5f));
            sShard = Special("crystal_shard", new Vector2(0.5f, 0.5f));
            sSparkle = Special("sparkle", new Vector2(0.5f, 0.5f));
        }

        static Sprite Optional(string name, Vector2 pivot)
        {
            string custom = ArtDir + "/" + name + ".png";
            return File.Exists(custom) ? ImportSprite(custom, pivot) : null;
        }

        static Sprite Special(string name, Vector2 pivot)
        {
            string custom = ArtDir + "/" + name + ".png";
            if (File.Exists(custom)) return ImportSprite(custom, pivot);
            string b64;
            if (!EmbeddedPng.TryGetValue(name, out b64)) { Debug.LogWarning("Stage 3: art bawaan '" + name + "' tidak ada."); return null; }
            string path = GenDir + "/" + name + ".png";
            File.WriteAllBytes(path, Convert.FromBase64String(b64));
            return ImportSprite(path, pivot);
        }

        // ---------- Ritual ----------

        static bool InRitualSquare(RitualDto rt, float dx, float dy)
        {
            return Mathf.Abs(dx) <= rt.size * 0.5f && Mathf.Abs(dy) <= rt.size * 0.5f;
        }

        static Vector2Int RitualMin(RitualDto rt)
        {
            int minC = int.MaxValue, minR = int.MaxValue;
            for (int c = 0; c < N; c++)
                for (int r = 0; r < N; r++)
                    if (InRitualSquare(rt, (c + 0.5f) - rt.cx, (r + 0.5f) - rt.cy)) { minC = Mathf.Min(minC, c); minR = Mathf.Min(minR, r); }
            return new Vector2Int(minC, minR);
        }

        static TileBase RitualTile(int c, int r, Vector2Int min, Tile fallback)
        {
            if (artRitual == null) return fallback;
            int i = c - min.x, j = r - min.y;
            if (i < 0 || j < 0 || i >= ritualN || j >= ritualN || artRitual[i, j] == null) return fallback;
            return MakeTile("Ritual_" + i + "_" + j, artRitual[i, j], false);
        }

        static TileBase PickFloor(int c, int r, Tile a, Tile b, Tile[] vars)
        {
            if (vars == null || vars.Length < 3) return ((c + r) % 2 == 0) ? a : b;
            float x = (Hash(c, r, 1) % 1000) / 1000f, acc = 0f;
            for (int i = 0; i < vars.Length; i++)
            {
                acc += i < FloorWeights.Length ? FloorWeights[i] : 0.05f;
                if (x < acc) return vars[i];
            }
            return vars[0];
        }

        static TileBase PickDecor(int c, int r, Tile fallback, Tile[] vars)
        {
            if (vars == null || vars.Length == 0) return fallback;
            return vars[Hash(c, r, 3) % (uint)vars.Length];
        }

        // ---------- Placeholder prosedural (palet kristal biru-ungu) ----------

        static void GenerateSprites()
        {
            Color32 edge = Hex("#15131f");
            sFloorA = BlockSprite("floorA", 32, 0, 0, 1f, Hex("#322a46"), Hex("#322a46"), Hex("#322a46"), Hex("#241e34"), 0);
            sFloorB = BlockSprite("floorB", 32, 0, 0, 1f, Hex("#2d263f"), Hex("#2d263f"), Hex("#2d263f"), Hex("#241e34"), 0);
            sRitual = BlockSprite("ritual", 32, 0, 0, 1f, Hex("#22123e"), Hex("#22123e"), Hex("#22123e"), Hex("#3a2366"), 0);
            sRitualRing = BlockSprite("ritualRing", 32, 0, 0, 1f, Hex("#7e4ad2"), Hex("#7e4ad2"), Hex("#7e4ad2"), Hex("#b08cf0"), 0);

            // Dinding 48 px berpola bata; dinding depan tepi jurang lebih rendah.
            sWallTall = BlockSprite("wallTall", 32 + WallHeightPx, 0, WallHeightPx, 1f, Hex("#4a4066"), Hex("#241e36"), Hex("#342c4c"), edge, 1);
            sWallGate = BlockSprite("wallGate", 32 + WallHeightPx, 0, WallHeightPx, 1f, Hex("#4a4066"), Hex("#241e36"), Hex("#342c4c"), edge, 2);
            sWallLow = BlockSprite("wallLow", 48, 0, 16, 1f, Hex("#4a4066"), Hex("#241e36"), Hex("#342c4c"), edge, 1);

            sDais = BlockSprite("dais", 52, 0, 20, 1f, Hex("#77739a"), Hex("#4a4766"), Hex("#58557a"), edge, 1);
            sStep = BlockSprite("step", 42, 0, 10, 1f, Hex("#6a678c"), Hex("#4a4766"), Hex("#58557a"), edge, 0);
            sDecor = BlockSprite("rubble", 40, 0, 8, 0.4f, Hex("#5f5b74"), Hex("#3f3c52"), Hex("#4c4962"), edge, 0);
            sProp = BlockSprite("prop", 56, 0, 22, 0.6f, Hex("#6a7489"), Hex("#454d5e"), Hex("#525a6c"), edge, 0);
            sDoorExit = BlockSprite("doorExit", 32 + WallHeightPx, 0, WallHeightPx, 1f, Hex("#b58f4a"), Hex("#6d5223"), Hex("#80602a"), Hex("#3a2a0c"), 0);
            sCoffin = CoffinSprite("coffin_stone");

            sEnemy = ShapeSprite("markerEnemy", 28, 28, Hex("#c0392b"), Hex("#ffffff"), true, new Vector2(0.5f, 0.15f));
            sChest = ShapeSprite("markerChest", 32, 24, Hex("#e0a82e"), Hex("#5a3d05"), false, new Vector2(0.5f, 0.2f));
            sKey = ShapeSprite("markerKey", 20, 20, Hex("#f6d84a"), Hex("#7a5f00"), true, new Vector2(0.5f, 0.2f));
            sTorch = ShapeSprite("markerTorch", 16, 16, Hex("#8fb0ff"), Hex("#4a62d0"), true, new Vector2(0.5f, 0.5f));
            AssetDatabase.Refresh();
        }

        static float BlockHeight(Sprite s)
        {
            if (s == null) return 0f;
            return Mathf.Max(0f, (s.rect.height - 32f) / PxW);
        }

        static Color32 Shade(Color32 c, float k)
        {
            return new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);
        }

        static Color32 Hex(string hex)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex, out c);
            return c;
        }

        // style: 0 = polos, 1 = pola bata, 2 = bata + gerbang jeruji di sisi kanan (sisi dinding NW yang menghadap ruangan).
        static void DrawBlock(Color32[] px, int texH, int pad, int height, float s,
                              Color32 top, Color32 left, Color32 right, Color32 edge, int style)
        {
            float cx = 32f;
            float cyB = pad + 16f;
            float cyT = cyB + height;
            Color32 iron = Hex("#8a8aa8");
            Color32 dark = Hex("#120f1c");

            for (int y = 0; y < texH; y++)
            {
                for (int x = 0; x < PxW; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f, dx = fx - cx;

                    float ft = Mathf.Abs(dx) / (32f * s) + Mathf.Abs(fy - cyT) / (16f * s);
                    if (ft <= 1f)
                    {
                        px[y * PxW + x] = ft > 0.9f ? edge : top;
                        continue;
                    }

                    if (height > 0 && Mathf.Abs(dx) <= 32f * s)
                    {
                        float low = cyB - 16f * s * (1f - Mathf.Abs(dx) / (32f * s));
                        float up = low + height;
                        if (fy < low || fy > up) continue;

                        bool isEdge = (fy - low) < 1.2f || Mathf.Abs(dx) < 0.8f || Mathf.Abs(dx) > 32f * s - 1.2f;
                        float shadeK = 0.72f + 0.28f * Mathf.Clamp01((fy - low) / height);
                        Color32 face = Shade(dx < 0 ? left : right, shadeK);
                        Color32 col = isEdge ? edge : face;

                        if (!isEdge && style >= 1)
                        {
                            float hy = fy - low;
                            int row = (int)(hy / 8f);
                            float ux = Mathf.Abs(dx);
                            bool mortarRow = (hy % 8f) < 1f;
                            bool joint = ((int)(ux + (row % 2) * 8f)) % 16 == 0;
                            if (mortarRow || joint) col = Shade(face, 0.62f);
                        }
                        if (!isEdge && style == 2 && dx > 0f)
                        {
                            float ux = dx, hy = fy - low;
                            if (ux > 6f && ux < 27f && hy > 2f && hy < height - 8f)
                                col = ((int)ux) % 4 == 0 ? iron : dark;
                            else if (ux > 5f && ux < 28f && hy >= height - 8f && hy < height - 5f)
                                col = iron;
                        }
                        px[y * PxW + x] = col;
                    }
                }
            }
        }

        static Sprite BlockSprite(string name, int texH, int pad, int height, float s,
                                  Color32 top, Color32 left, Color32 right, Color32 edge, int style)
        {
            var px = new Color32[PxW * texH];
            DrawBlock(px, texH, pad, height, s, top, left, right, edge, style);
            return SaveSprite(name, px, PxW, texH, new Vector2(0.5f, (pad + 16f) / texH));
        }

        static Sprite ShapeSprite(string name, int w, int h, Color32 fill, Color32 border, bool circle, Vector2 pivot)
        {
            var px = new Color32[PxW * h];
            float cx = PxW * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < PxW; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - h * 0.5f;
                    bool inside, onEdge;
                    if (circle)
                    {
                        float rr = Mathf.Min(w, h) * 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                        inside = d <= rr; onEdge = d > rr - 1.6f;
                    }
                    else
                    {
                        inside = Mathf.Abs(dx) <= w * 0.5f && Mathf.Abs(dy) <= h * 0.5f;
                        onEdge = Mathf.Abs(dx) > w * 0.5f - 1.6f || Mathf.Abs(dy) > h * 0.5f - 1.6f;
                    }
                    if (inside) px[y * PxW + x] = onEdge ? border : fill;
                }
            }
            return SaveSprite(name, px, PxW, h, pivot);
        }

        // Tebing batu di bawah satu petak: tepi atas berbentuk V (sisi bawah petak), lalu lurus ke bawah 10 unit.
        // Sisi kiri (menghadap SW) lebih gelap, sisi kanan (SE) lebih terang, ada retakan, urat kristal,
        // dan makin ke bawah makin gelap supaya menyatu dengan latar jurang.
        static Sprite CliffColumnSprite(string name, int salt)
        {
            int H = ColumnH;
            var px = new Color32[PxW * H];
            Color32 faceL = Hex("#1e1830"), faceR = Hex("#32284e"), crack = Hex("#120e1e");
            Color32 vein = Hex("#8f6fe0"), veinHi = Hex("#c9b8ff"), rim = Hex("#15131f");
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < PxW; x++)
                {
                    float fx = x + 0.5f;
                    float topLine = (H - 17f) + Mathf.Abs(fx - 32f) * 0.5f;
                    if (y > topLine) continue;
                    bool left = fx < 32f;
                    // u: konstan sepanjang garis sejajar tepi atas sisi tebing.
                    float u = y + (left ? 0.5f * fx : 0.5f * (64f - fx));
                    float depth = Mathf.Clamp01((topLine - y) / (H * 0.7f));
                    float k = Mathf.Lerp(1f, 0.32f, depth);
                    float noise = 0.86f + (Hash((int)(fx / 5f), (int)(u / 6f), salt) % 100) / 100f * 0.26f;
                    Color32 col = Shade(left ? faceL : faceR, Mathf.Min(1.25f, k * noise));

                    int band = (int)(u / 22f);
                    bool crackRow = (u % 22f) < 1.3f && (Hash(band, (int)(fx / 9f), salt + 1) % 4) != 0;
                    bool crackCol = ((x + band * 7) % 19) == 0 && (u % 22f) > 3f;
                    if (crackRow || crackCol) col = Shade(crack, Mathf.Max(0.5f, k));
                    if (Hash(x / 3, y / 3, salt + 2) % 211 == 0) col = Shade(vein, Mathf.Max(0.55f, k));
                    if (Hash(x / 2, y / 2, salt + 3) % 997 == 0) col = veinHi;
                    if (topLine - y < 1.3f || Mathf.Abs(fx - 32f) < 0.6f) col = rim;
                    px[y * PxW + x] = col;
                }
            }
            return SaveSprite(name, px, PxW, H, new Vector2(0.5f, (H - 16f) / H));
        }

        // Peti batu (2 petak, memanjang) dengan salib perak. Sama seperti peti stage 2, palet batu.
        static Sprite CoffinSprite(string name)
        {
            const int body = 14, lid = 4;
            Vector2[] poly =
            {
                new Vector2(-0.22f, -0.92f), new Vector2(0.22f, -0.92f), new Vector2(0.36f, -0.42f),
                new Vector2(0.27f, 0.92f), new Vector2(-0.27f, 0.92f), new Vector2(-0.36f, -0.42f)
            };
            var lidPoly = new Vector2[poly.Length];
            for (int i = 0; i < poly.Length; i++) lidPoly[i] = poly[i] * 0.9f;

            Color32 sideL = Hex("#3d3b4e"), sideR = Hex("#4d4a61"), lidSide = Hex("#5c5973");
            Color32 lidTop = Hex("#76728f"), edge = Hex("#15131f"), cross = Hex("#b9b6d6");
            var px = new Color32[CoffinW * CoffinH];

            for (int z = 0; z <= body + lid; z++)
            {
                var shape = z <= body ? poly : lidPoly;
                for (int y = 0; y < CoffinH; y++)
                    for (int x = 0; x < CoffinW; x++)
                    {
                        Vector2 p = CoffinPlan(x, y, z);
                        if (!InPolygon(p, shape)) continue;
                        Color32 col;
                        if (z == body + lid) col = lidTop;
                        else if (z > body) col = lidSide;
                        else col = Shade((x + 0.5f < CoffinW * 0.5f && p.x < 0f) ? sideL : sideR, 0.75f + 0.25f * z / body);
                        px[y * CoffinW + x] = col;
                    }
            }
            for (int y = 0; y < CoffinH; y++)
                for (int x = 0; x < CoffinW; x++)
                {
                    Vector2 p = CoffinPlan(x, y, body + lid);
                    if (!InPolygon(p, lidPoly)) continue;
                    bool vertical = Mathf.Abs(p.x) < 0.035f && p.y > -0.75f && p.y < -0.2f;
                    bool horizontal = Mathf.Abs(p.y + 0.55f) < 0.05f && Mathf.Abs(p.x) < 0.14f;
                    if (vertical || horizontal) px[y * CoffinW + x] = cross;
                }
            var outPx = (Color32[])px.Clone();
            for (int y = 0; y < CoffinH; y++)
                for (int x = 0; x < CoffinW; x++)
                {
                    if (px[y * CoffinW + x].a == 0) continue;
                    bool border = x == 0 || y == 0 || x == CoffinW - 1 || y == CoffinH - 1
                        || px[y * CoffinW + x - 1].a == 0 || px[y * CoffinW + x + 1].a == 0
                        || px[(y - 1) * CoffinW + x].a == 0 || px[(y + 1) * CoffinW + x].a == 0;
                    if (border) outPx[y * CoffinW + x] = edge;
                }
            return SaveSprite(name, outPx, CoffinW, CoffinH, new Vector2(0.5f, (float)CoffinFloorY / CoffinH));
        }

        static Vector2 CoffinPlan(int x, int y, int z)
        {
            float X = x + 0.5f - CoffinW * 0.5f;
            float Y = y + 0.5f - CoffinFloorY - z;
            return new Vector2((X / 32f - Y / 16f) * 0.5f, (-Y / 16f - X / 32f) * 0.5f);
        }

        static bool InPolygon(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        static Sprite SaveSprite(string name, Color32[] px, int w, int h, Vector2 pivot)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            string path = GenDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            return ImportSprite(path, pivot);
        }

        // ---------- Pixel art bawaan stage 3 (PNG, base64) ----------
        // Palet ungu gelap: sangkar 64x68 (tertutup/terbuka), jendela, kristal (gugus, menara, kecil), puncak isometrik, portal, serpihan, percikan.
        static readonly Dictionary<string, string> EmbeddedPng = new Dictionary<string, string>
        {
            { "cage_closed", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABECAYAAAAx+DPIAAAEoElEQVR4Xu2bMWgTURjHn6WTFAeVUkRLKRlC6FBEoQQpHaSEItKpOIhoyNhBHKQ4lOAQxEEcHEsQp5JRHIqUUjKEIlJKKSFDBwcHEXQq4mTlf+mXvnt97917d/feRdsflF7v0nvv/3vfu9xdLoxlxND5i4dvq4fBD5Yz6gYbyKJhBH7z9Aebvd9tHctZSTjnWwCFl7H48hI7+PXTa58yqYB+wrsAjDBGWmRn+1omXrwKQPnTXJ+/86gXeGToZm+Zf40PBl02Ih7YypVnXHN7oeCl6RH2Z+xeb3t9pRZ6Z3B1bEhdAB86HJixudHVIODUzITU+8CX14EI0Lk1x/L5SamQNGWkdsSl4GLoTmcnCPFkthP8fvUxzxq1QVZ9vi6V0P49E3otDwmpr9SC1WmISFwBsuAUWsXW5l4QVBQDSSXWFSWD9ls8qg6aJklEJDoIIjxGnEYdHZSF50eflnWgSng5KhkQgbaTnETFFkDhg/mqCJ4EkhAF2oaIuBJiCRDD6+BHPwrZyJtUDIgrwVqATXgVpqMrE6IjjgQrAbbhxdE3Hc0k2EowFmAbnjAdbdXrbasAjFwZMz4mGAmIEz7paPP/bythfLxgLMFIABH1/k7oDny2FeGaSAH86CchaUW4qoJIAWmOvimqsC6qRysgrdFPG5tqijogGlVAGnMfpDGCtlMhCu3VICrga/Nu1D76nqvT75UXTJFXg7hy+58xmgL/M5EVsNb8xqrLt4NKwJ0c/MY6grbx60y22WDbhthfHVoBuNGwss4Oq8vhXeBmxt7252Bl9WhTozV0oh3dNqK9NsUKpS1lHyeu3+htE9sQt+Fv9IvaNSGyAlyB4Kgm/NSXuvLKLw5cNackk2MAhQd4W6ObpCTCJ14FIDhC0jsLjTimAC/BpwhvAhCeQHD+1jgdB/j1viR4E8CHj0L1uYELvAjg57wNPqrAiwBb+GOCa5wLoJOnuNhc+cXBuQCbuc/jqwqcC0jjYiqNfahwLgDEPcPzUQVeBPQzZwL6eXR8cCbAh+V+5tQL8HJDhM7p+Zsfx8sdtrXJpK/xwVkF+LBMJ0L8/T9axn08PDVG9wWx/uHjD0G3PnUus3b3WSpnnPoKOPUCvEwBW1D6vjj1FXAmwFep9SuRD0i47jh9xJYVSgF4NmBxcYnh518HGVSP0koFUPh+x6Z6VBJOCDAJb9OwT6L6VShMnqiEkABV+EptIPZ9vSxBvze/L4S6IEqQngjt73e/tJDL5dnMcIPNDGO5zCq1Dms1/X+EbQuC53ILrFJsMMZ2AwkbG2vS3WjPBCEC4QFEMLYQSMH6VrNl2y/nFKeLQf+O+9tFFR6ceEoM06BUmg91tlLcDf3Nl5VORtzPBFXIbq/zocXgYHn1Qmh37fZO6Ikx6WNykIC5Mjo6phUBxDnG865eV4ax5UG5rPyXbnWGEYMDMby0AgiSQPAyxIpQoZNjiyykDFlwVXitAEAnD6gGkThCXKAKTGDUgeqbZUbfG+TPomQyVHJMK8WEqKA8FFoXnDASwCOeUpoIcQ0f2CQ0j7UAEd3X1dKUI4bkSfLFycQCdOjk2JIkpI6/J5xCDPJ90cwAAAAASUVORK5CYII=" },
            { "cage_open", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABECAYAAAAx+DPIAAAEq0lEQVR4Xu2bMWgTURjHn6WTFAeFUkRLKRlK6FBEoQQpGaSEItKpOEjBkLGTgxSHEhyCOIiDYwniVDI6FSmlZAgdpJRSQoYODg4i6FTEycr/0i+8e3nv3Xt3796lbX4Qes0leff/fd+73F0SxjJi7PrNs4/Vs+CG5Yw2g41kMTACf3j5iy0+646O5awkXPMtgMLLWHt7i53++e11mzLpgEHCuwBUGJUWOTy4m4kXrwLQ/jTXlx8/7wWeGHvQW+Yf44PRNAcRd2zlyituuONQ8NLCBPs39bS3vr5ZC70zpLVvcC6ADx0OzNjS5FYQcL44K/U+8u19IAJ0Hi6xmZk5qRCXMpztcSm4GLrTOQxCvFjsBH/ffZlhjdooq77ekUpo/y2GHstDQuqbteBuFyISd4AsOIVWsb93HAQVxUBSiXVFyaDXLZx3B02TJCIS7QQRHhWnqmMDZeH56tOyDnQJL0clAyIwdpKDqNgCKHwwXxXBk0ASosDYEBFXQiwBYngdfPWjkFXepGNAXAnWAmzCqzCtrkyIjjgSrATYhherb1rNJNhKMBZgG54wrbbq8bZdACZuTxnvE4wExAmftNr8820lTE/njSUYCSCi3t8J3Y7PtiPSJlIAX/0kJO2ItLogUoDL6puiCptG92gFuKq+a2y6KWqHaNQBLuY+cFFB26kQhfZsEB3wvfkk6jUGnjsLn5UnTJFngzhzu8wYTYHLTGQHbDd/sOrGo6ATcCUHf3EfQev4+0zW2WA7hri9OrQCcKFhc4edVTfCL4GLGccHX4M7q+erGq2xvnF064j29jzLl/aV2zh7735vnTiGuA7/Y7toXBMiOyAtEBzdhFt9vSuv/OY0reGUZLIPoPAAb2t0kZRE+MSrAARHSHpnoYpjCvASfIrwNgX4qstanfYD9DhI8DElvHaAyTznu8EHXgTw1bfBdirYnCMQXgQQpi0dpwtsZXkTQAdPcVFVFYGxTtyh2uKtA0yrT6i6ANMJNwC5qs8ZTUldgIuTKXoNvs1thapIXYDJnl+F2AWuQvN4ETDIDAUMcnV8MBTgw/IgMxQwyNXxwZUX4O16gAv4iyn8MhjYkyGX4EiQjv/55SRHm1d+CgwFuGzRi8hQwEWsmksivyDhcjAZ9BFbVigF4LsBa2vrDLeLDjKovkorFUDhLxMqCX0CTMJn3bZxyefn+johJEAVvlIbSeV6XNpgu/d+roSGESVIzwVOTro/WsjlZlhxvMGK41gus0qtw1pN/x9hm8CfCyB4LrfCKoUGY+wokLC7uy19Ge3JEEQgPIAIxlYCKbi/1WyZbJdTxJMhXDWmzwhwblBYKLDVcvfHFt3t7aIKD/q+JYZpUCothza8UjgK/c+3lU5G3M8EVcguiyM0ikLwwcHG1o3Qy7Xbh6FvjEm/JgcJmCuTk1NaEUCcYzyf6nVlGFtWy2XlU8TQsuBADC/tAIIkELwMsSNU6OTYIgspQ6w4IQuvFQDo4AHdIBJHSBqoAvPBgeqXZUa/G+SPomQyVHJMO8WEqKA8qDYR9ZM6IwE84iGliZC04QPrqi3DWoCI7udqLuWIIXmiqqwjsQAdOjm2JAmp4z82M1Ce3x4+mgAAAABJRU5ErkJggg==" },
            { "gothic_window", "iVBORw0KGgoAAAANSUhEUgAAABgAAAAuCAYAAAAyVNlIAAACkUlEQVR4Xu2Xv0scURDHZ48UFsEj8R+ICEa0O0L+gQgi2CkiGBAsAqbwP0ilVbpAEkIQIWBxMacBETWQ+xeuVCIc2FikUHJgYeULM7vzdt6v3bcXkRR+4XG37r7PzHxn3nIC3Oted6qHA3W13/qp8FOuoiSSKhkiHJ/vnp7pbSOjT2Dh5SxdX133HF4tNgBmbMP5enZmkb7zM1JRAXBjc2uHMv/09rOTU6PR0EFslQbwwS+ag8EgdhWFARjuS+uyVYfL3bpxCyuJrkDC0ZqL7TzrpJYApkaflrAfsopgBew5T4wBy+D4tz97jwqr8AawfUQ75JMIlstXBau0yeSzZQfDaXcNoHfwODjtTgA5NShfptyDF8vj+n7vYMgb5EEwNAD5m2Qp2D1AeHvzJN+u/C8FI4A9lpOvJgjQ3jh2ekBwAVWBN5K3Ap6c9uZxmqHVA3UDBDehERXgaLKwcdIWgrI0PIeqgEW6yfbLDOEI5eXagRXk6+vJerUmsw06acPjFCyh80/fAMBvJ4juAZ9cFI1cgccMT6GZYqYo1mPMnODGFEU02bQjtYHl2JH5ryWHQChw0Pweb/9aS7dm8KmVEbr88aFb7RyUeUyV3QAcve+KqitYVOoxjq/CJaBVAnADDYDwWMP7DaAbaEHzIUjSCZJT5JyAVN4ms8fycDl2YKMltIpFpR4z/F/OAWWsEpheHaY8D9/lv+Yoc/scqAQ6nY5jVNiiLACDbTs4Adb52HdvF/wHLYOHPGZ4CFp+kss8VokX/qX10TltfosCHj+ffEbJnYNrhw8eHFPdQDElPjtC0FKLYjyOgRdW0G/Gtowe6Dkec+c5NuNggG/NXedmv1Cp4G/T24AbWpp7Xfjf4n+rvyANcD/YO+CbAAAAAElFTkSuQmCC" },
            { "crystal_cluster", "iVBORw0KGgoAAAANSUhEUgAAACgAAAA4CAYAAACPKLr2AAACaElEQVR4Xu2ZPUgcQRSAn2IhKPjDiZtKsdFCJIWFYGGROkqwShSsFGy1leNiqWCj2CTYBUmjYKWlhaCQMkUIIlrdiXIiWJzVydtz9mZnZ9yZebPrFvvBcVvsznzz3uy8dxxATsbobO+qZ0ypCcrtTpzXXUq2ulotSv1auPCH2/h44iySTgSZ3OCX3mC9riTJgqLcZGnIqSRZMGlIgrLUilBTbS2oI8egSFoJmshRJdsoe+j6sBp5nH+TXWAVwTTJBamkHkHTOp26oOmRk6qgTTORqqBNM2EsaLqHRPhmQgcjQZSb6/qhM64WOvtRWxDl1scbDWmaklqCTG7kq1ZglMhKYxxagjwzxbG4MZ0SK+gqera8KfjecohWu/Vvv7l+6j40JTbF700uSCWPoC6qGp+ZCGL5lEkqBaldiwl8jRfnlQriTfOF7yZzWFNr6w6drWIkI4Ioh20QkrQkL8fXeF4yJMjk+Kby//WxdXR0wCrFVyqRQFCUW/75Lbg3acm3iKT4rHTlf7JCZo4ZFbkglTyCVLQ6apHK6BHsXR7J594EgA6F1iXAOmwZOccKlof/+AOWofF9etAYv1K5MZqIsbQ6C543EHp26nlNOZZSsLi5AjBMk1EhLu43LIJ3MAAeTEceiQiedOwEN9lGyQacq1LY9qPr/W2KtrDBsNR9mvxMSp8r7h/u4LZahqfaY4svmDU5BkqGzsE0UyoDIycSSnF/7wco9PRJH04SmRhLcfCSYL6hCsG/5WmIysQQJofXobdYlBShSKtkeFAM8T1eCS5E2I8XTHvSyMRiBfnjRxSkSDMZHj5iIi9AF/NWDR4RbQAAAABJRU5ErkJggg==" },
            { "crystal_spire", "iVBORw0KGgoAAAANSUhEUgAAACAAAABACAYAAAB7jnWuAAABR0lEQVR4XmNgGOqAh4P//4D5AWT5NIsT/ylxBBO5rgdZujT+JFh7l8FOskOCLAfALFcIFIK7n1xHkOUAEIBZbt2gRG4gggHJDkAOenRATiiQ5ABsQU+pI4h2ADGWwwApIcFCagQ+WP8ORQtyQiQHEB0CtAKjDhgNAZqHAKGKiqYOAFkeI9KI1xE0dQCoQAIBfI6gmQNAliNXVLgcQTMHwEDmnCi8ZRjNHICtmsYWCgQdQCgVYwP42gjojsBbGYEsj+afzbCUIZWkhufRhntwd+FzDN4GCcjyJhNImw/kCFoBrFEAs1wjEmEtrRyB4QB0y/3r9OCu2LbhEtUDAmcivLGcAYxpDQjmAlqDUQeMhsBoCIyGwGgIjIbAaAiMhsBoCIyGwGgIjIbAaAiMhsBoCIyGwGgIDHgIMGIbAyJndJQU8OXHR7i9ABH/WOdQYkwsAAAAAElFTkSuQmCC" },
            { "crystal_small", "iVBORw0KGgoAAAANSUhEUgAAABgAAAAgCAYAAAAIXrg4AAAA9klEQVR4XmNgGAXUBjwc/P+pbSYcgAyfZnHiPymWMBHrGpChS+NPgpV3Gewk2idEWQAzXCFQCO4eYi0hygJkYN2gRKynwYCgBdhcDwPE+AKvBfgMJ9YSFmL8+2D9O7gy5HggBhAMImIBrqRLNQtiRBqxWkIVC0CRDQLYLKGKBchJF90SnBYQWxzADM+cEwWPLmRLsFoAMjyafzZR8Xu04R4Y4wIYFoAMbzKBlDnEWoIPoFgAM1wjEqFl24ZLRPmEoA/QDfev04ProcQSjCC6sZwBjKkFqJJMiY4DWoBRHxAEo0FEEAz9IGJE9iOxdQAx4MuPj2CzATiXTYU2A88NAAAAAElFTkSuQmCC" },
            { "iso_peak_a", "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" },
            { "iso_peak_b", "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" },
            { "iso_peak_c", "iVBORw0KGgoAAAANSUhEUgAAAKAAAAFACAYAAAA7/HcbAAAot0lEQVR4Xu2daZAdR33AZ3Ws7vuyJVmHpdVqpdVp2fJBYjtg+QIDtiEJOaqSIiEJVXwgVVQqVTnIJ0JSfHASCAmfIWCHJMY2DmATYoiRLMm6Vrd1ru7Dp+7jpf7d85/Xb6Zn+u7pt9s/1ZT27b6Z6Zn59b+P6ZlOkkgkEolEIpFIJBKJRCKRSCQSiUQikUgkEolEIpFIJBKJRCKRSCQSiUQikUgkEolEIpFIJBKJRCKRSCQSiUQikUgkEolEIpFIJBKJRCKRSCQSiUQikUgkEolEIpFIJBKJRCKRSCQSiUQikUgkEolEIpFIJBIZTIweOb4xmI7XNkNsb3AwAfL97pNfiRIaEAXUBOUDooT6RAEjtRIF1ACi35QJ81vWvG/V78SiWIMoYKRWooCK8KIfpZHct+q3YxRUJAoYqZW2EDCUvrby6Afxjy73xiioRPAChtLXViVfniihPEELyF704PvaGo2kZYlIEbSAoaAS/ZB7V/5WMFWHkAlWwPD62rCWx/4fMSVYAUOBZoR5WsmJUVBMkALGvrbBQ3ACytS3fHX4qkS/Rsm/e1Z+JtYFKwhOwDzvXziX/eqN7c9nNTDXqMgHbNrxQmmSooTlBCUgG/1APFjGjZmSpX7NsieSjdufJ5/r7Gt7/8L5whm9o/ejRMIqESNFghIQYMVj5SM0Gsma3o9l/W2dw8Y7Kd4gI0yeMI/b7gX5xo6ZTP7WQiNJ7lj6UbIQCXON5ntWxKKYRzACYpE3bsxksrReQT5ERg98cOE8WQCQj0/TuDuWPp6lf1MfFM34t0ieIARUrW+x2O7qwOgHoHggXbl41YCMm/peJMs9K37TScRuZ4a1c+Jtg/KJo50aNCImmYSvb/1O4+Ll9zrUtjIwqT0CmkQ/xGYUBPnGjp5ElsL93Yr7vbz7JPnfrV76eLHuOMipXUAVyvra4Pe2ujqIeI65OxbFGbUKaCP62QSKxfPvHdbcpEwMjPeR89QmYFVXR/5SymIjCqKE+iLKcfeK34gNkiSpT0AtZIKMBvkR1yChWTSMyFJLBGS7OlS4f+5Xcv2DrUa+vvXbRB6VbZK0jJ/LjUZK0VAmc+S+c/fyGAW9C6grX//mqcnTX5iQ3D/3bwt+vb71O2TRlU8ECCpGw8Ckkdy9/NcHdVHsXUBCvjtD8BnkY2ElRPHy8vl+kElPP3qPZDDjVUAs7nT46rc+RVaDKAhURT3Yj6irQyYtMt+xwdpBHAW9CqjDysl/wV3tz544IthcQ7ulCeL5km+w401AnQtaJh8CEuoUtTQtc7gDHvBvxb+7fSZksEZBLwKqyPeHD7xG/BLJJyuhSn9bU0wdTGqBg3e0jBcBZQHpoI6HEqpQiISMD2x3B3xv0vg53M5u3u95Wn1w8R1u4+HNnS+rJLnA2uWf1oro7YxzAVWiny4gmEyfGsrHA+QTceHiO+QrY0ZPLH61kSSreh4hzVoQkcioERTXLhtcEjoXUBaIfmxL967l62RXTTbvfIkMSGDrUfmBC/A3XUA8WLjipbCurex5hCxv7nqZLKoeDiacCigT/T64+HZpfU9WwlVLHk3e3PlDct2qRJOJcjxAvCr5KEXNVvY8TBb425ZdUDzLqXjXsk8NmqLYmYAi+UA8QHb405c++yz5/nPPvMuV5IuP7SC/BxHhWREei+bdIxVcMOLZBETcsuu/yRJp4nhENL+fHyrxY0k9ys59gDHvPUQ7qJ/5u+zIMCJCdGQBCfceep3rQGUdzwI0GsoBUXDD9mcH/MhpJxGQ150B0sFCox6nEm8NWsytWvIIWeBnKiP9/fpt3y2VT66otUeMiA6HY2FtB8XDi2u7O3fDth+1NF4enPf3BUNARGiVrt/2PfK3RfPuJv9jxAPEdTz7NOuICbdoHgx1QesRELs62OLM1cUF+XgQCRnTQbyr19/LRsuAjKRVO2qC8sCI8ncAyjUwyhoiK3vWMRFx8IyctloHBPmgASDqsigDGhrQFVPW0FABa5cbtn+vMEwLukhoq9QeMKDHlBWLadfTll00Y2GmgfOqOtSsXbAqYF1FGQ8QD+BfuEbWINh36JfBXSsQD9MO8t3Z+3Tyxo7nBqSE1orgqrsMruF10UD9qR15Y8dz2SMBmP6tu/lVjYGANQFDBCvxVSNmutIGiTlmdUAQD+XLp2XF4oeSO3ufGpCd01YEdBn93jz/N9n1YOuGrx78UylnQEJRa9KehPqAYIMRYwFdyofMXn2WLACIJysfi0jCEMAoVxaxB2IUNBaQoPiMR9UrLgowzctXD36RO4iUT7FIvGvZ0+lXi3/rmrc2BAeJZFWiDTQJjVrBJPqNu834wr157stMMbsu+eZP78s+X7jUvPcL3RPYVQG8P7bZlfLcM+uSVw6AoNVAi7Ksy8SkJ2Xr7h8nyxc/JNq9NGt6n0o27vh3kiSTdIWOnQhoEZQPxSOdxSkgH7QIea1CGflEdM2Vi4IXL71LFpbliz+SbNv9Y+kRLzIjY9b0PsmN2PB7nUcRQkQ7AtqKfnl44rGwEdAFIOG+w/y+wYuXaP/c6FGc0TaNJFne/RHi1bY9PyHfI58NWbP0yQEdArUEdCGfSDxKsTCCog+ArgpXVIrHAcWzKWIeEHNj3/fbvnNaS0CbyIlXDopnU0QaBdcT8SDacSOeBK5FHAgSKgtoK/qZipfHtogooTzlTYXl3R/OIvi2Pa8wnyNajRCzPn9akI4eNYEsMttCZL4LLVFY4LsQFWXWKfuOC0BGkBAWG6xZ+sm2bpAoCQjRb6Jmtwuv5aiOmk7YMtVtnS6ce5d0ElVStqz7w2QBCVXW85lRfCEtIJVvtlT3AdvFgOI161I6pzwrwWR6L1q+A/UwWLbt/onyuq474EBCYPueV8iiyx1tHAWlBVSFbTnqVuJtwjYIsHUqw8I58lFQF4yIJhK2K1IC4oDId97vFx6napeFbzAiArIiSkloejuy0UiWLfo1cpsyi4gK27xjySfasi4oFBCLXlZCnoggHnZbtAukaE47jUMCRIRl+95XlZLVjhIKBcyD709GCVnx3Be1OvXH6nVoF0mDiEhl5H9/4Zw71QZRWIBERKgj7n1VWcZ2oVLAZsOjCIgIEsLwcffiUUz1W9K9tnQbbMu0rHW6QKFVbBM2IoqiYrtFQeWO6Dy0ZTxwwJYpiTx7Xmn5XAW8i8Y1vYseTDOi+335ojQCVkU/+FvV30NkaTcd6TKyc6x08thuEqSuKFjGjr0/Lfxp9ZKPt02DhCsgKxfW8RD8Wy2RT6FVWDnoVXE7bOsU1sWqQAhAVAQJeSK2A6URkNePV3fUE9V/yjh0bGv2pze2/5f2drBleuny+4Vd1SkASIgiIu0SBQt1QHy4fPTIcTSKMEwcO6vwO1dcTC8ySUcK2zWBLUQZYBZ25M5lT5AfL1/5QGbVAmzLlKW3i0Yi+N8lvT33JDt28V+uRPbdSJId+4rFcqhwGyHsRUeIfJ4A+XhpAPICiESE6DduzJQs5ZilRowYm1zRlJBNR5NG0tv1QDZmcce+/0k/u6C6EULTkSSbdz3vYudWaSmCSRHrUbQ8vKjHwr71FIsd7CMrm8q1AFP/q5r+VeZvO3bzIxEAEoCEsNji8PHtdNs999raZO1kAtYlH0gnEq8KXv0HOUzqfm6bDCghr49yadcDZIG/gYim/ZitmVHcL9oOtBTB1YHdPlCZH5XW8Uz3jX1kKkCXzOWrenVBVUDEvjQaws+qHEmjHzJ65Hi4GaC6meAgAkL0m+Cp6MUWJIiH8rkAGgTjxkx2sekCNAqKs9DSrvvJuk0R6Wd9xPsMHeM7IbKw4mmjcL7L5MvfsRjROSa5cuWCdpJ0aIr4M7I6fi7jyHH6/msWOBWjRk5ILl3mvzO7XRjmI/qxRa0ZCgYqYb7djqRD+XacqoitBpqnOQScRUBWOpdFLY9Dx7eVn1vOdRvROTa54qkuyEMUAauK91EjxieXrrRvXVB5OJYM9iJesdiRaUlWw9+CzHZF3xF+QbQB5u99UDw3kkLjg0sbPyySRkDzcH7pMm1Njho5liwylXIXHK6KfhWM7ByTXL5qVhe0OSJmycJfTfr2/0yqIWVzv74xjoAgHixN8VwiEULKBhqkVG2Btk4l9uEp5FS14tmO8lEj+RPztAPadUA24oXC4WMVdT8JoC5Gij6JlmnEDsoC+ot2riivbkCXjLhB4IcjJ4pdLy3kDqNdGyPSRTBb1NaGqHS0QW4f2BgQ7psIIUqgyt9FyGwrfKQEDCXqVQ0QkG58CK4bREF2P9AYwM/QKKhKQ91AFGw3SgXEOh5AW7X1wKZj5/7/NU4EzC0MS3W04gMyQhrK0iETk2S+Q+58CBpTm/pe5G5r5/7Xst+3A4U6YCiNC146UAAAfkbyN+pZcFpYBGfP3Lzzh4WZNBFye66kSwb3ixKy6YArv+ut15KeBb9i9drzprZdvfSxZHPfi2Q/8DMC+961/zWr+3dJJmAo4gFY5POoFIBBNB8xilg2rasINh2shESAt6gAOiIezTU+4DjK5lRG8Tb3QUSnIsJdJ9zv1j1U0JAhAlZdcF+waZAp8vGiH8l1PBenhK3uZGdFzM8tLENLBEz31bPgQ+mq1fsug808pRN6M5tevYRGQBSxuf/wIXXAkSPGJA142quGBcSD/ValoUmxBoW/EU0LW7UNECc/t/CIztEardpydr31c6EN8B2MeLIzybOAiLDI7CsUlPsBbXE5HQIF4ukCQ9SVZzkXBKVVPY84uYsoE5VUpKu6/QaR/PKV4pN7IeJdQBPx8iOQdKaFVSkUO4eXN0ZMwAglI6UuW/e8VDJTaFh4E9BEPB5HTmzXnAhbRUE1ZAcFLF5AJ+IBEfHn/hN9ajurYP227xL52mGeYecC2hXPnTxlQF2wrEvGFJRv91u/SMaOnqi4ueK5gJnhAZRv7fJPw++CnsrBmYB2xWsTNPPHmNET1VfN7Ws9Z2Z49Y36x4mAIJ9J40JEVcezGHVLaBS8KN60R/AoqmaGVz9S/0jdC1bFpXymKL6XKPu+K46e1K370Q6o6pnh6d9DnlfOWECIdljcuqdhGP1MkLmLq/Mdc2Rmhg8VoyH5l69cTEaOgA5bwF3A39JHB4nWCemSuWY2ZN8lGAk3bH+20OiAv/F+HwJaERDEA5ryOSYNLEc5z8eqoxOl0nUEq6pu+ejJnerJFxB6kZtHWkCQzrt4gUFvz1mkokL6uQd+zh+SlVGuO29mePhdiHVBYSs4BOl2H/hFy8TV4SJfDek/UR79Vk35q+TpL8BE3b9omT2eRfRcetXM8CFRGgEx4kEx662o5QDpWHz7vcrFWz4+IDCBIZ3EUO9fZ+cokiH4A1rNAflYPvcg7IuCM4wCvFnjRYCUoUXBgoBsxKtbPKC1kaNay2oUJkk0njuukZAMsfvA/xWu954Dr5NFlMyq6Ad89VufIv/TKEjFg2XMKPoZoNPTNlIRVc5LWJAiGJJ/5crFZMSI0WSRL0jsA+kA2HQInxAroWrmJpPJpOH8dKdReU8qInzunn8PScmeg/TFlfhZlnz0Q7742I7SohhEtDlZt29IBET56gTSwGYCE1Tmq8siYjZTkpjte1/OvkTEu/3eVEQaibrn300WEJHKWFYhaFImH8IWxXlAQpywW8SdvU8FVQyTCAjRpi7YiMdj6BBhO4kgPzsnP77jrOYgYnOG8yIb+/4j/WXrdrpvv4cMrGVZNP9u8nHPwV+S/+Fz/8ldhY2uztX7ygAJjyffJn+uGnlDpqZNEjJfcujIXV0HiMSTRSXa0QtXDUxOA9/BqVNxsppNqXg40qRz+Ojk6jW5+8Mo4t6Dv7Q3rVnFgWTVCxSxu1XENUufTDb2fT+IUTJUQFGb3iJXrl4iWxvROYputWLfQ4cOL92zqniqsLMkwXx4IF5hGyKbc+Tn1MNjcIVJPdcXXiMgyJeJp4mxeAqZbdPO/ySp5MvXSDqHj0quXqMZSgVsHPma5DFkEaXvhOgC0hWingS86Of7wsHMk2LkukD6T+40zzwtyO2XbQBB3RaWjX3fD2a4vjMBUTyIeFpRL71Nlc1V12g0Z2/SGVOlCU5/yuvAhTlKoC6IKlQ5YXsyb3X9EtKAggUjegid0tYFNBYvBecPgRmTymZN0kHnwq1e8gmysBcMttOrMKu5r+K2DGhE4WTj8B04ljuWfrJ2Ca0JyBazWhGPAbZlW7wmOgrSdVonAKS/Y+cnKdty/6li1wvwRw8W76ZII1kKgHgoX2HbCvVhVxgLyEY8W8DrJfQ1cXWXlgIS5oHGCKUs1UVWT/lrcquNJ+GXPvssWeG5Z8ynYBDVY+ueYV27FazTsJBhiGTHc53wJCzrYTzG6Xj2CbTkua34QNCKgNidYlrU1oJk0aX6vc5hGAXFrJ765ZYBB3ctXydeKYfsWJ6qeYNxG3XOLSwtIEY8wJV4PqKf7aKd3V4eXvQD+XjoSCgLChZCqzdPKmD5ZaHiNZIRnSM1XtajernbG+iSYeEdfV2AhFWRrupvLimNgFeuXk6jHYjnHhr9VIVV+T4FpmIwn46hYr9sEe+Imdc/o32qVvd8vNn1Ih6k4xwiIO90dnaOVLq8Kir4jgzsa37hLfjsdAy22Xf4DXJ8/ad22940oX/zVNJ6Xtf1D+TK7dj3U+WMu7rniTRt9RuYRcCrVy+TZaCAb/UHeC+8ZCcKxLlBbOBzmgfQB+YexpnZVYLAqp4nCt+H3/muJxIBQTyIeLDUgeyYPxmEMzflrtLShfeTBSRUmpKh4mofIx3P1X2COn19G7b9qKX1/HDXP5JTgjOzN6sX1eB6IUAErEs8lN8GQvGyQoffgQGv2sX52WS7OMq+5wKQjweVicqO1YuqCuKkS0+QIpxdj/3+qp6PeY2C0t0wtsHiXuZ90FXIiidL/iXoqhzs36y6ilPY6sWkS613cR7u+ien+5bBu4BY1zSNusXZOe1iKqIrVItubHChiPkn7nj4jILeBMSIx9Y1h3QMVX4xOkY81RerN1GpqjeSJQthzg+6Dp0bhL/+lt0vkMWETWf/MludvQ/8jVfpsyVliF4uD5npQ7O/xl0doiBvfV84F9BWxAPwvYMuX//2yKJvlJ57kBFmIoKFZctuOh/HhLEzK68b2x1UBkiIIoJ4IvlkmHy5emDtI4u+njueF5KViz/qpS7o7JmQq9eukIPqHD6CHlxu6I/sbTf2ZZc2xKsagTTlyifpw+DPfCP54Z4/5l5bnAQGJIRnRQB8UKlMBp1JgGyIB4jkQ0DCl/f+iXEUV0V7NEwZIB5Il4mnie9X/IJ8LI92l0sIsLMRQd8ZL/rxxGstZtdJi4brfXzdF0jxDLLYBqoQosxkG2tFMIiH8tkAop2NiFekvH+uWEEX1xdXdNNZith6FFtPraqrfv2VtcL6W75+BhwfBs8Gi9Mmfgi1ikaycvHjzothYwFZ8WSjXlnx6+9Nq61MufIk90o82v3PUnlp/JhbyffYqO0m8/gjX891hbaAOuLxYKWr46KVyYfISuj6xex5ZIc16gJVDNhH57DxTqOgsoBs40I24rFg9PNdx0PYuxci+VgJRRNV+8881UUw1GFNi2BY3+VsToCygDrStdJIo4XOZICy9R5/420O9W/RDTLOgIwFrXnZ6C0C6rmuBikIBcSi1gYYPet872DlEOYqqscWtA1Vd1JcilZG6XhAFG/48BFkMYk9uG6t4qXA203pG07NOXTMb/Rj68tlU7JC9GNb86pD/bFVn8eVnIUIeC3tQEbxbDF0yFBbm1KCfbk6AG83pW84VZXQRhbU2wbOxcJmYJhnDiSEBeunZXVaWQlxO8u7H+XWeV2QPRMC4sEyfHinQh+Tygn1i+gd1yChCT6jH/c93eRVwfeRBSY7JJfClEaSPNb9TdFQRqsQAa9du0rEo/LZ58Kls0qqqmid/y6Kx75umL027PdV8D14Hd/VLQNIaIOpV58ijZfHFn+Tu7nlix613hght+Jcicfy/oWTybgxt9g4T1zkX3ipGyp015NH7QXxrtPjevsUYSvYFIh++FIckBAWmyi/W7oiBFaOtWPWO3xsq81DEFYXfJAf7v/Y4n8piYKPWI2CzgVkYUWU7sov6fLPxMPXv4luDVjEpIrArltWXajaPlLV06k6aLVsuD9IWLUfG3gVEAER3794KoFFFfPXvzWSx3v+VeMuAV3v0HHz6Kcctbm4VqNc9WWLHrYWBZ0KCCOeqxg3eoa0f+biUaZd+zSpaD/e8y3pfbPrff7DG5TWY7EjXooD/7iR03EHvDMBoWVtA1viWUVU3HP+TuZAka0uVG1fkzPD6SvfAHa4/9de6tXcoh2sCwjiwVL1AiO4ryiKfi7Eg7cK6NwlyFfQP/+RN6TOvo8XOqkAEqKIL+76A7KozuaELOuyUwxTATVydNk6w4cNJwsPEE8knwvxAJCPh+guQVkFvUpCFy/tzMMbnVMF+/0Xdn225bPsevl92sB4SP6169dIOljpeANOZcTTfqF5ILh6aacsp4d/L/vqc8+sI6LJkF8PimWcXKeK3q51yY59PzKa8EZbQJ54ZVTJ19Yvu0ypWzwesvLlgfXYmZ0AGRl1Ua4DsuKVFbX5MU/jRk8v3F9uFlM+3jvY7NVX7SNDeOvZfDG7OrZ6I8u3s2j+WrJUPX/S2/WQUZdMNl2riOvXryXDhg0nS9VNmiFDhrb8fezo6YXv48uQgKpthY6rN8VKUcOJ23toPY2I80BKOwgjIIiH8pnCvh0hJE4N+7csOWwXxQ92/r4gme6jUDH6UOrYc9e8tWQBEWHBNCxdqB8FS+uAIB0AEU8WiH486n79mwxNCddJiFc/+w6tT7rm3VVLQpr7bST7Dm0wSkdBQB3xyqQD6nzvIMAW96Uwr0v4Qd/vSV9UX6Ugr+QACeDiA3WJiPvGdOjQIqBJUYvRL5RiNh91Z68+S87Pxq0/Jl0Uz6ei7T9MO5UXzr2Te/42nP7z7Pew3j/+ZI3OeTai7E1idYrHAuno208nyVaF1AFtRD32JUSmr14zQeZlSCgfigfyoYhV+JLP5HXJJtGoDkgEHDYM31Cvx/Xr10tfQuQL0cuQmvALzoVzIbI1kv2HN6Zi+o90KnVleGUHD8hMKGFZVA8J7Y5oFvNnhc2w+U4aKmKSiegrmkvVVSVpB/EQYTdMqGDEA1xkABARZXQFOyuBS9GheiFTxagD4wgoGvNnm0JRq0hJyVWO8gpiWo5Be/vybfBmRqJVDNcZSwVjAX1hKl4T+QtnG3vHoE9I8gFGAvqIfiFcNFNCPYY6G1yIkYCuYwl9UJ6+4tf1vlxhs4HEUtYKVmHBnDvouW00kreObMo++0RbwA7B8x66uHo1iM8i2PQVdnUAMoKEAIrpA20BXcQkfEMDxU3Mc7NVSqhFrSwons9oqCVgR4e93ht8eMnlq0FMkBV2IFQXEFZE1xGRjgdU6Aq4ceOGlVd5sOJ5RdaojOoVWt+ro7xxA9zva8Gc1SR9zaKZfraJdAQE8YChQ81es1abeJJCyeL6hU4i3OvX5PZMRDoPHn62gVBAW+IBrXW89oNNv48XOlXi08CU22+jEfAAiph+NqFSQJDPZsSr/aLByTv6Jjlf829bJX3e6o/aFPZh/wNHNye3KxyDTXC/kAYSEQ3SURCQlc5EvhAvGhVvJfn/YCYi/VxGKFE7nw646JiZTAQwoSkizdQ6ZALaKmpDE68s6jZF3JL9zKPuqF1V18wLUKeIuw/+TMe/poBK0Y7Tai48J6zQsrYNpCV7ZDSfjlzdaf7slaTL8WA63QL5XDNVdc31b75USB1mpmb1ov5jkEXYCBGh8oC6S+SeVwb4tff5s1eQvzZFpJ/rQDfqoojkOASRPRS0BcQoU/5wuh9sZ4CmiFvpzx4iue1jAEBGkBB/DhUtAeGEiR5Qd03+ORbZXgnZ782bvUL6u7poZWLZAwAJ0+oEiYYBVC14ZNM0qDzqrPKssCvwLQ3tCIjXUk9VQv2RdBrV6Xq0iqG+DfE6emhFwLoweWy0iUIIsTwkQjdqs6ilvghE9oP99DXD8HPdtJWAIUReHWw89moTVrxD/VtrFVFTQNN8KAc87kkfGbWIn6QT3Ihn9wDmzV5OJKQRcbnFEy2H5atrDkgHgHjW5SNFqt0LyMONeO5A8Q71b/MuYTACsuK1K+wr7JzhMP/Mm7WctDUOHdtGIyJ8doz0+wFZOiwmKnzxxFccqwqmb5iQwUcEnztrGUkKioifXVBrBHRSx/NI+JnHDBTv8LHtZEMuRJQW8OaNmyQRQ4aaDcd3XccTI45oIga6eHlY8UBGmyIKp2kA8WAZMqSDLKa3plw1LmRRnZGCBcRrLW4HH/moaIownGXiaYIXLRSOHN9BFhVCEY9GXnoXgxaLLu5oyG1z7qxekoZmOvTgFsE3bzZotCtB9iEmdnCr7Dq2wXGOyJyZS9MfG8mR433M53JcdAepwBb5ODZizkwQgGYk+LkOcL+YDh24EbBKPhHsBVcaY+gISENZOkBGkBCWEBFFXhAAJVCN6jYxyQAkAooingy2RlTbQOVZFoyIZdGwjsidP5etaeA3omhmwoiIUT58OmAWo5GdE5RSyj6YrnKxXSKTAWbNWCxMAkZDFPPYqd3CdWzh6hh8sP/I62QeaNV9SXfD5JE5Wb6QzQQy0ey2W5eQZIOI+LMPZI9BBjaqA816b3hoC1h3/Y7NAC7S4kM+vWOQ78ecM5NmJmgtHzm+k/kcDtoC1kVIkVcXk2PQfUIAMhRICPjIXLK0jYAmF62JfPRwgZ1j0AfFO3oiHBFTAVUvjOr39bmR3gIcmt0C9LdvW2D9zkVVQYeQRAw2AhbFM8e3um4inr2juO3WHnJSmxGRfvZJ7cOxeIB8zYhnE52Lp75Ou0VtFJHKuKvls2uCiYDsRXMjn+UnjDi4iNp51LODGrNv7SESAvCza2oX0MdFc43fY3CtIIhHO+z7MxHFHfi6aAlo4xTkxxfa2KZv/IqX4vFEzb4FRdyd/WwbaQEbN5PExquhbQ1s1UFnODvvepPxkUOHZINzPTpRC5mIJ+ltSfxsAykBbciXv2jtSJ2ZBwEJbAqgggsRSwVkpStEPoXueBhpA9gYTW2DYyf3kM3MuqVbenMhZR5IN0YilWOwCe7XRjoKAoJ4gGlx2yJejbQMNWs0klkzFpHUZCKmn8vAxxFUMp0L2ONAAeAY6pKQzcR4LnXIngkB8UjU62iQpfLhiQrgROHJMhnYagqbDh4gXibjqb2luwvhGLISJAcrn4kEpphkgiwCEukMCCnilV2wMkBElFAUEX1QmYFLqj/kGCAiCiJ6aEg1QkQRT/WCu0Am6lZlsZlYNKfRED/7xDQTt5t8gLaAMhfcB2oXTRzlZ87oIsk+noroowhWOQbxEbQCx1FHZpJFS0Abz5CY4joDoIgnz+w3TWopKuI1UVMQjgMzEx5TSGgJOIQ0XdROhC1upq30OtNgiuvMk6cZ1feRP4UkopaAdULF00Sh/9IFehHPHiGJh2gJ6DP22bgLg+ilW28tltaobVh6mCcn4/jpNCJOp/XeOghyPCC5RJY6xE0xvd5sBjLdFlXXxlYot05fSP5HEfGzT7QioGtsRr06YDOP6R0lH6B4J07TBpdPETWfCVF+/liIn4tmL3qU0c6ZhxXRl4QmVXorZLcAh5jffw4B9xEPMpHb5dbpC8g+aESU3ZcetQlYh3iq7waUaTRj5B6IUBGT5MTpt5wdnnwdsJG62gGjFvSLskaDFt/ZvWf9TWlgZ2d+qgt8DE69NrdMW5Dt9+SZt8hnW4gjIIgHC4gHiyYgHizZaJsaOHnmgPpembCpNGJIJ9xKrAMCyBeLssWn/PdumXZ7SRr0KBfQknhIneIBID89eQeURQwh85geg03gPCJamZqhWARbiHZ4slqK2ppojbqN5JZp89OUNJKTZw4yn/ng+nWSr7agAHjxWSF8g5lal2YEZCOeASFFi7w8+YJmxrT5wsLHdJykCax4vHTAxc/LWAcmGSAdET0w6nhIaV1TUNU5deZgsXpVA2wmLsI/CIjszeqF4ECd/F0PWgQrNi5a2pLQqoXR1OmIajvtTE2YtOikY8bU+cmpswfJ/3VQ6CHg6VdxYJhuqFoAdR2HClRA1bZ9B8wXkt4NMRzKb4VcJihHrOWMqfOyoWanzh5KHNz04YPHYGGgG4oHmSl0EeX7AVtoRrxayaoOYrF0ABlPnaMX0QlsJpY+BvljpZkpSaM6/Tk0xP2AIcJ2ijvHQX0KxCMRD/tWVfahDopIZTykvgGHZGOb3Z4CC2ArHVCssyIwlEn1n1XYjKN5DKY0o2IYImoWwR7xGu0cYfEYbI0HnD51bhYN4ee6CF9Am5FCvvpkB4viuQDFO332MNl8HSKGJ2DgF00Kl8fgIBNNn5JGwEaSnD53uPnZA+EI6PKiMbVA52DLvE0BGUFCEhFRTIfUL6AX8SgOggfjtvndJDmcHkUq3hzyf1NE+tkFekPyrZyDoenx3PBghwGVnfTsMdxwbLj/0zQtE/FI9rNtlPoBO6wETLhosIB4qXzeUOlswu/yqPMY/IMiAmfOHbGaAKGAIB2K10hgxm5d6r9oZ84dVb8P30IIxwAC6GQkO+tMm3IbkZCKyG5Tj9I6YJV0KiVwR1pMNbxHu1YgHdMm35acOX+U/AF+lgGONbhjgIykcAy2wXMH6ZA9j2UUBLQT7cK6aCA/XZJkaioeioifywD5Qsg8AKYjE0AxM9kmnw4dmi+oxIExRsVsOOIBRXmasXvq5NnkO2fPH81+5hGCfGwa2DsheAzNzESPyTeQjuOn6QSIqhABQb6BIh5bXMrI0xSxn5w7/FwnbMZROQaaofqDOAZZ0nfDqDYumpEE5TUV2BTTCB6CiCiejHRlwHG0k4TaHdGhiKcWwcXNp6mTZ2WRhCJexxTTzJMnhMwki5aANopsGyhnAgWXpk6iIp55m96WcoXyuVQYvY7HAOucfftY83NA0CJY4aBoyFEtsu3BRgvVYl/BP+coZx7DeDxl0ixy/OfePkZ+DgWtCFgHtoupOjDJPLYA+UBCIAQRgxfQrnj1xMDQjmHKpJlEwKaI9HMdBCugbhEVEqEfA4pYJ8J7wb7Be8+q9buQaOdjOPf2ca+nUisCKjdaJBjSMZx862bjmsS39dBJt9Y6SVjHoMLkibdmEsLPrgkiAoJ8IJ5L+VyCmWegAOLBcv6dE84PqVYBfUQ9l0D6MfMMRDACgoiuZJQugl2caP8Rz14r2MX5CBW2KAYRbRbNwghoK5eHUEydf+ek0TXGc+G6rlqNnYGluoNaJ0+8hYmI1gak8iPDkI7O5GbjKud8yE/TEEoxC+mYRE4elRB+VsV/xG4FzyUeA8hQB7hfSIdpGgpFMEhHc/jVEvnkCEU8ICsuG0kyaQK9aG+jiOnnkGHPJYQKzDwmmckGkA5ID55LHTIBWfFMCEU8Nh3NyNWM9JMmzKAivptGxPRzSHB7B5j79tkxZJmJHpNvIB2nzr2ntVsiYHlRW0axyMZt8Itsf6hmpKaIp7KfW7HXcJHF5BiAEDNTGURAU2nUBbaP6kXLIxbRPTaPoV1ElO6G4RFS1JPLROJoNmnCdNJCfPvd0+6Ny2H3GKB6cSoVEY4pTIyma5U7YW7QaSyJ9WsyMb1o59+hz4q4QCfi6RwDZiY8ppDQioAqJ8EFQzs6kxvc7iH7uDhWTL+vY0Dx3kmjekgiaglYB3DRALho2hfOhU0KsMegjcExTBxPi+JMxPRznQQvoJWLlmFw9QwI7Rgmjp9GRXyP1nPxcx3oTdPggaFDRtCId/OKh71VoPq8DEMwx1BCU8QztYkYXAR0edF8xb92O4YJWUQ8k/3si2AEhIsG0c5txPOjYLsew4TxU0kX1LvvnSX+0c9u+X/FDd0Dz9mapAAAAABJRU5ErkJggg==" },
            { "portal_ring", "iVBORw0KGgoAAAANSUhEUgAAAEAAAAAgCAYAAACinX6EAAACCklEQVR4Xu2ZvVEDMRBGDUMFVEDCwBBcQkIDRJC6CEiogIgKnEARTk1EAyQkDhgYEiqgBRgds55lb38lnQ84vxRz2u9Jt5bkyWTkbPWdf3Hx8lkyxvndYa817pQUR+HC7k13i4ZYTLoCa0opEkADc2Hf5x9FArhnUiklQsLLSwvNhX18WF5JBm7eprP0t+v9ufiZk9Om/QwGS6FjRmW4BeDgUgFntwdtnVqgEkDY/eXr6jFSLV4RpgAuOLauzfA6wCsEZOD6LBGqAAhPHzx0aAmQQevVJLAC6KyD0ZLgzfFR513WWD49i33BAouwVkNHADfrOcFp4Gig3P/HjTWJsFbDDwFaeE/HxkVHA1vkPtuSIApIS8c787nF5ZAzFkiA1wH3hJUAPPs54WvPuAWI8I4rSdhOA9Gl7yVaRE0geLS5Qk+AzK0AjHf2hwwPRCSk15nbqXYEYFLjg+b3F/HUrx6G+trSrgtP/eoKGAMdAalJcCcwSuT964tIH8L7AUwrAL4XuSahMaSESHja5HHm0W+ExCb4/X3ZzGA3qG2F8UrInRkL7w6Q1iktfeDfHYYw1jkgsTkOa0tvtBcimMiVmNYnasA9v9crMUtEouR+MFcYF5rWYt0Fik3Qoua1uIdfcy3OockAopsriufHFu9sc5jX4hGokETpT2OcwJLAlKoCPKskSs2wGxi+ADsGv7kZP/lEAAAAAElFTkSuQmCC" },
            { "crystal_shard", "iVBORw0KGgoAAAANSUhEUgAAAAYAAAAICAYAAADaxo44AAAAPUlEQVR4XmNgQAJbi278h3GZYAyYIIyGS4CAVpIQXD9YAtkIGB8s4d2nwYhsF4iPYtS1ee+Q5REAq6vQAQCAlBcFw05mPAAAAABJRU5ErkJggg==" },
            { "sparkle", "iVBORw0KGgoAAAANSUhEUgAAAAcAAAAHCAYAAADEUlfTAAAAMElEQVR4XmNgQAL/36z6j8xnQuagA0aYwP9fD+G6GNnkweIs6EaBAEwMr04UQJKDAHFIFlvCPnMdAAAAAElFTkSuQmCC" }
        };
    }
}
