using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using CrownCatacombs.Stage;

namespace CrownCatacombs.EditorTools
{
    // Membangun stage 2 (Shadow Fortress) dari Stage2Layout.json.
    // Sistem koordinat sama dengan DungeonStageBuilder (stage 1):
    //   c = ke arah tenggara (kanan-bawah), r = ke arah barat daya (kiri-bawah).
    //   Dinding NW ada di c = -1, dinding NE di r = -1, dinding SW di r = N, dinding SE di c = N.
    // Builder ini berdiri sendiri: tidak mengubah DungeonStageBuilder, tidak menyentuh root "Stage1_AncientTemple",
    // dan semua hasil generate disimpan di Assets/Dungeon/Generated/Stage2.
    // DTO bersama (CellDto, PillarDto, ChestDto, TorchDto, PropDto, DaisDto, RitualDto, DoorDto) dipakai ulang dari DungeonStageBuilder.cs.
    public static class DungeonStage2Builder
    {
        // ---------- Struktur data JSON tambahan untuk stage 2 ----------
        [Serializable] public class WallMountDto { public string wall; public float pos; }
        [Serializable] public class SpikeTrapDto { public int c; public int r; public int damage; }
        [Serializable] public class AreaDto { public int c0; public int c1; public int r0; public int r1; }

        [Serializable]
        public class Stage2LayoutDto
        {
            // Field yang sama persis dengan LayoutDto (stage 1)
            public int gridSize;
            public int minEnemies;
            public int maxEnemies;
            public int chestsActive;
            public DaisDto dais;                 // boleh null: stage 2 tidak memakai panggung
            public RitualDto ritual;             // size = 0 dan radius = 0 berarti tidak ada lingkaran ritual
            public PillarDto[] pillars;
            public CellDto[] decor;
            public int[] alcoveRows;
            public int[] gateRows;
            public DoorDto exitDoor;
            public DoorDto entrance;
            public CellDto playerSpawn;
            public CellDto[] enemySpawns;
            public ChestDto[] chestSpots;
            public TorchDto[] torches;

            // Tambahan stage 2
            public PropDto[] props;              // properti di lantai ruangan (rak senjata, guci, dll.)
            public WallMountDto[] banners;       // panji di dinding NW / NE
            public SpikeTrapDto[] spikeTraps;    // jebakan duri (trigger, memanggil TakeDamage di Player)
            public AreaDto centerPath;           // jalur karpet tengah (rata lantai, bisa diinjak)
        }

        const string LayoutPath = "Assets/Dungeon/Stage2/Stage2Layout.json";
        const string GenDir = "Assets/Dungeon/Generated/Stage2";
        const string ArtDir = "Assets/Dungeon/Art/Stage2";            // art khusus stage 2 (diutamakan)
        const string ArtFallbackDir = "Assets/Dungeon/Art/Stage1";    // dipakai kalau file dengan nama sama belum ada di Stage2
        const string RootName = "Stage2_ShadowFortress";
        const string Stage1RootName = "Stage1_AncientTemple";
        const int PxW = 64;                                           // lebar sprite satu petak (px) = 1 unit
        const int BrokenWallPercent = 6;                              // benteng lebih utuh daripada kuil stage 1

        // Suasana Shadow Fortress: gelap, dingin, api obor kebiruan.
        const float GlobalIntensity = 0.22f;
        static readonly Color GlobalColor = new Color(0.30f, 0.27f, 0.55f);
        const float TorchIntensity = 1.0f;
        const float TorchRadius = 3.8f;
        static readonly Color TorchColor = new Color(0.45f, 0.62f, 1f);
        static readonly Color TorchSpriteTint = new Color(0.72f, 0.82f, 1f);
        static readonly Color CameraBg = new Color(0.035f, 0.035f, 0.06f);

        static int N;

        // Sprite placeholder hasil generate
        static Sprite sFloorA, sFloorB, sCarpetA, sCarpetB, sRitual;
        static Sprite sWallTall, sWallAlcove, sWallGate, sWallLow;
        static Sprite sDais, sDaisStatue, sPillarShort, sPillarTall, sDecor, sProp;
        static Sprite sDoorExit, sDoorGate, sEnemy, sChest, sKey, sTorch, sBanner, sSpike;
        static Sprite sCoffin;                                        // peti mati memanjang 2 petak
        const int CoffinW = 96, CoffinH = 80, CoffinFloorY = 26;      // ukuran sprite peti; CoffinFloorY = titik lantai (px dari bawah)
        static Material litMat;

        // Sprite dari art (null = pakai placeholder)
        static bool artTorchLoaded;
        static int ritualN = 4;
        static Sprite[] artFloors, artDecor;
        static Sprite[,] artRitual;
        static Sprite artWallBroken, artBanner, artSpikeDown;
        static Sprite artDoorClosedL, artDoorClosedR, artDoorOpenL, artDoorOpenR;
        static readonly Dictionary<string, Sprite> propSprites = new Dictionary<string, Sprite>();
        static readonly List<string> artFromStage1 = new List<string>();
        static readonly float[] FloorWeights = { 0.38f, 0.32f, 0.14f, 0.10f, 0.06f };

        // Tipe properti baru stage 2 yang belum punya art: dipetakan ke art stage 1 yang ada sebagai placeholder.
        static readonly Dictionary<string, string[]> PropAliases = new Dictionary<string, string[]>
        {
            { "weapon_rack", new[] { "altar_l", "altar_r", "urn_a" } },
            { "weapon_rack_r", new[] { "altar_r", "altar_l", "urn_b" } },
            { "barrel", new[] { "urn_a", "urn_b" } },
            { "crate", new[] { "urn_b", "urn_a" } },
        };

        // ---------- Konversi koordinat (sama dengan stage 1) ----------

        static Vector3Int ToCell(int c, int r)
        {
            return new Vector3Int(N - 1 - r, N - 1 - c, 0);
        }

        static Vector3 FloorToWorld(float c, float r)
        {
            float xf = N - r;
            float yf = N - c;
            return new Vector3((xf - yf) * 0.5f, (xf + yf) * 0.25f, 0f);
        }

        static Vector3 CellCenter(int c, int r)
        {
            return FloorToWorld(c + 0.5f, r + 0.5f);
        }

        static T[] Arr<T>(T[] a)
        {
            return a ?? new T[0];
        }

        static bool InGrid(int c, int r)
        {
            return c >= 0 && c < N && r >= 0 && r < N;
        }

        // JsonUtility tidak mengenal null untuk class: "dais": null tetap menghasilkan objek kosong (semua 0).
        // Karena itu panggung dianggap ada hanya kalau ukurannya minimal 2 x 2 petak.
        static bool HasDais(DaisDto d)
        {
            return d != null && d.c1 > d.c0 && d.r1 > d.r0;
        }

        static bool HasRitual(RitualDto rt)
        {
            return rt != null && (rt.size > 0 || rt.radius > 0f);
        }

        static bool InArea(AreaDto a, int c, int r)
        {
            if (a == null || a.c1 < a.c0 || a.r1 < a.r0) return false;
            if (a.c0 == 0 && a.c1 == 0 && a.r0 == 0 && a.r1 == 0) return false;   // objek kosong dari JsonUtility
            return c >= a.c0 && c <= a.c1 && r >= a.r0 && r <= a.r1;
        }

        // ---------- Menu ----------

        [MenuItem("Tools/Dungeon/Build Stage 2 (Shadow Fortress)")]
        public static void BuildStage2()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (json == null)
            {
                Debug.LogError("File layout tidak ditemukan: " + LayoutPath);
                return;
            }
            Stage2LayoutDto layout;
            try
            {
                layout = JsonUtility.FromJson<Stage2LayoutDto>(json.text);
            }
            catch (Exception ex)
            {
                Debug.LogError("Stage2Layout.json tidak bisa dibaca: " + ex.Message);
                return;
            }
            if (layout == null || layout.gridSize <= 0 || layout.exitDoor == null || layout.entrance == null || layout.playerSpawn == null)
            {
                Debug.LogError("Stage2Layout.json tidak lengkap (gridSize, exitDoor, entrance, dan playerSpawn wajib diisi).");
                return;
            }
            N = layout.gridSize;

            if (GameObject.Find(Stage1RootName) != null)
                Debug.LogWarning("Scene ini juga berisi '" + Stage1RootName + "'. Objek itu tidak disentuh, tapi sebaiknya Stage 2 dibangun di scene Stage2_ShadowFortress.unity.");

            Directory.CreateDirectory(GenDir);
            AssetDatabase.Refresh();

            litMat = FindLitMaterial();
            if (litMat == null)
                Debug.LogWarning("Material Sprite-Lit-Default tidak ditemukan. URP kemungkinan belum terpasang, jadi cahaya 2D tidak akan bekerja.");

            GenerateSprites();
            ritualN = (layout.ritual != null && layout.ritual.size > 0) ? layout.ritual.size : 4;
            LoadArt(HasRitual(layout.ritual));

            // Hanya root stage 2 lama yang dihapus.
            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var root = new GameObject(RootName);

            // Grid isometric
            var gridGO = new GameObject("Grid");
            gridGO.transform.SetParent(root.transform, false);
            var grid = gridGO.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);

            // Lantai di order -1 supaya jebakan duri (order 0) selalu tergambar di atas lantai tapi di bawah karakter (order 1+).
            var floor = MakeTilemap(gridGO.transform, "Floor", -1, false, false);
            var solid = MakeTilemap(gridGO.transform, "Solid (walls, props)", 1, true, true);

            var tFloorA = MakeTile("FloorA", sFloorA, false);
            var tFloorB = MakeTile("FloorB", sFloorB, false);
            var tCarpetA = MakeTile("CarpetA", sCarpetA, false);
            var tCarpetB = MakeTile("CarpetB", sCarpetB, false);
            var tRitual = MakeTile("Ritual", sRitual, false);
            var tWallTall = MakeTile("WallTall", sWallTall, true);
            var tWallAlcove = MakeTile("WallAlcove", sWallAlcove, true);
            var tWallGate = MakeTile("WallGate", sWallGate, true);
            var tWallLow = MakeTile("WallLow", sWallLow, true);
            var tPillarShort = MakeTile("PillarShort", sPillarShort, true);
            var tPillarTall = MakeTile("PillarTall", sPillarTall, true);
            var tDecor = MakeTile("Decor", sDecor, true);
            var tWallBroken = artWallBroken != null ? MakeTile("WallBroken", artWallBroken, true) : tWallTall;
            var tFloorVar = new Tile[artFloors.Length];
            for (int i = 0; i < artFloors.Length; i++) tFloorVar[i] = MakeTile("FloorVar" + i, artFloors[i], false);
            var tDecorVar = new Tile[artDecor.Length];
            for (int i = 0; i < artDecor.Length; i++) tDecorVar[i] = MakeTile("DecorVar" + i, artDecor[i], true);

            bool hasRitual = HasRitual(layout.ritual);
            var ritualMin = hasRitual ? RitualMin(layout.ritual) : Vector2Int.zero;

            // ---------- Lantai (+ karpet tengah, + ritual kalau ada) ----------
            for (int c = 0; c < N; c++)
            {
                for (int r = 0; r < N; r++)
                {
                    TileBase t;
                    if (hasRitual && InRitual(layout.ritual, (c + 0.5f) - layout.ritual.cx, (r + 0.5f) - layout.ritual.cy))
                        t = RitualTile(c, r, ritualMin, tRitual);
                    else if (InArea(layout.centerPath, c, r))
                        t = ((c + r) % 2 == 0) ? tCarpetA : tCarpetB;
                    else
                        t = PickFloor(c, r, tFloorA, tFloorB, tFloorVar);
                    floor.SetTile(ToCell(c, r), t);
                }
            }

            // ---------- Dinding ----------
            var alcoveRows = Arr(layout.alcoveRows);
            var gateRows = Arr(layout.gateRows);

            // Dinding belakang (tinggi): NW di c = -1, NE di r = -1. Petak pintu dibiarkan kosong (diisi oleh BuildDoor).
            for (int r = -1; r < N; r++)
            {
                if (IsDoorAt(layout.entrance, "NW", r) || IsDoorAt(layout.exitDoor, "NW", r)) continue;
                TileBase t = tWallTall;
                if (r >= 0 && Hash(-1, r, 5) % 100 < BrokenWallPercent) t = tWallBroken;
                if (Array.IndexOf(alcoveRows, r) >= 0) t = tWallAlcove;
                if (Array.IndexOf(gateRows, r) >= 0) t = tWallGate;
                solid.SetTile(ToCell(-1, r), t);
            }
            for (int c = 0; c < N; c++)
            {
                if (IsDoorAt(layout.entrance, "NE", c) || IsDoorAt(layout.exitDoor, "NE", c)) continue;
                solid.SetTile(ToCell(c, -1), Hash(c, -1, 6) % 100 < BrokenWallPercent ? tWallBroken : tWallTall);
            }

            // Dinding depan (rendah): SW di r = N, SE di c = N.
            for (int c = -1; c <= N; c++)
            {
                if (IsDoorAt(layout.entrance, "SW", c) || IsDoorAt(layout.exitDoor, "SW", c)) continue;
                solid.SetTile(ToCell(c, N), tWallLow);
            }
            for (int r = -1; r < N; r++)
            {
                if (IsDoorAt(layout.entrance, "SE", r) || IsDoorAt(layout.exitDoor, "SE", r)) continue;
                solid.SetTile(ToCell(N, r), tWallLow);
            }

            // Petak padat yang sudah terisi (untuk mencegah pilar/decor/prop menumpuk).
            var occupied = new Dictionary<Vector2Int, string>();

            // ---------- Panggung (opsional; stage 2 default tanpa panggung) ----------
            var elevation = BuildElevation(root.transform, solid, layout.dais, occupied);

            // ---------- Pilar, decor (puing + barikade), properti lantai ----------
            foreach (var p in Arr(layout.pillars))
            {
                if (!Claim(occupied, p.c, p.r, "pillar")) continue;
                solid.SetTile(ToCell(p.c, p.r), p.tall ? tPillarTall : tPillarShort);
            }
            foreach (var d in Arr(layout.decor))
            {
                if (!Claim(occupied, d.c, d.r, "decor")) continue;
                solid.SetTile(ToCell(d.c, d.r), PickDecor(d.c, d.r, tDecor, tDecorVar));
            }
            BuildFloorProps(root.transform, Arr(layout.props), occupied);
            BuildBanners(root.transform, Arr(layout.banners));
            BuildSpikeTraps(root.transform, Arr(layout.spikeTraps), occupied);

            // ---------- Pintu ----------
            var exitDoor = BuildDoor(root.transform, solid, "ExitDoor", layout.exitDoor, true, true, true);
            var entranceDoor = BuildDoor(root.transform, solid, "EntranceDoor", layout.entrance, false, false, false);

            // ---------- Titik ----------
            var pointsRoot = new GameObject("Points").transform;
            pointsRoot.SetParent(root.transform, false);

            var playerSpawn = MakePoint(pointsRoot, "PlayerSpawn", "P", StagePointKind.PlayerSpawn,
                CellCenter(layout.playerSpawn.c, layout.playerSpawn.r), true);

            var enemyList = new List<Transform>();
            var enemySpawns = Arr(layout.enemySpawns);
            for (int i = 0; i < enemySpawns.Length; i++)
            {
                var e = enemySpawns[i];
                WarnIfBlocked(occupied, e.c, e.r, "EnemySpawn_" + (i + 1));
                enemyList.Add(MakePoint(pointsRoot, "EnemySpawn_" + (i + 1), (i + 1).ToString(),
                    StagePointKind.EnemySpawn, CellCenter(e.c, e.r), true));
            }

            var chestList = new List<Transform>();
            foreach (var ch in Arr(layout.chestSpots))
            {
                WarnIfBlocked(occupied, ch.c, ch.r, "ChestSpot_" + ch.id);
                chestList.Add(MakePoint(pointsRoot, "ChestSpot_" + ch.id, ch.id,
                    StagePointKind.ChestSpot, CellCenter(ch.c, ch.r), ch.fromSketch));
            }

            // ---------- Obor dan cahaya ----------
            BuildTorches(root.transform, Arr(layout.torches), layout.exitDoor);

            // ---------- Controller ----------
            var ctrlGO = new GameObject("StageController");
            ctrlGO.transform.SetParent(root.transform, false);
            var sc = ctrlGO.AddComponent<StageController>();
            sc.enemySpawns = enemyList.ToArray();
            sc.chestSpots = chestList.ToArray();
            sc.playerSpawn = playerSpawn;
            sc.entranceDoor = entranceDoor;
            sc.exitDoor = exitDoor;
            sc.elevation = elevation;
            sc.minEnemies = layout.minEnemies;
            sc.maxEnemies = layout.maxEnemies;
            sc.chestsActive = layout.chestsActive;
            sc.enemyPlaceholder = sEnemy;
            sc.chestPlaceholder = sChest;
            sc.keyPlaceholder = sKey;
            EditorUtility.SetDirty(sc);

            SetupCamera();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Selection.activeGameObject = root;

            if (artFromStage1.Count > 0)
                Debug.Log("Stage 2: " + artFromStage1.Count + " art diambil dari " + ArtFallbackDir + " karena belum ada di " + ArtDir + ": " + string.Join(", ", artFromStage1));
            Debug.Log("Stage 2 (Shadow Fortress) selesai dibangun. Tambahkan pemain (tag Player) dan isi field 'Player' di StageController.");
        }

        // ---------- Petak terisi ----------

        static bool Claim(Dictionary<Vector2Int, string> occ, int c, int r, string what)
        {
            if (!InGrid(c, r))
            {
                Debug.LogWarning("Stage 2: " + what + " di (" + c + "," + r + ") berada di luar grid, dilewati.");
                return false;
            }
            var key = new Vector2Int(c, r);
            string other;
            if (occ.TryGetValue(key, out other))
            {
                Debug.LogWarning("Stage 2: " + what + " di (" + c + "," + r + ") menumpuk dengan " + other + ", dilewati.");
                return false;
            }
            occ[key] = what;
            return true;
        }

        static void WarnIfBlocked(Dictionary<Vector2Int, string> occ, int c, int r, string what)
        {
            string other;
            if (occ.TryGetValue(new Vector2Int(c, r), out other))
                Debug.LogWarning("Stage 2: " + what + " di (" + c + "," + r + ") berada di petak " + other + ".");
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

        // ---------- Panggung / elevasi ----------

        // Stage 2 tidak memakai panggung, tapi StageController dan ElevationFollower tetap butuh ElevationMap.
        // Tanpa panggung dibuat ElevationMap "rata" (c1 < c0), sehingga tinggi di mana pun = 0.
        // Kalau suatu saat layout stage 2 diberi panggung, dibuat panggung rata sederhana (satu tingkat, tanpa anak tangga).
        static ElevationMap BuildElevation(Transform stageRoot, Tilemap solid, DaisDto d, Dictionary<Vector2Int, string> occ)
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
                return em;
            }

            var tDais = MakeTile("Dais", sDais, false);
            var tDaisStatue = MakeTile("DaisStatue", sDaisStatue, true);
            for (int c = d.c0; c <= d.c1; c++)
                for (int r = d.r0; r <= d.r1; r++)
                    if (InGrid(c, r)) solid.SetTile(ToCell(c, r), tDais);
            foreach (var st in Arr(d.statues))
                if (Claim(occ, st.c, st.r, "statue")) solid.SetTile(ToCell(st.c, st.r), tDaisStatue);
            if (d.props != null && d.props.Length > 0)
                Debug.LogWarning("Stage 2: dais.props tidak dipakai di builder stage 2. Pindahkan ke 'props' di root layout.");

            em.c0 = d.c0; em.c1 = d.c1; em.r0 = d.r0; em.r1 = d.r1;
            em.hiHeight = em.midHeight = em.lowHeight = BlockHeight(sDais);
            return em;
        }

        // ---------- Properti lantai, panji, jebakan ----------

        // Properti di lantai ruangan: SpriteRenderer (order 1, diurutkan dari pivot) + collider sebesar satu petak.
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

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PropSprite(p.type);
                sr.sortingOrder = 1;
                sr.spriteSortPoint = SpriteSortPoint.Pivot;
                if (litMat != null) sr.sharedMaterial = litMat;

                var pc = go.AddComponent<PolygonCollider2D>();
                pc.points = DiamondPoints(go.transform.position, p.c, p.r, 1, 1);
            }
        }

        // Peti mati memanjang 2 petak di lantai, tanpa relung/jendela di belakangnya.
        // Di dinding NE (r = 0) peti sejajar sumbu c (sprite dibalik), selain itu sejajar sumbu r (dinding NW).
        static void BuildCoffin(Transform parent, PropDto p, Dictionary<Vector2Int, string> occ)
        {
            bool alongC = p.r == 0 && p.c != 0;
            int c2 = alongC ? p.c + 1 : p.c;
            int r2 = alongC ? p.r : p.r + 1;
            if (!InGrid(c2, r2) || occ.ContainsKey(new Vector2Int(c2, r2)))
            {
                Debug.LogWarning("Stage 2: petak kedua peti mati di (" + c2 + "," + r2 + ") terisi atau di luar grid, peti dilewati.");
                return;
            }
            if (!Claim(occ, p.c, p.r, "coffin")) return;
            occ[new Vector2Int(c2, r2)] = "coffin";

            var go = new GameObject("Prop_coffin_" + p.c + "_" + p.r);
            go.transform.SetParent(parent, false);
            go.transform.position = alongC ? FloorToWorld(p.c + 1f, p.r + 0.5f) : FloorToWorld(p.c + 0.5f, p.r + 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sCoffin;
            sr.flipX = alongC;
            sr.sortingOrder = 1;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            if (litMat != null) sr.sharedMaterial = litMat;

            var pc = go.AddComponent<PolygonCollider2D>();
            pc.points = alongC
                ? DiamondPoints(go.transform.position, p.c, p.r, 2, 1)
                : DiamondPoints(go.transform.position, p.c, p.r, 1, 2);
        }

        // Placeholder peti mati kayu (2 petak, memanjang) dengan tutup bertingkat dan salib emas.
        // Digambar sejajar sumbu r; bentuk peti klasik: melebar di bahu, menyempit ke kaki.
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

            Color32 woodL = Hex("#3b2418"), woodR = Hex("#4d2f1f"), lidSide = Hex("#5a3826");
            Color32 lidTop = Hex("#6e4630"), edge = Hex("#1a0f0a"), gold = Hex("#c9a24a");
            var px = new Color32[CoffinW * CoffinH];

            // Badan dan tutup dibangun lapis demi lapis dari bawah ke atas.
            for (int z = 0; z <= body + lid; z++)
            {
                var shape = z <= body ? poly : lidPoly;
                for (int y = 0; y < CoffinH; y++)
                {
                    for (int x = 0; x < CoffinW; x++)
                    {
                        Vector2 p = CoffinPlan(x, y, z);
                        if (!InPolygon(p, shape)) continue;
                        Color32 col;
                        if (z == body + lid) col = lidTop;
                        else if (z > body) col = lidSide;
                        else col = Shade((x + 0.5f < CoffinW * 0.5f && p.x < 0f) ? woodL : woodR, 0.75f + 0.25f * z / body);
                        px[y * CoffinW + x] = col;
                    }
                }
            }

            // Salib di tutup, dekat ujung kepala.
            for (int y = 0; y < CoffinH; y++)
            {
                for (int x = 0; x < CoffinW; x++)
                {
                    Vector2 p = CoffinPlan(x, y, body + lid);
                    if (!InPolygon(p, lidPoly)) continue;
                    bool vertical = Mathf.Abs(p.x) < 0.035f && p.y > -0.75f && p.y < -0.2f;
                    bool horizontal = Mathf.Abs(p.y + 0.55f) < 0.05f && Mathf.Abs(p.x) < 0.14f;
                    if (vertical || horizontal) px[y * CoffinW + x] = gold;
                }
            }

            // Garis tepi gelap di sekeliling siluet.
            var outPx = (Color32[])px.Clone();
            for (int y = 0; y < CoffinH; y++)
            {
                for (int x = 0; x < CoffinW; x++)
                {
                    if (px[y * CoffinW + x].a == 0) continue;
                    bool border = x == 0 || y == 0 || x == CoffinW - 1 || y == CoffinH - 1
                        || px[y * CoffinW + x - 1].a == 0 || px[y * CoffinW + x + 1].a == 0
                        || px[(y - 1) * CoffinW + x].a == 0 || px[(y + 1) * CoffinW + x].a == 0;
                    if (border) outPx[y * CoffinW + x] = edge;
                }
            }
            return SaveSpriteSized(name, outPx, CoffinW, CoffinH, new Vector2(0.5f, (float)CoffinFloorY / CoffinH));
        }

        // Piksel sprite peti (x, y) pada ketinggian z (px) -> koordinat denah relatif terhadap pusat peti (x = c, y = r).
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

        // Sama seperti SaveSprite, tapi lebar tekstur bebas (SaveSprite selalu 64 px).
        static Sprite SaveSpriteSized(string name, Color32[] px, int w, int h, Vector2 pivot)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            string path = GenDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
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

        static Sprite PropSprite(string type)
        {
            Sprite s;
            if (!string.IsNullOrEmpty(type) && propSprites.TryGetValue(type, out s) && s != null) return s;
            string[] aliases;
            if (!string.IsNullOrEmpty(type) && PropAliases.TryGetValue(type, out aliases))
                foreach (var a in aliases)
                    if (propSprites.TryGetValue(a, out s) && s != null) return s;
            Debug.LogWarning("Stage 2: sprite prop_" + type + ".png belum ada, memakai placeholder.");
            return sProp;
        }

        // Panji di dinding belakang. Art banner stage 1 digambar untuk dinding NW, jadi di dinding NE dibalik (flipX).
        static void BuildBanners(Transform parent, WallMountDto[] banners)
        {
            if (banners.Length == 0) return;
            var bannerRoot = new GameObject("Banners").transform;
            bannerRoot.SetParent(parent, false);
            var sprite = artBanner != null ? artBanner : sBanner;
            for (int i = 0; i < banners.Length; i++)
            {
                var b = banners[i];
                bool nw = b.wall == "NW";
                var go = new GameObject("Banner_" + b.wall + "_" + (i + 1));
                go.transform.SetParent(bannerRoot, false);
                go.transform.position = (nw ? FloorToWorld(0f, b.pos) : FloorToWorld(b.pos, 0f)) + new Vector3(0f, 1.45f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.flipX = !nw;
                sr.sortingOrder = 2;
                if (litMat != null) sr.sharedMaterial = litMat;
            }
        }

        // Jebakan duri: objek induk di lantai (trigger diamond sedikit lebih kecil dari petak), sprite di objek anak (order 0).
        static void BuildSpikeTraps(Transform parent, SpikeTrapDto[] traps, Dictionary<Vector2Int, string> occ)
        {
            if (traps.Length == 0) return;
            var trapRoot = new GameObject("SpikeTraps").transform;
            trapRoot.SetParent(parent, false);

            for (int i = 0; i < traps.Length; i++)
            {
                var t = traps[i];
                if (!InGrid(t.c, t.r))
                {
                    Debug.LogWarning("Stage 2: spike trap di (" + t.c + "," + t.r + ") di luar grid, dilewati.");
                    continue;
                }
                string other;
                if (occ.TryGetValue(new Vector2Int(t.c, t.r), out other))
                {
                    Debug.LogWarning("Stage 2: spike trap di (" + t.c + "," + t.r + ") menumpuk dengan " + other + ", dilewati.");
                    continue;
                }
                occ[new Vector2Int(t.c, t.r)] = "spike trap";

                var go = new GameObject("SpikeTrap_" + (i + 1));
                go.transform.SetParent(trapRoot, false);
                go.transform.position = CellCenter(t.c, t.r);

                var visual = new GameObject("Visual");
                visual.transform.SetParent(go.transform, false);
                var sr = visual.AddComponent<SpriteRenderer>();
                sr.sprite = sSpike;
                sr.sortingOrder = 0;
                if (litMat != null) sr.sharedMaterial = litMat;

                var pc = go.AddComponent<PolygonCollider2D>();
                var pts = DiamondPoints(go.transform.position, t.c, t.r, 1, 1);
                for (int k = 0; k < pts.Length; k++) pts[k] *= 0.8f;
                pc.points = pts;
                pc.isTrigger = true;

                var trap = go.AddComponent<SpikeTrap>();
                trap.damage = t.damage > 0 ? t.damage : 10;
                trap.visual = sr;
                trap.activeSprite = sSpike;
                trap.inactiveSprite = artSpikeDown;
            }
        }

        // ---------- Pintu ----------

        static bool IsDoorAt(DoorDto d, string wall, int idx)
        {
            return d != null && d.wall == wall && idx >= d.from && idx <= d.to;
        }

        // Petak pintu ke-i di dinding tertentu (koordinat denah).
        static Vector2Int DoorCell(string wall, int i)
        {
            switch (wall)
            {
                case "NE": return new Vector2Int(i, -1);
                case "NW": return new Vector2Int(-1, i);
                case "SW": return new Vector2Int(i, N);
                default: return new Vector2Int(N, i);     // "SE"
            }
        }

        static Sprite DoorSprite(string wall, bool isExit)
        {
            bool backWall = wall == "NE" || wall == "NW";
            if (isExit) return backWall ? sDoorExit : sDoorGate;
            return backWall ? sWallGate : sDoorGate;      // pintu masuk berjeruji (seperti sketsa)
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

            // Art pintu keluar stage 1 (door_exit_L/R) digambar untuk dinding NE.
            bool useArt = isExit && dto.wall == "NE" && artDoorClosedL != null;

            for (int i = dto.from; i <= dto.to; i++)
            {
                var cr = DoorCell(dto.wall, i);

                var cell = new GameObject(name + "_cell" + i);
                cell.transform.SetParent(doorGO.transform, false);
                cell.transform.position = CellCenter(cr.x, cr.y);

                bool leftCell = i == dto.from;
                var closedSprite = useArt ? (leftCell ? artDoorClosedL : artDoorClosedR) : DoorSprite(dto.wall, isExit);
                cellList.Add(ToCell(cr.x, cr.y));
                closedTiles.Add(MakeTile(name + "_closed" + i, closedSprite, false));
                openTiles.Add(useArt ? MakeTile(name + "_open" + i, leftCell ? artDoorOpenL : artDoorOpenR, false) : null);

                var pc = cell.AddComponent<PolygonCollider2D>();
                pc.points = DiamondPoints(cell.transform.position, cr.x, cr.y, 1, 1);
                blockers.Add(pc);
            }

            if (withTrigger)
            {
                // Zona "lewat" menutupi seluruh bukaan pintu; hanya aktif saat pintu terbuka.
                var trig = doorGO.AddComponent<PolygonCollider2D>();
                trig.isTrigger = true;
                int span = dto.to - dto.from + 1;
                var start = DoorCell(dto.wall, dto.from);
                bool alongC = dto.wall == "NE" || dto.wall == "SW";
                trig.points = alongC
                    ? DiamondPoints(Vector3.zero, start.x, start.y, span, 1)
                    : DiamondPoints(Vector3.zero, start.x, start.y, 1, span);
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

        // ---------- Titik ----------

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

        // ---------- Obor & cahaya ----------

        static void BuildTorches(Transform parent, TorchDto[] torches, DoorDto exitDoor)
        {
            var torchRoot = new GameObject("Torches").transform;
            torchRoot.SetParent(parent, false);

            for (int i = 0; i < torches.Length; i++)
            {
                var t = torches[i];
                Vector3 floorPos = (t.wall == "NW") ? FloorToWorld(0f, t.pos) : FloorToWorld(t.pos, 0f);
                var go = new GameObject("Torch_" + (i + 1));
                go.transform.SetParent(torchRoot, false);
                go.transform.position = floorPos + new Vector3(0f, artTorchLoaded ? 1.05f : 1.3f, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sTorch;
                sr.color = TorchSpriteTint;
                sr.sortingOrder = 2;
                if (litMat != null) sr.sharedMaterial = litMat;

                AddLight2D(go, "Point", TorchIntensity, TorchRadius, TorchColor);
            }

            // Cahaya ungu redup di pintu keluar supaya pemain tahu arah tujuan di ruangan yang gelap.
            if (exitDoor != null)
            {
                float mid = (exitDoor.from + exitDoor.to + 1) * 0.5f;
                Vector3 p;
                switch (exitDoor.wall)
                {
                    case "NE": p = FloorToWorld(mid, 0.4f); break;
                    case "NW": p = FloorToWorld(0.4f, mid); break;
                    case "SW": p = FloorToWorld(mid, N - 0.4f); break;
                    default: p = FloorToWorld(N - 0.4f, mid); break;
                }
                var glow = new GameObject("ExitGlow");
                glow.transform.SetParent(torchRoot, false);
                glow.transform.position = p + new Vector3(0f, 0.6f, 0f);
                AddLight2D(glow, "Point", 0.7f, 2.6f, new Color(0.62f, 0.45f, 1f));
            }

            var globalGO = new GameObject("GlobalLight");
            globalGO.transform.SetParent(parent, false);
            AddLight2D(globalGO, "Global", GlobalIntensity, 0f, GlobalColor);
        }

        // Light2D hanya ada di URP. Dipanggil lewat refleksi supaya skrip ini tetap bisa dikompilasi tanpa URP.
        static void AddLight2D(GameObject go, string lightType, float intensity, float outerRadius, Color color)
        {
            var t = FindType("UnityEngine.Rendering.Universal.Light2D");
            if (t == null)
            {
                Debug.LogWarning("Light2D (URP) tidak ditemukan. Cahaya tidak dibuat. Pakai template 2D (URP) untuk efek cahaya.");
                return;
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
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Gagal mengatur Light2D: " + ex.Message);
            }
        }

        static Type FindType(string fullName)
        {
            foreach (var t in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
                if (t.FullName == fullName) return t;
            return Type.GetType(fullName + ", Unity.RenderPipelines.Universal.Runtime");
        }

        static Material FindLitMaterial()
        {
            foreach (var guid in AssetDatabase.FindAssets("Sprite-Lit-Default t:Material"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith("Sprite-Lit-Default.mat"))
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

        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var camGO = new GameObject("Main Camera");
                camGO.tag = "MainCamera";
                cam = camGO.AddComponent<Camera>();
            }
            Vector3 center = FloorToWorld(N * 0.5f, N * 0.5f);
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.transform.position = new Vector3(center.x, center.y + 0.4f, -10f);
            cam.backgroundColor = CameraBg;
            cam.clearFlags = CameraClearFlags.SolidColor;

            if (cam.GetComponent<CameraFollow>() == null)
                cam.gameObject.AddComponent<CameraFollow>();

            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = new Vector3(0f, 1f, 0f);
            UnityEngine.Rendering.GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
            UnityEngine.Rendering.GraphicsSettings.transparencySortAxis = new Vector3(0f, 1f, 0f);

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
                mode.intValue = 3; // CustomAxis
                axis.vector3Value = new Vector3(0f, 1f, 0f);
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(obj);
            }
            AssetDatabase.SaveAssets();
        }

        // ---------- Art loader (Stage2 dulu, lalu fallback ke Stage1) ----------

        static uint Hash(int a, int b, int salt)
        {
            uint h = 2166136261u;
            h = (h ^ (uint)(a + 100)) * 16777619u;
            h = (h ^ (uint)(b + 100)) * 16777619u;
            h = (h ^ (uint)salt) * 16777619u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return h;
        }

        static string ResolveArt(string file)
        {
            string p2 = ArtDir + "/" + file + ".png";
            if (File.Exists(p2)) return p2;
            string p1 = ArtFallbackDir + "/" + file + ".png";
            if (File.Exists(p1))
            {
                if (!artFromStage1.Contains(file)) artFromStage1.Add(file);
                return p1;
            }
            return null;
        }

        // mode: 0 = pivot dasar petak (blok), 1 = tengah, 2 = custom py.
        // PENTING: file yang juga dipakai stage 1 harus diberi mode yang sama seperti di DungeonStageBuilder,
        // karena pengaturan import (pivot) disimpan di file .meta yang sama.
        static Sprite Art(string file, Sprite fallback, int mode, float py = 0.5f)
        {
            string path = ResolveArt(file);
            if (path == null) return fallback;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var bytes = File.ReadAllBytes(path);
            var probe = new Texture2D(2, 2);
            probe.LoadImage(bytes);
            int h = probe.height;
            UnityEngine.Object.DestroyImmediate(probe);

            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return fallback;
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
            imp.spritePivot = new Vector2(0.5f, mode == 0 ? 16f / h : (mode == 1 ? 0.5f : py));
            imp.SaveAndReimport();
            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return sp != null ? sp : fallback;
        }

        static void LoadArt(bool withRitual)
        {
            artFromStage1.Clear();
            propSprites.Clear();
            artRitual = null;

            if (!Directory.Exists(ArtDir) && !Directory.Exists(ArtFallbackDir))
            {
                Debug.LogWarning("Folder art tidak ada (" + ArtDir + " maupun " + ArtFallbackDir + "), memakai placeholder.");
                artFloors = new[] { sFloorA, sFloorB };
                artDecor = new[] { sDecor };
                artWallBroken = null;
                artBanner = null;
                artSpikeDown = null;
                artTorchLoaded = false;
                artDoorClosedL = artDoorClosedR = artDoorOpenL = artDoorOpenR = null;
                return;
            }

            sFloorA = Art("floor_a", sFloorA, 1);
            sFloorB = Art("floor_b", sFloorB, 1);
            var fl = new List<Sprite> { sFloorA, sFloorB };
            foreach (var n in new[] { "floor_c", "floor_d", "floor_e" })
            {
                var sp = Art(n, null, 1);
                if (sp != null) fl.Add(sp);
            }
            artFloors = fl.ToArray();

            // Karpet tengah: carpet_a/b (khusus stage 2) -> floor_shadow_a/b (stage 1) -> placeholder.
            var shadowA = Art("floor_shadow_a", null, 1);
            var shadowB = Art("floor_shadow_b", null, 1);
            sCarpetA = Art("carpet_a", shadowA != null ? shadowA : sCarpetA, 1);
            sCarpetB = Art("carpet_b", shadowB != null ? shadowB : sCarpetB, 1);

            sWallTall = Art("wall_tall", sWallTall, 0);
            artWallBroken = Art("wall_broken", null, 0);
            sWallAlcove = Art("wall_alcove", sWallAlcove, 0);
            sWallGate = Art("wall_gate", sWallGate, 0);
            sWallLow = Art("wall_low", sWallLow, 0);
            sPillarTall = Art("pillar_tall", sPillarTall, 0);
            sPillarShort = Art("pillar_short", sPillarShort, 0);
            sDais = Art("dais", sDais, 0);
            sDaisStatue = Art("dais_statue", sDaisStatue, 0);

            foreach (var n in new[] { "statue", "altar_l", "altar_r", "candles", "urn_a", "urn_b", "weapon_rack", "weapon_rack_r", "barrel", "crate" })
            {
                var sp = Art("prop_" + n, null, 0);
                if (sp != null) propSprites[n] = sp;
            }
            artBanner = Art("banner", null, 2, 1f);   // pivot di gantungan (atas)
            sCoffin = Art("prop_coffin", sCoffin, 2, (float)CoffinFloorY / CoffinH);   // art peti: 96x80 px, lantai di y = 26 px
            if (withRitual)
            {
                artRitual = new Sprite[ritualN, ritualN];
                for (int i = 0; i < ritualN; i++)
                    for (int j = 0; j < ritualN; j++)
                        artRitual[i, j] = Art("ritual_" + i + "_" + j, null, 1);
            }

            var dc = new List<Sprite>();
            foreach (var n in new[] { "urn_a", "urn_b", "rubble_a", "rubble_b" })
            {
                var sp = Art(n, null, 0);
                if (sp != null) dc.Add(sp);
            }
            if (dc.Count == 0) dc.Add(sDecor);
            artDecor = dc.ToArray();

            sDoorGate = Art("gate_low", sDoorGate, 0);
            artDoorClosedL = Art("door_exit_L_closed", null, 0);
            artDoorClosedR = Art("door_exit_R_closed", null, 0);
            artDoorOpenL = Art("door_exit_L_open", null, 0);
            artDoorOpenR = Art("door_exit_R_open", null, 0);
            if (artDoorClosedL == null || artDoorClosedR == null || artDoorOpenL == null || artDoorOpenR == null)
                artDoorClosedL = artDoorClosedR = artDoorOpenL = artDoorOpenR = null;

            sSpike = Art("spike_trap", sSpike, 0);
            artSpikeDown = Art("spike_trap_down", null, 0);

            sChest = Art("chest", sChest, 0);
            sKey = Art("key", sKey, 2, 0.2f);
            var torch = Art("torch", null, 1);
            if (torch != null) { sTorch = torch; artTorchLoaded = true; }
            else artTorchLoaded = false;
        }

        // ---------- Ritual (opsional) ----------

        static bool InRitual(RitualDto rt, float dx, float dy)
        {
            if (rt.size > 0) return Mathf.Abs(dx) <= rt.size * 0.5f && Mathf.Abs(dy) <= rt.size * 0.5f;
            return Mathf.Sqrt(dx * dx + dy * dy) <= rt.radius;
        }

        static Vector2Int RitualMin(RitualDto rt)
        {
            int minC = int.MaxValue, minR = int.MaxValue;
            for (int c = 0; c < N; c++)
                for (int r = 0; r < N; r++)
                {
                    float dx = (c + 0.5f) - rt.cx, dy = (r + 0.5f) - rt.cy;
                    if (InRitual(rt, dx, dy)) { minC = Mathf.Min(minC, c); minR = Mathf.Min(minR, r); }
                }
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

        // ---------- Generate sprite placeholder (palet dingin Shadow Fortress) ----------

        static void GenerateSprites()
        {
            Color32 edge = Hex("#1c1d26");

            sFloorA = BlockSprite("floorA", 32, 0, 0, 1f, Hex("#5f6272"), Hex("#5f6272"), Hex("#5f6272"), Hex("#4d4f5e"));
            sFloorB = BlockSprite("floorB", 32, 0, 0, 1f, Hex("#585b6b"), Hex("#585b6b"), Hex("#585b6b"), Hex("#4d4f5e"));
            sCarpetA = BlockSprite("carpetA", 32, 0, 0, 1f, Hex("#5a2534"), Hex("#5a2534"), Hex("#5a2534"), Hex("#3e1823"));
            sCarpetB = BlockSprite("carpetB", 32, 0, 0, 1f, Hex("#53212f"), Hex("#53212f"), Hex("#53212f"), Hex("#3e1823"));
            sRitual = BlockSprite("ritual", 32, 0, 0, 1f, Hex("#3e3260"), Hex("#3e3260"), Hex("#3e3260"), Hex("#8d7bc4"));

            sWallTall = BlockSprite("wallTall", 128, 0, 96, 1f, Hex("#4c4f5e"), Hex("#363845"), Hex("#414452"), edge);
            sWallAlcove = BlockSprite("wallAlcove", 128, 0, 96, 1f, Hex("#34363f"), Hex("#1c1d24"), Hex("#25262e"), edge);
            sWallGate = BlockSprite("wallGate", 128, 0, 96, 1f, Hex("#4a5566"), Hex("#2f3846"), Hex("#3a4454"), edge);
            sWallLow = BlockSprite("wallLow", 48, 0, 16, 1f, Hex("#4c4f5e"), Hex("#363845"), Hex("#414452"), edge);

            sDais = BlockSprite("dais", 52, 0, 20, 1f, Hex("#7d7f8f"), Hex("#4c4e5c"), Hex("#5a5c6b"), edge);
            {
                int h = 80;
                var px = new Color32[PxW * h];
                DrawBlock(px, h, 0, 20, 1f, Hex("#7d7f8f"), Hex("#4c4e5c"), Hex("#5a5c6b"), edge);
                DrawBlock(px, h, 20, 34, 0.45f, Hex("#9597a6"), Hex("#666878"), Hex("#757787"), edge);
                sDaisStatue = SaveSprite("daisStatue", px, h, new Vector2(0.5f, 16f / h));
            }

            sPillarShort = BlockSprite("pillarShort", 64, 0, 30, 0.55f, Hex("#8c8fa0"), Hex("#5d6070"), Hex("#6d7081"), edge);
            sPillarTall = BlockSprite("pillarTall", 80, 0, 46, 0.55f, Hex("#8c8fa0"), Hex("#5d6070"), Hex("#6d7081"), edge);
            sDecor = BlockSprite("decor", 40, 0, 8, 0.4f, Hex("#6e5b46"), Hex("#4d3f30"), Hex("#5b4a39"), edge);
            sProp = BlockSprite("prop", 56, 0, 22, 0.6f, Hex("#6a7489"), Hex("#454d5e"), Hex("#525a6c"), edge);
            sCoffin = CoffinSprite("coffin");
            sDoorExit = BlockSprite("doorExit", 128, 0, 96, 1f, Hex("#b58f4a"), Hex("#6d5223"), Hex("#80602a"), Hex("#3a2a0c"));
            sDoorGate = BlockSprite("doorGate", 56, 0, 24, 1f, Hex("#5d6878"), Hex("#3f4856"), Hex("#4a5462"), edge);

            sSpike = SpikeSprite("spikeTrap");
            sBanner = BannerSprite("banner");

            sEnemy = ShapeSprite("markerEnemy", 28, 28, Hex("#c0392b"), Hex("#ffffff"), true, new Vector2(0.5f, 0.15f));
            sChest = ShapeSprite("markerChest", 32, 24, Hex("#e0a82e"), Hex("#5a3d05"), false, new Vector2(0.5f, 0.2f));
            sKey = ShapeSprite("markerKey", 20, 20, Hex("#f6d84a"), Hex("#7a5f00"), true, new Vector2(0.5f, 0.2f));
            sTorch = ShapeSprite("markerTorch", 16, 16, Hex("#7fa8ff"), Hex("#3f5fd0"), true, new Vector2(0.5f, 0.5f));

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

        static void DrawBlock(Color32[] px, int texH, int pad, int height, float s,
                              Color32 top, Color32 left, Color32 right, Color32 edge)
        {
            float cx = 32f;
            float cyB = pad + 16f;
            float cyT = cyB + height;

            for (int y = 0; y < texH; y++)
            {
                for (int x = 0; x < PxW; x++)
                {
                    float fx = x + 0.5f;
                    float fy = y + 0.5f;
                    float dx = fx - cx;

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
                        if (fy >= low && fy <= up)
                        {
                            bool isEdge = (fy - low) < 1.2f || Mathf.Abs(dx) < 0.8f || Mathf.Abs(dx) > 32f * s - 1.2f;
                            float shade = 0.72f + 0.28f * Mathf.Clamp01((fy - low) / height);
                            px[y * PxW + x] = isEdge ? edge : Shade(dx < 0 ? left : right, shade);
                        }
                    }
                }
            }
        }

        static Sprite BlockSprite(string name, int texH, int pad, int height, float s,
                                  Color32 top, Color32 left, Color32 right, Color32 edge)
        {
            var px = new Color32[PxW * texH];
            DrawBlock(px, texH, pad, height, s, top, left, right, edge);
            return SaveSprite(name, px, texH, new Vector2(0.5f, (pad + 16f) / texH));
        }

        // Placeholder jebakan duri: pelat besi gelap berbentuk diamond dengan barisan duri runcing.
        static Sprite SpikeSprite(string name)
        {
            int h = 48;
            var px = new Color32[PxW * h];
            DrawBlock(px, h, 0, 2, 0.9f, Hex("#2e2f38"), Hex("#1f2027"), Hex("#25262e"), Hex("#121218"));
            Color32 spikeLight = Hex("#c9ccd8"), spikeDark = Hex("#7d8090"), tip = Hex("#8a2a2a");
            // posisi duri (x, dasar y) di atas pelat
            int[,] spikes = { { 32, 26 }, { 26, 23 }, { 38, 23 }, { 20, 18 }, { 44, 18 }, { 32, 12 } };   // belakang dulu, depan terakhir
            for (int s = 0; s < spikes.GetLength(0); s++)
            {
                int bx = spikes[s, 0], by = spikes[s, 1];
                int sh = 13, half = 3;
                for (int y = 0; y < sh; y++)
                {
                    float w = half * (1f - (float)y / sh);
                    for (int x = -half; x <= half; x++)
                    {
                        if (Mathf.Abs(x + 0.5f) > w + 0.5f) continue;
                        int px0 = bx + x, py0 = by + y;
                        if (px0 < 0 || px0 >= PxW || py0 < 0 || py0 >= h) continue;
                        px[py0 * PxW + px0] = y > sh - 4 ? tip : (x < 0 ? spikeDark : spikeLight);
                    }
                }
            }
            return SaveSprite(name, px, h, new Vector2(0.5f, 16f / h));
        }

        // Placeholder panji: kain merah tua dengan ujung bawah berbentuk V, pivot di gantungan (atas).
        static Sprite BannerSprite(string name)
        {
            int h = 44;
            var px = new Color32[PxW * h];
            Color32 cloth = Hex("#5e1a2e"), trim = Hex("#b08a3c"), rod = Hex("#3a3328");
            for (int y = 0; y < h; y++)
            {
                for (int x = 22; x < 42; x++)
                {
                    int fromTop = h - 1 - y;
                    if (fromTop < 2) { px[y * PxW + x] = rod; continue; }
                    int cut = Mathf.Max(0, 8 - Mathf.Abs(x - 32));          // potongan V di ujung bawah
                    if (fromTop >= h - cut) continue;
                    bool border = x == 22 || x == 41 || fromTop == 2;
                    px[y * PxW + x] = border ? trim : cloth;
                }
            }
            return SaveSprite(name, px, h, new Vector2(0.5f, 1f));
        }

        static Sprite ShapeSprite(string name, int w, int h, Color32 fill, Color32 border, bool circle, Vector2 pivot)
        {
            var px = new Color32[PxW * h];
            float cx = PxW * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < PxW; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - h * 0.5f;
                    bool inside, onEdge;
                    if (circle)
                    {
                        float rr = Mathf.Min(w, h) * 0.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        inside = d <= rr;
                        onEdge = d > rr - 1.6f;
                    }
                    else
                    {
                        inside = Mathf.Abs(dx) <= w * 0.5f && Mathf.Abs(dy) <= h * 0.5f;
                        onEdge = Mathf.Abs(dx) > w * 0.5f - 1.6f || Mathf.Abs(dy) > h * 0.5f - 1.6f;
                    }
                    if (inside) px[y * PxW + x] = onEdge ? border : fill;
                }
            }
            return SaveSprite(name, px, h, pivot);
        }

        static Sprite SaveSprite(string name, Color32[] px, int h, Vector2 pivot)
        {
            var tex = new Texture2D(PxW, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            tex.Apply();
            string path = GenDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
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
    }
}
