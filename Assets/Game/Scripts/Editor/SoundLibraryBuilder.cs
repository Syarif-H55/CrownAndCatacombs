using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CrownCatacombs.Audio;
using UnityEditor;
using UnityEngine;

namespace CrownCatacombs.EditorTools
{
    // Tools > Audio > Build Sound Library
    // Membuat / memperbarui Resources/SoundLibrary lalu mengisi setiap slot dengan AudioClip yang namanya cocok.
    // Urutan pencarian: nama slot (file "ui_hover.wav", "boss_nova.wav", ... seperti di Game/Audio/SFX/Generated),
    // lalu kata kunci paket "RPG Essentials Sound Effects - FREE!" (leohpaz) dan Kenney.
    // Slot yang sudah diisi manual (autoFilled dimatikan) tidak ditimpa.
    // Hasilnya ditulis ke Game/Audio/SoundLibrary_Report.txt supaya mudah dicek.
    public static class SoundLibraryBuilder
    {
        // kata kunci per suara, urut dari yang paling diutamakan
        static readonly Dictionary<Sfx, string[]> SfxKeys = new Dictionary<Sfx, string[]>
        {
            { Sfx.UiHover,       new[] { "hover", "cursor", "select" } },
            { Sfx.UiClick,       new[] { "confirm", "click", "accept" } },
            { Sfx.UiBack,        new[] { "decline", "cancel", "back" } },
            { Sfx.UiDenied,      new[] { "denied", "error", "wrong" } },
            { Sfx.PanelOpen,     new[] { "pause game", "pause", "menu open", "open" } },
            { Sfx.PanelClose,    new[] { "unpause", "resume", "close" } },
            { Sfx.UseItem,       new[] { "use item", "potion", "drink", "bottle" } },

            { Sfx.Footstep,      new[] { "step stone", "stone step", "steps stone", "footstep stone", "stone", "footstep", "step" } },
            { Sfx.Swing,         new[] { "attack", "swing", "swoosh", "whoosh" } },
            { Sfx.SwingFinisher, new[] { "slash", "attack" } },
            { Sfx.HeavyCharged,  new[] { "charge", "buff" } },
            { Sfx.HeavyRelease,  new[] { "impact", "slash" } },
            { Sfx.HitEnemy,      new[] { "hit", "impact" } },
            { Sfx.PlayerHurt,    new[] { "flesh", "hurt", "damage" } },
            { Sfx.Dodge,         new[] { "miss", "evade", "dodge", "jump" } },
            { Sfx.ParryTry,      new[] { "unequip", "equip", "unsheathe" } },
            { Sfx.ParrySuccess,  new[] { "block", "parry", "clang", "shield" } },
            { Sfx.PlayerDeath,   new[] { "player death", "defeat", "die" } },

            { Sfx.EnemyAlert,    new[] { "encounter", "alert" } },
            { Sfx.EnemyWindup,   new[] { "unsheathe", "draw", "equip" } },
            { Sfx.SkeletonSlash, new[] { "slash", "attack" } },
            { Sfx.GhoulLunge,    new[] { "claw", "bite" } },
            { Sfx.CultistCast,   new[] { "poison", "debuff", "spell", "wind" } },
            { Sfx.OrbBurst,      new[] { "impact", "earth", "poison" } },
            { Sfx.EnemyDeath,    new[] { "enemy death", "monster death", "death" } },

            { Sfx.BossAwaken,    new[] { "boss", "roar", "encounter" } },
            { Sfx.BossSlash,     new[] { "slash", "attack" } },
            { Sfx.BossDash,      new[] { "flee", "wind", "whoosh" } },
            { Sfx.BossNova,      new[] { "thunder", "earth", "explosion" } },
            { Sfx.BossPhase2,    new[] { "debuff", "charge" } },
            { Sfx.BossDeath,     new[] { "enemy death", "death" } },

            { Sfx.CardFlip,      new[] { "cards flip", "card flip", "page", "paper", "flip" } },
            { Sfx.CardPick,      new[] { "cards deal one", "deal one", "confirm" } },
            { Sfx.CardDeal,      new[] { "cards deal four", "deal four", "deal" } },
            { Sfx.CardFan,       new[] { "cards fan spread", "fan spread", "fan" } },
            { Sfx.CardReplace,   new[] { "cards deck drop", "deck drop", "stack square" } },
            { Sfx.ChestOpen,     new[] { "chest", "buy", "sell", "coin" } },
            { Sfx.Reroll,        new[] { "riffle shuffle", "shuffle", "deck cut" } },
            { Sfx.Discard,       new[] { "card sweep", "sweep", "decline" } },
            { Sfx.PassiveUpgrade,new[] { "level up", "attack buff", "buff" } },
            { Sfx.FireCast,      new[] { "fire cast", "fire" } },
            { Sfx.Explosion,     new[] { "fire explosion", "explosion" } },
            { Sfx.BloodCast,     new[] { "blood", "flesh" } },
            { Sfx.Heal,          new[] { "healing", "heal" } },
            { Sfx.BuffAttack,    new[] { "attack buff", "buff" } },
            { Sfx.BuffDefense,   new[] { "defense buff", "defence buff", "shield", "buff" } },
            { Sfx.Curse,         new[] { "debuff", "curse", "poison" } },
            { Sfx.ShadowStep,    new[] { "teleport", "wind", "whoosh" } },
            { Sfx.Stealth,       new[] { "sleep", "stealth", "debuff" } },
            { Sfx.Revive,        new[] { "revive", "resurrect" } },
            { Sfx.BurnStart,     new[] { "burn", "fire" } },

            { Sfx.StageStart,    new[] { "stage start", "encounter" } },
            { Sfx.KeyPickup,     new[] { "key", "pickup", "coin", "buy" } },
            { Sfx.DoorOpen,      new[] { "door", "unpause" } },
            { Sfx.PrincessFreed, new[] { "revive", "fanfare", "heal" } },
            { Sfx.Victory,       new[] { "victory", "fanfare", "jingle" } },
            { Sfx.GameOver,      new[] { "game over", "gameover", "defeat", "flee" } },
        };

        static readonly Dictionary<Sfx, float> SfxVolume = new Dictionary<Sfx, float>
        {
            { Sfx.UiHover, 0.35f }, { Sfx.Footstep, 0.35f }, { Sfx.EnemyAlert, 0.5f }, { Sfx.HitEnemy, 0.7f },
            { Sfx.Swing, 0.6f }, { Sfx.CardFlip, 0.5f }, { Sfx.BurnStart, 0.5f }, { Sfx.EnemyWindup, 0.45f },
        };

        static readonly Dictionary<Sfx, float> SfxInterval = new Dictionary<Sfx, float>
        {
            { Sfx.UiHover, 0.06f }, { Sfx.HitEnemy, 0.05f }, { Sfx.EnemyDeath, 0.08f }, { Sfx.EnemyAlert, 0.4f },
            { Sfx.Footstep, 0.18f }, { Sfx.BurnStart, 0.25f }, { Sfx.Curse, 0.1f }, { Sfx.Heal, 0.2f },
        };

        static readonly Dictionary<Music, string[]> MusicKeys = new Dictionary<Music, string[]>
        {
            { Music.Stage1, new[] { "stage1", "stage 1", "temple" } },
            { Music.Stage2, new[] { "stage2", "stage 2", "fortress" } },
            { Music.Stage3, new[] { "stage3", "stage 3", "sanctum", "crystal" } },
            { Music.Boss, new[] { "boss phase 1", "boss phase1", "boss 1", "boss1", "boss" } },
            { Music.BossPhase2, new[] { "boss phase 2", "boss phase2", "phase 2", "phase2", "boss2", "boss 2" } },
            { Music.Victory, new[] { "victory", "ending", "triumph" } },
        };

        [MenuItem("Tools/Audio/Build Sound Library")]
        public static void Build()
        {
            const string dir = "Assets/Game/Audio/Resources";
            if (!AssetDatabase.IsValidFolder("Assets/Game/Audio")) AssetDatabase.CreateFolder("Assets/Game", "Audio");
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Game/Audio", "Resources");
            string path = dir + "/SoundLibrary.asset";
            var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(path);
            if (lib == null) { lib = ScriptableObject.CreateInstance<SoundLibrary>(); AssetDatabase.CreateAsset(lib, path); }

            // semua AudioClip di project (bukan Packages), dibagi pendek (efek) dan panjang (musik)
            var all = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Select(p => new Clip { path = p, clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p) })
                .Where(c => c.clip != null).ToList();
            foreach (var c in all) c.norm = Normalize(Path.GetFileNameWithoutExtension(c.path)) + " " + Normalize(Path.GetFileName(Path.GetDirectoryName(c.path)));
            var shortClips = all.Where(c => c.clip.length <= 8f).ToList();
            var longClips = all.Where(c => c.clip.length > 20f && !c.norm.Contains("main menu") && !c.norm.Contains("story")).ToList();

            var report = new StringBuilder();
            report.AppendLine("Sound Library: hasil pencocokan otomatis (" + DateTime.Now + ")");
            report.AppendLine("Ditemukan " + shortClips.Count + " efek suara dan " + longClips.Count + " musik di project.\n");
            int filled = 0, missing = 0;

            foreach (Sfx id in Enum.GetValues(typeof(Sfx)))
            {
                var e = lib.sfx.Find(x => x.id == id);
                if (e == null) { e = new SoundLibrary.SfxEntry { id = id }; lib.sfx.Add(e); }
                if (SfxVolume.TryGetValue(id, out float v) && e.autoFilled) e.volume = v;
                if (SfxInterval.TryGetValue(id, out float iv) && e.autoFilled) e.minInterval = iv;
                if (e.autoFilled)
                {
                    // nama slot dulu (misalnya file "ui_hover.wav" untuk UiHover), lalu kata kunci paket
                    var keys = new[] { Normalize(id.ToString()) }.Concat(SfxKeys[id]).ToArray();
                    var found = Match(shortClips, keys, 3);
                    e.clips = found.Select(c => c.clip).ToArray();
                    foreach (var c in found) SetSfxImport(c.path);
                }
                bool ok = e.clips != null && e.clips.Length > 0 && e.clips[0] != null;
                if (ok) filled++; else missing++;
                report.AppendLine((ok ? "[OK]     " : "[KOSONG] ") + id.ToString().PadRight(16) + (ok ? string.Join(", ", e.clips.Where(c => c != null).Select(c => c.name)) : "cari: " + string.Join(" / ", SfxKeys[id])));
            }

            report.AppendLine();
            foreach (Music id in Enum.GetValues(typeof(Music)))
            {
                if (id == Music.None) continue;
                var e = lib.music.Find(x => x.id == id);
                if (e == null) { e = new SoundLibrary.MusicEntry { id = id }; lib.music.Add(e); }
                if (e.autoFilled)
                {
                    var found = Match(longClips, MusicKeys[id], 1);
                    if (id == Music.Boss) found = found.Where(c => !MusicKeys[Music.BossPhase2].Any(k => c.norm.Contains(k))).ToList()
                                                       .DefaultIfEmpty(found.FirstOrDefault()).Where(c => c != null).ToList();
                    e.clip = found.Count > 0 ? found[0].clip : null;
                    e.loop = id != Music.Victory;
                    if (e.clip != null) SetMusicImport(found[0].path);
                }
                report.AppendLine((e.clip != null ? "[OK]     " : "[KOSONG] ") + ("Musik " + id).PadRight(16) + (e.clip != null ? e.clip.name : "beri nama file: " + MusicKeys[id][0]));
            }

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            File.WriteAllText("Assets/Game/Audio/SoundLibrary_Report.txt", report.ToString());
            AssetDatabase.Refresh();
            Selection.activeObject = lib;
            Debug.Log(report.ToString());
            EditorUtility.DisplayDialog("Build Sound Library",
                $"Efek suara terisi: {filled}, kosong: {missing}.\n\nDetail di Assets/Game/Audio/SoundLibrary_Report.txt.\n" +
                "Slot kosong boleh diisi manual di aset SoundLibrary (matikan Auto Filled supaya tidak ditimpa).", "OK");
        }

        class Clip { public string path; public AudioClip clip; public string norm; }

        static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            char prev = ' ';
            foreach (char ch in s)
            {
                char c = ch;
                if (c == '_' || c == '-' || c == '.' || c == '/' || char.IsDigit(c)) c = ' ';
                // "FireExplosion" -> "fire explosion"
                if (char.IsUpper(c) && char.IsLower(prev)) sb.Append(' ');
                sb.Append(char.ToLowerInvariant(c));
                prev = ch;
            }
            return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        // Klip pertama yang cocok dengan kata kunci paling atas; variasi lain dengan kata kunci yang sama ikut diambil.
        static List<Clip> Match(List<Clip> clips, string[] keys, int max)
        {
            foreach (var k in keys)
            {
                var hits = clips.Where(c => (" " + c.norm + " ").Contains(" " + k + " ") || c.norm.StartsWith(k + " ") || c.norm == k)
                                .OrderBy(c => c.norm.Length).Take(max).ToList();
                if (hits.Count == 0) hits = clips.Where(c => c.norm.Contains(k)).OrderBy(c => c.norm.Length).Take(max).ToList();
                if (hits.Count > 0) return hits;
            }
            return new List<Clip>();
        }

        static void SetSfxImport(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as AudioImporter;
            if (imp == null) return;
            var s = imp.defaultSampleSettings;
            if (s.loadType == AudioClipLoadType.DecompressOnLoad && s.compressionFormat == AudioCompressionFormat.ADPCM) return;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.ADPCM;
            imp.defaultSampleSettings = s;
            imp.SaveAndReimport();
        }

        static void SetMusicImport(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as AudioImporter;
            if (imp == null) return;
            var s = imp.defaultSampleSettings;
            if (s.loadType == AudioClipLoadType.Streaming) return;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            imp.defaultSampleSettings = s;
            imp.loadInBackground = true;
            imp.SaveAndReimport();
        }
    }
}
