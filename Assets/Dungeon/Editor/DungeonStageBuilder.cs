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
    // ---------- Struktur data JSON ----------
    [Serializable] public class CellDto { public int c; public int r; }
    [Serializable] public class PillarDto { public int c; public int r; public bool tall; }
    [Serializable] public class ChestDto { public string id; public int c; public int r; public bool fromSketch; }
    [Serializable] public class TorchDto { public string wall; public float pos; }
    [Serializable] public class PropDto { public string type; public int c; public int r; }
    [Serializable] public class DaisDto { public int hiC1; public int midC1; public int c0; public int c1; public int r0; public int r1; public CellDto[] statues; public PropDto[] props; public float[] banners; }
    [Serializable] public class RitualDto { public float cx; public float cy; public float radius; public int size; }
    [Serializable] public class DoorDto { public string wall; public int from; public int to; }
    [Serializable]
    public class LayoutDto
    {
        public int gridSize;
        public int minEnemies;
        public int maxEnemies;
        public int chestsActive;
        public DaisDto dais;
        public RitualDto ritual;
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
    }

    // Membangun stage 1 (Ancient Temple) dari Stage1Layout.json.
    // Koordinat di JSON memakai sistem denah: c = ke arah tenggara (kanan-bawah), r = ke arah barat daya (kiri-bawah).
    public static class DungeonStageBuilder
    {
        const string LayoutPath = "Assets/Dungeon/Stage1/Stage1Layout.json";
        const string GenDir = "Assets/Dungeon/Generated";
        const string ArtDir = "Assets/Dungeon/Art/Stage1";   // taruh PNG hasil gambar di sini; kalau kosong dipakai placeholder
        const string RootName = "Stage1_AncientTemple";
        const int PxW = 64;                         // lebar sprite satu petak (px) = 1 unit
        static int N;

        // Sprite hasil generate
        static Sprite sFloorA, sFloorB, sRitual, sWallTall, sWallAlcove, sWallGate, sWallLow;
        static Sprite sDais, sDaisStatue, sPillarShort, sPillarTall, sDecor, sDoorExit, sDoorGate;
        static Sprite sStep, sFloorShadowA, sFloorShadowB;
        static Sprite sDaisHi, sDaisMid, sDaisLow, sDaisStatueHi;
        static Sprite sEnemy, sChest, sKey, sTorch;
        static Material litMat;

        // Sprite dari art (null = pakai placeholder)
        static bool artTorchLoaded;
        static int ritualN = 4;
        static Sprite[] artFloors, artDecor;
        static Sprite artBanner;
        static readonly Dictionary<string, Sprite> propSprites = new Dictionary<string, Sprite>();
        static Sprite[,] artRitual;
        static Sprite artWallBroken;
        static Sprite artDoorClosedL, artDoorClosedR, artDoorOpenL, artDoorOpenR;
        static readonly float[] FloorWeights = { 0.38f, 0.32f, 0.14f, 0.10f, 0.06f };

        // ---------- Konversi koordinat ----------

        // Indeks petak Unity (isometric grid) dari koordinat denah (c, r).
        static Vector3Int ToCell(int c, int r)
        {
            return new Vector3Int(N - 1 - r, N - 1 - c, 0);
        }

        // Posisi dunia dari titik di lantai (satuan petak, pusat petak (c,r) = (c+0.5, r+0.5)).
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

        // ---------- Menu ----------

        [MenuItem("Tools/Dungeon/Build Stage 1 (Ancient Temple)")]
        public static void BuildStage1()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (json == null)
            {
                Debug.LogError("File layout tidak ditemukan: " + LayoutPath);
                return;
            }
            var layout = JsonUtility.FromJson<LayoutDto>(json.text);
            N = layout.gridSize;

            Directory.CreateDirectory(GenDir);
            AssetDatabase.Refresh();

            litMat = FindLitMaterial();
            if (litMat == null)
                Debug.LogWarning("Material Sprite-Lit-Default tidak ditemukan. URP kemungkinan belum terpasang, jadi cahaya 2D tidak akan bekerja.");

            GenerateSprites();
            ritualN = layout.ritual.size > 0 ? layout.ritual.size : 4;
            LoadArt();

            var old = GameObject.Find(RootName);
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            var root = new GameObject(RootName);

            // Grid isometric
            var gridGO = new GameObject("Grid");
            gridGO.transform.SetParent(root.transform, false);
            var grid = gridGO.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);

            var floor = MakeTilemap(gridGO.transform, "Floor", 0, false, false);
            var solid = MakeTilemap(gridGO.transform, "Solid (walls, props)", 1, true, true);

            var tFloorA = MakeTile("FloorA", sFloorA, false);
            var tFloorB = MakeTile("FloorB", sFloorB, false);
            var tRitual = MakeTile("Ritual", sRitual, false);
            var tWallTall = MakeTile("WallTall", sWallTall, true);
            var tWallAlcove = MakeTile("WallAlcove", sWallAlcove, true);
            var tWallGate = MakeTile("WallGate", sWallGate, true);
            var tWallLow = MakeTile("WallLow", sWallLow, true);
            var tDais = MakeTile("Dais", sDais, false);
            var tDaisSolid = MakeTile("DaisSolid", sDais, true);
            var tDaisStatue = MakeTile("DaisStatue", sDaisStatue, true);
            // Panggung bisa diinjak: tile tanpa collider. Versi "Solid" dipakai di bawah patung/altar.
            var tDaisHi = MakeTile("DaisHi", sDaisHi, false);
            var tDaisMid = MakeTile("DaisMid", sDaisMid, false);
            var tDaisLow = MakeTile("DaisLow", sDaisLow, false);
            var tDaisHiSolid = MakeTile("DaisHiSolid", sDaisHi, true);
            var tDaisMidSolid = MakeTile("DaisMidSolid", sDaisMid, true);
            var tDaisLowSolid = MakeTile("DaisLowSolid", sDaisLow, true);
            var tDaisStatueHi = MakeTile("DaisStatueHi", sDaisStatueHi, true);
            var tPillarShort = MakeTile("PillarShort", sPillarShort, true);
            var tPillarTall = MakeTile("PillarTall", sPillarTall, true);
            var tDecor = MakeTile("Decor", sDecor, true);
            var tStep = MakeTile("Step", sStep, true);
            var tShadowA = MakeTile("FloorShadowA", sFloorShadowA, false);
            var tShadowB = MakeTile("FloorShadowB", sFloorShadowB, false);
            var tWallBroken = artWallBroken != null ? MakeTile("WallBroken", artWallBroken, true) : tWallTall;
            var tFloorVar = new Tile[artFloors.Length];
            for (int i = 0; i < artFloors.Length; i++) tFloorVar[i] = MakeTile("FloorVar" + i, artFloors[i], false);
            var tDecorVar = new Tile[artDecor.Length];
            for (int i = 0; i < artDecor.Length; i++) tDecorVar[i] = MakeTile("DecorVar" + i, artDecor[i], true);
            var ritualMin = RitualMin(layout.ritual);

            // Lantai (+ lingkaran ritual)
            for (int c = 0; c < N; c++)
            {
                for (int r = 0; r < N; r++)
                {
                    float dx = (c + 0.5f) - layout.ritual.cx;
                    float dy = (r + 0.5f) - layout.ritual.cy;
                    bool inRitual = InRitual(layout.ritual, dx, dy);
                    TileBase t;
                    if (inRitual) t = RitualTile(c, r, ritualMin, tRitual);
                    else if (IsDaisShadow(layout.dais, c, r)) t = ((c + r) % 2 == 0) ? tShadowA : tShadowB;
                    else t = PickFloor(c, r, tFloorA, tFloorB, tFloorVar);
                    floor.SetTile(ToCell(c, r), t);
                }
            }

            // Dinding belakang (tinggi): barat laut di c = -1, timur laut di r = -1
            for (int r = -1; r < N; r++)
            {
                TileBase t = tWallTall;
                if (r >= 0 && Hash(-1, r, 5) % 100 < 14) t = tWallBroken;
                if (Array.IndexOf(layout.alcoveRows, r) >= 0) t = tWallAlcove;
                if (Array.IndexOf(layout.gateRows, r) >= 0) t = tWallGate;
                solid.SetTile(ToCell(-1, r), t);
            }
            for (int c = 0; c < N; c++)
            {
                bool isExitDoor = c >= layout.exitDoor.from && c <= layout.exitDoor.to;
                if (!isExitDoor) solid.SetTile(ToCell(c, -1), Hash(c, -1, 6) % 100 < 14 ? tWallBroken : tWallTall);
            }

            // Dinding depan (rendah): barat daya di r = N, tenggara di c = N
            for (int c = -1; c <= N; c++) solid.SetTile(ToCell(c, N), tWallLow);
            for (int r = -1; r < N; r++)
            {
                bool isEntrance = r >= layout.entrance.from && r <= layout.entrance.to;
                if (!isEntrance) solid.SetTile(ToCell(N, r), tWallLow);
            }

            // Panggung (bisa dinaiki) + patung dan properti di atasnya
            var dais = layout.dais;
            bool tiered = dais.hiC1 > 0;
            for (int c = dais.c0; c <= dais.c1; c++)
                for (int r = dais.r0; r <= dais.r1; r++)
                {
                    TileBase dt = tDais;
                    if (tiered) dt = c <= dais.hiC1 ? tDaisHi : (c <= dais.midC1 ? tDaisMid : tDaisLow);
                    solid.SetTile(ToCell(c, r), dt);
                }

            var allProps = new List<PropDto>();
            if (dais.statues != null) foreach (var st in dais.statues) allProps.Add(new PropDto { type = "statue", c = st.c, r = st.r });
            if (dais.props != null) allProps.AddRange(dais.props);

            var daisRoot = new GameObject("Dais");
            daisRoot.transform.SetParent(root.transform, false);
            var propsRoot = new GameObject("Props").transform;
            propsRoot.SetParent(daisRoot.transform, false);

            float hiH = BlockHeight(tiered ? sDaisHi : sDais);
            foreach (var p in allProps)
            {
                // Petak di bawah properti diberi collider supaya pemain tidak menembus patung/altar.
                TileBase under = tDaisSolid;
                if (tiered) under = p.c <= dais.hiC1 ? tDaisHiSolid : (p.c <= dais.midC1 ? tDaisMidSolid : tDaisLowSolid);
                Sprite ps;
                propSprites.TryGetValue(p.type, out ps);
                if (ps == null)
                {
                    // Tanpa art: patung memakai sprite gabungan lama, properti lain dilewati.
                    if (p.type == "statue") solid.SetTile(ToCell(p.c, p.r), tiered ? tDaisStatueHi : tDaisStatue);
                    else Debug.LogWarning("Sprite properti tidak ditemukan: prop_" + p.type + ".png");
                    continue;
                }
                solid.SetTile(ToCell(p.c, p.r), under);
                float cellH = TierHeight(dais, p.c, tiered);
                BuildProp(propsRoot, p, ps, cellH - hiH);
            }

            BuildDaisElevation(daisRoot, root.transform, dais, tiered);
            if (dais.banners != null) BuildBanners(daisRoot.transform, dais.banners);

            // Anak tangga di sisi panggung yang menghadap ruangan (seperti di sketsa).
            for (int r = layout.dais.r0; r <= layout.dais.r1; r++)
                if (IsStep(layout.dais, layout.dais.c1 + 1, r))
                    solid.SetTile(ToCell(layout.dais.c1 + 1, r), tStep);

            // Pilar dan puing
            foreach (var p in layout.pillars)
                solid.SetTile(ToCell(p.c, p.r), p.tall ? tPillarTall : tPillarShort);
            foreach (var d in layout.decor)
                solid.SetTile(ToCell(d.c, d.r), PickDecor(d.c, d.r, tDecor, tDecorVar));

            // Pintu
            var exitDoor = BuildDoor(root.transform, solid, "ExitDoor", layout.exitDoor, true, sDoorExit, true);
            var entranceDoor = BuildDoor(root.transform, solid, "EntranceDoor", layout.entrance, false, sDoorGate, false);

            // Titik-titik
            var pointsRoot = new GameObject("Points").transform;
            pointsRoot.SetParent(root.transform, false);

            var playerSpawn = MakePoint(pointsRoot, "PlayerSpawn", "P", StagePointKind.PlayerSpawn,
                CellCenter(layout.playerSpawn.c, layout.playerSpawn.r), true);

            var enemyList = new List<Transform>();
            for (int i = 0; i < layout.enemySpawns.Length; i++)
            {
                var e = layout.enemySpawns[i];
                enemyList.Add(MakePoint(pointsRoot, "EnemySpawn_" + (i + 1), (i + 1).ToString(),
                    StagePointKind.EnemySpawn, CellCenter(e.c, e.r), true));
            }

            var chestList = new List<Transform>();
            foreach (var ch in layout.chestSpots)
            {
                chestList.Add(MakePoint(pointsRoot, "ChestSpot_" + ch.id, ch.id,
                    StagePointKind.ChestSpot, CellCenter(ch.c, ch.r), ch.fromSketch));
            }

            // Obor dan cahaya
            BuildTorches(root.transform, layout.torches);

            // Controller
            var ctrlGO = new GameObject("StageController");
            ctrlGO.transform.SetParent(root.transform, false);
            var sc = ctrlGO.AddComponent<StageController>();
            sc.enemySpawns = enemyList.ToArray();
            sc.chestSpots = chestList.ToArray();
            sc.playerSpawn = playerSpawn;
            sc.entranceDoor = entranceDoor;
            sc.exitDoor = exitDoor;
            sc.elevation = daisRoot.GetComponent<ElevationMap>();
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
            Debug.Log("Stage 1 selesai dibangun. Tambahkan pemain (tag Player) dan isi field 'Player' di StageController.");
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

        // ---------- Pintu ----------

        static RoomDoor BuildDoor(Transform parent, Tilemap solid, string name, DoorDto dto, bool startLocked, Sprite sprite, bool withTrigger)
        {
            var doorGO = new GameObject(name);
            doorGO.transform.SetParent(parent, false);
            var door = doorGO.AddComponent<RoomDoor>();
            door.startLocked = startLocked;

            var blockers = new List<Collider2D>();
            var cellList = new List<Vector3Int>();
            var closedTiles = new List<TileBase>();
            var openTiles = new List<TileBase>();

            // Pintu keluar di dinding timur laut (r = -1, c = from..to). Pintu masuk di dinding tenggara (c = N, r = from..to).
            bool ne = dto.wall == "NE";
            for (int i = dto.from; i <= dto.to; i++)
            {
                int c = ne ? i : N;
                int r = ne ? -1 : i;

                var cell = new GameObject(name + "_cell" + i);
                cell.transform.SetParent(doorGO.transform, false);
                cell.transform.position = CellCenter(c, r);

                // Visual pintu berupa petak di Tilemap yang sama dengan dinding, supaya urutan gambarnya konsisten.
                bool useArt = ne && artDoorClosedL != null;
                bool leftCell = i == dto.from;
                var closedSprite = useArt ? (leftCell ? artDoorClosedL : artDoorClosedR) : sprite;
                cellList.Add(ToCell(c, r));
                closedTiles.Add(MakeTile(name + "_closed" + i, closedSprite, false));
                openTiles.Add(useArt ? MakeTile(name + "_open" + i, leftCell ? artDoorOpenL : artDoorOpenR, false) : null);

                var pc = cell.AddComponent<PolygonCollider2D>();
                pc.points = DiamondPoints(cell.transform.position, c, r, 1, 1);
                blockers.Add(pc);
            }

            if (withTrigger)
            {
                // Zona "lewat" menutupi seluruh bukaan pintu; hanya aktif saat pintu terbuka.
                var trig = doorGO.AddComponent<PolygonCollider2D>();
                trig.isTrigger = true;
                int span = dto.to - dto.from + 1;
                trig.points = ne
                    ? DiamondPoints(Vector3.zero, dto.from, -1, span, 1)
                    : DiamondPoints(Vector3.zero, N, dto.from, 1, span);
                door.passTrigger = trig;
            }

            door.tilemap = solid;
            door.cells = cellList.ToArray();
            door.closedTiles = closedTiles.ToArray();
            door.openTiles = openTiles.ToArray();
            door.blockers = blockers.ToArray();
            door.SetLocked(startLocked);   // tampilkan petak pintu sesuai keadaan awal
            return door;
        }

        // Titik sudut (relatif terhadap origin) dari persegi lantai c..c+w, r..r+d.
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

        static void BuildTorches(Transform parent, TorchDto[] torches)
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
                sr.sortingOrder = 2;
                if (litMat != null) sr.sharedMaterial = litMat;

                AddLight2D(go, "Point", 1.4f, 4.5f, new Color(1f, 0.62f, 0.25f));
            }

            var globalGO = new GameObject("GlobalLight");
            globalGO.transform.SetParent(parent, false);
            AddLight2D(globalGO, "Global", 0.3f, 0f, new Color(0.55f, 0.6f, 0.85f));
        }

        // Light2D hanya ada di URP. Dipanggil lewat refleksi supaya skrip ini tetap bisa dikompilasi tanpa URP.
        static void AddLight2D(GameObject go, string lightType, float intensity, float outerRadius, Color color)
        {
            var t = FindType("UnityEngine.Rendering.Universal.Light2D");
            if (t == null)
            {
                Debug.LogWarning("Light2D (URP) tidak ditemukan. Obor dibuat tanpa cahaya. Pakai template 2D (URP) untuk efek cahaya.");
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

        // Mencari tipe di semua assembly, karena nama assembly URP berbeda antar versi Unity.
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
            cam.backgroundColor = new Color(0.078f, 0.067f, 0.059f);
            cam.clearFlags = CameraClearFlags.SolidColor;

            if (cam.GetComponent<CrownCatacombs.Stage.CameraFollow>() == null)
                cam.gameObject.AddComponent<CrownCatacombs.Stage.CameraFollow>();

            // Urutan gambar isometric: semakin ke bawah layar, semakin di depan.
            cam.transparencySortMode = TransparencySortMode.CustomAxis;
            cam.transparencySortAxis = new Vector3(0f, 1f, 0f);
            UnityEngine.Rendering.GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
            UnityEngine.Rendering.GraphicsSettings.transparencySortAxis = new Vector3(0f, 1f, 0f);

            SetupRenderer2DSort();
        }

        // URP 2D Renderer mengabaikan pengaturan urutan gambar kamera dan memakai pengaturan di asset
        // "2D Renderer Data". Tanpa ini, petak yang bersebelahan bisa tergambar dengan urutan salah
        // (panggung terlihat seperti kubus bertumpuk). Di sini diset ke Custom Axis (0,1,0).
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

        // mode: 0 = pivot dasar petak (blok), 1 = tengah, 2 = custom py
        static Sprite Art(string file, Sprite fallback, int mode, float py = 0.5f)
        {
            string path = ArtDir + "/" + file + ".png";
            if (!File.Exists(path)) return fallback;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var bytes = File.ReadAllBytes(path);
            var probe = new Texture2D(2, 2);
            probe.LoadImage(bytes);
            int h = probe.height;
            UnityEngine.Object.DestroyImmediate(probe);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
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

        static void LoadArt()
        {
            if (!Directory.Exists(ArtDir))
            {
                Debug.LogWarning("Folder art tidak ada (" + ArtDir + "), memakai placeholder.");
                artFloors = new[] { sFloorA, sFloorB };
                artDecor = new[] { sDecor };
                artRitual = null;
                artTorchLoaded = false;
                sDaisHi = sDaisMid = sDaisLow = sDais;
                sDaisStatueHi = sDaisStatue;
                propSprites.Clear();
                artBanner = null;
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
            sFloorShadowA = Art("floor_shadow_a", sFloorShadowA, 1);
            sFloorShadowB = Art("floor_shadow_b", sFloorShadowB, 1);

            sWallTall = Art("wall_tall", sWallTall, 0);
            artWallBroken = Art("wall_broken", null, 0);
            sWallAlcove = Art("wall_alcove", sWallAlcove, 0);
            sWallGate = Art("wall_gate", sWallGate, 0);
            sWallLow = Art("wall_low", sWallLow, 0);
            sPillarTall = Art("pillar_tall", sPillarTall, 0);
            sPillarShort = Art("pillar_short", sPillarShort, 0);

            sDais = Art("dais", sDais, 0);
            sStep = Art("step", sStep, 0);
            sDaisStatue = Art("dais_statue", sDaisStatue, 0);
            sDaisHi = Art("dais_hi", sDais, 0);
            sDaisMid = Art("dais_mid", sDais, 0);
            sDaisLow = Art("dais_low", sDais, 0);
            sDaisStatueHi = Art("dais_statue_hi", sDaisStatue, 0);

            propSprites.Clear();
            foreach (var n in new[] { "statue", "altar_l", "altar_r", "candles", "urn_a", "urn_b" })
            {
                var sp = Art("prop_" + n, null, 0);
                if (sp != null) propSprites[n] = sp;
            }
            artBanner = Art("banner", null, 2, 1f);   // pivot di gantungan (atas)

            artRitual = new Sprite[ritualN, ritualN];
            for (int i = 0; i < ritualN; i++)
                for (int j = 0; j < ritualN; j++)
                    artRitual[i, j] = Art("ritual_" + i + "_" + j, null, 1);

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

            sChest = Art("chest", sChest, 0);
            sKey = Art("key", sKey, 2, 0.2f);
            var torch = Art("torch", null, 1);
            if (torch != null) { sTorch = torch; artTorchLoaded = true; }
            else artTorchLoaded = false;
        }

        // size > 0: blok persegi size x size di sekitar pusat; selain itu lingkaran berdasarkan radius.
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
            var key = "Ritual_" + i + "_" + j;
            return MakeTile(key, artRitual[i, j], false);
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

        // ---------- Generate sprite placeholder ----------

        static void GenerateSprites()
        {
            Color32 edge = Hex("#2b2822");

            sFloorA = BlockSprite("floorA", 32, 0, 0, 1f, Hex("#8f887a"), Hex("#8f887a"), Hex("#8f887a"), Hex("#7a7366"));
            sFloorB = BlockSprite("floorB", 32, 0, 0, 1f, Hex("#878071"), Hex("#878071"), Hex("#878071"), Hex("#7a7366"));
            sRitual = BlockSprite("ritual", 32, 0, 0, 1f, Hex("#5d4a78"), Hex("#5d4a78"), Hex("#5d4a78"), Hex("#b8a2d8"));

            sWallTall = BlockSprite("wallTall", 128, 0, 96, 1f, Hex("#6a655c"), Hex("#4f4b44"), Hex("#5d5850"), edge);
            sWallAlcove = BlockSprite("wallAlcove", 128, 0, 96, 1f, Hex("#4a463f"), Hex("#2a2723"), Hex("#33302b"), edge);
            sWallGate = BlockSprite("wallGate", 128, 0, 96, 1f, Hex("#566271"), Hex("#3a4350"), Hex("#445060"), edge);
            sWallLow = BlockSprite("wallLow", 48, 0, 16, 1f, Hex("#6a655c"), Hex("#4f4b44"), Hex("#5d5850"), edge);

            // Panggung: dibuat lebih tinggi dan sisinya lebih gelap dari lantai supaya tidak terlihat mengambang.
            sDais = BlockSprite("dais", 52, 0, 20, 1f, Hex("#b3aa95"), Hex("#6f6858"), Hex("#7f7766"), edge);
            sStep = BlockSprite("step", 42, 0, 10, 1f, Hex("#a39a86"), Hex("#6f6858"), Hex("#7f7766"), edge);
            sFloorShadowA = BlockSprite("floorShadowA", 32, 0, 0, 1f, Hex("#6b665b"), Hex("#6b665b"), Hex("#6b665b"), Hex("#5f5a50"));
            sFloorShadowB = BlockSprite("floorShadowB", 32, 0, 0, 1f, Hex("#656055"), Hex("#656055"), Hex("#656055"), Hex("#5f5a50"));

            // Panggung + patung: dua blok ditumpuk dalam satu sprite.
            {
                int h = 80;
                var px = new Color32[PxW * h];
                DrawBlock(px, h, 0, 20, 1f, Hex("#b3aa95"), Hex("#6f6858"), Hex("#7f7766"), edge);
                DrawBlock(px, h, 20, 34, 0.45f, Hex("#c2baa6"), Hex("#8f8774"), Hex("#a39b88"), edge);
                sDaisStatue = SaveSprite("daisStatue", px, h, new Vector2(0.5f, 16f / h));
            }

            sPillarShort = BlockSprite("pillarShort", 64, 0, 30, 0.55f, Hex("#c2baa6"), Hex("#8f8774"), Hex("#a39b88"), edge);
            sPillarTall = BlockSprite("pillarTall", 80, 0, 46, 0.55f, Hex("#c2baa6"), Hex("#8f8774"), Hex("#a39b88"), edge);
            sDecor = BlockSprite("decor", 40, 0, 8, 0.4f, Hex("#a79f8d"), Hex("#76705f"), Hex("#857e6c"), edge);

            sDoorExit = BlockSprite("doorExit", 128, 0, 96, 1f, Hex("#d2ad5c"), Hex("#8a6a2c"), Hex("#9d7a34"), Hex("#4a3710"));
            sDoorGate = BlockSprite("doorGate", 56, 0, 24, 1f, Hex("#6f7b88"), Hex("#4f5a66"), Hex("#5a6672"), edge);

            sEnemy = ShapeSprite("markerEnemy", 28, 28, Hex("#c0392b"), Hex("#ffffff"), true, new Vector2(0.5f, 0.15f));
            sChest = ShapeSprite("markerChest", 32, 24, Hex("#e0a82e"), Hex("#5a3d05"), false, new Vector2(0.5f, 0.2f));
            sKey = ShapeSprite("markerKey", 20, 20, Hex("#f6d84a"), Hex("#7a5f00"), true, new Vector2(0.5f, 0.2f));
            sTorch = ShapeSprite("markerTorch", 16, 16, Hex("#f2a623"), Hex("#e85d24"), true, new Vector2(0.5f, 0.5f));

            AssetDatabase.Refresh();
        }

        // ---------- Panggung yang bisa dinaiki ----------

        // Tinggi blok (dalam unit) dari sprite blok: tinggi tekstur - 32 px diamond, dibagi 64 px/unit.
        static float BlockHeight(Sprite s)
        {
            if (s == null) return 0f;
            return Mathf.Max(0f, (s.rect.height - 32f) / PxW);
        }

        static float TierHeight(DaisDto d, int c, bool tiered)
        {
            if (!tiered) return BlockHeight(sDais);
            if (c <= d.hiC1) return BlockHeight(sDaisHi);
            if (c <= d.midC1) return BlockHeight(sDaisMid);
            return BlockHeight(sDaisLow);
        }

        // Properti di atas panggung: SpriteRenderer terpisah (order 2) yang diurutkan dari titik pivot di lantai,
        // supaya pemain yang berdiri di panggung bisa tampil di depan atau di belakangnya dengan benar.
        // Sprite prop_*.png digambar seolah berdiri di tingkat atas; yOffset menyesuaikan kalau ditaruh di tingkat lain.
        static void BuildProp(Transform parent, PropDto p, Sprite sprite, float yOffset)
        {
            var go = new GameObject("Prop_" + p.type + "_" + p.c + "_" + p.r);
            go.transform.SetParent(parent, false);
            go.transform.position = CellCenter(p.c, p.r) + new Vector3(0f, yOffset, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 2;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            if (litMat != null) sr.sharedMaterial = litMat;

            if (p.type == "candles")
            {
                var l = new GameObject("CandleLight");
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(0f, BlockHeight(sDaisHi) + 0.45f, 0f);
                AddLight2D(l, "Point", 0.9f, 1.8f, new Color(1f, 0.72f, 0.4f));
            }
            else if (p.type == "altar_r")
            {
                var l = new GameObject("RitualGlow");
                l.transform.SetParent(go.transform, false);
                l.transform.localPosition = new Vector3(0f, BlockHeight(sDaisHi) + 0.3f, 0f);
                AddLight2D(l, "Point", 0.6f, 1.2f, new Color(0.65f, 0.45f, 0.95f));
            }
        }

        // ElevationMap + batas samping panggung. Sisi depan (tenggara) seluruhnya tangga, jadi dibiarkan terbuka.
        // Sisi timur laut dan barat daya diberi EdgeCollider2D supaya pemain hanya naik lewat tangga.
        static void BuildDaisElevation(GameObject daisRoot, Transform stageRoot, DaisDto d, bool tiered)
        {
            var em = daisRoot.AddComponent<ElevationMap>();
            em.origin = stageRoot;
            em.gridSize = N;
            em.c0 = d.c0; em.c1 = d.c1; em.r0 = d.r0; em.r1 = d.r1;
            em.hiC1 = tiered ? d.hiC1 : -1;
            em.midC1 = tiered ? d.midC1 : -1;
            em.hiHeight = BlockHeight(tiered ? sDaisHi : sDais);
            em.midHeight = BlockHeight(tiered ? sDaisMid : sDais);
            em.lowHeight = BlockHeight(tiered ? sDaisLow : sDais);

            var edges = new GameObject("DaisEdges");
            edges.transform.SetParent(daisRoot.transform, false);
            var ne = edges.AddComponent<EdgeCollider2D>();
            ne.points = new Vector2[] { FloorToWorld(d.c0, d.r0), FloorToWorld(d.c1 + 1, d.r0) };
            var sw = edges.AddComponent<EdgeCollider2D>();
            sw.points = new Vector2[] { FloorToWorld(d.c0, d.r1 + 1), FloorToWorld(d.c1 + 1, d.r1 + 1) };
        }

        // Bendera kerajaan yang sobek, tergantung di dinding barat laut di belakang panggung.
        static void BuildBanners(Transform parent, float[] positions)
        {
            if (artBanner == null) { Debug.LogWarning("banner.png tidak ditemukan, bendera dilewati."); return; }
            var bannerRoot = new GameObject("Banners").transform;
            bannerRoot.SetParent(parent, false);
            for (int i = 0; i < positions.Length; i++)
            {
                var go = new GameObject("Banner_" + (i + 1));
                go.transform.SetParent(bannerRoot, false);
                go.transform.position = FloorToWorld(0f, positions[i]) + new Vector3(0f, 1.45f, 0f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = artBanner;
                sr.sortingOrder = 2;
                if (litMat != null) sr.sharedMaterial = litMat;
            }
        }

        // Anak tangga: sisi panggung yang menghadap ruangan (tenggara), dua di dekat tiap patung.
        static bool IsStep(DaisDto d, int c, int r)
        {
            if (d.hiC1 > 0) return false;    // panggung bertingkat: tangga ada di tingkat panggung itu sendiri
            if (c != d.c1 + 1) return false;
            return (r >= d.r0 + 1 && r <= d.r0 + 4) || (r >= d.r1 - 3 && r <= d.r1);
        }

        // Petak lantai yang digelapkan sebagai bayangan di kaki panggung.
        static bool IsDaisShadow(DaisDto d, int c, int r)
        {
            if (IsStep(d, c, r)) return false;
            bool se = c == d.c1 + 1 && r >= d.r0 && r <= d.r1;
            bool sw = r == d.r1 + 1 && c >= d.c0 && c <= d.c1 + 1;
            return se || sw;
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

        // Menggambar blok isometric (diamond + dua sisi) ke array piksel.
        // pad = jarak dasar blok dari tepi bawah sprite, height = tinggi blok, s = skala jejak (1 = satu petak penuh).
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

                    // Sisi atas
                    float ft = Mathf.Abs(dx) / (32f * s) + Mathf.Abs(fy - cyT) / (16f * s);
                    if (ft <= 1f)
                    {
                        px[y * PxW + x] = ft > 0.9f ? edge : top;
                        continue;
                    }

                    // Sisi kiri / kanan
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
            // Pivot = pusat diamond dasar, supaya sprite pas di tengah petak.
            return SaveSprite(name, px, texH, new Vector2(0.5f, (pad + 16f) / texH));
        }

        static Sprite ShapeSprite(string name, int w, int h, Color32 fill, Color32 border, bool circle, Vector2 pivot)
        {
            // Lebar penuh PxW supaya konsisten dengan SaveSprite; bentuk digambar di tengah.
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

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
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
