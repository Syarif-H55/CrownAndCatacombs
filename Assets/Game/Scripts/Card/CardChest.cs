using CrownCatacombs.Combat;
using CrownCatacombs.Gameplay;
using CrownCatacombs.UI;
using UnityEngine;

namespace CrownCatacombs.Cards
{
    // Chest yang bisa dibuka dengan E: memberi 1 kartu pasif acak.
    // Stage 1: tingkat I. Stage 2: tingkat II (70%) atau III (30%). Dipasang otomatis oleh CardRunDirector
    // setiap kali StageController membuat chest (Stage 3 tidak punya chest).
    public class CardChest : MonoBehaviour
    {
        public float openDistance = 0.9f;        // jarak di ruang datar (petak)
        public KeyCode key = KeyCode.E;

        bool opened;
        Transform player;
        GameObject prompt;
        SpriteRenderer sprite;

        void Start()
        {
            sprite = GetComponentInChildren<SpriteRenderer>();
            prompt = MakePrompt();
            prompt.SetActive(false);
        }

        void Update()
        {
            if (opened) return;
            if (player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p == null) return;
                player = p.transform;
            }
            float dist = GameInput.ScreenToFlat(player.position - transform.position).magnitude;
            bool near = dist <= openDistance && !CardChoiceUI.IsOpen && !UIPanelManager.IsAnyPanelOpen && Time.timeScale > 0f;
            if (prompt.activeSelf != near) prompt.SetActive(near);
            if (near) prompt.transform.localPosition = new Vector3(0f, 0.65f + 0.03f * Mathf.Sin(Time.time * 4f), 0f);
            if (near && UIInput.GetKeyDown(key)) Open();
        }

        void Open()
        {
            var book = player.GetComponent<SkillBook>();
            var db = CardDatabase.Load();
            if (book == null || db == null || db.passives.Count == 0)
            {
                Debug.LogWarning("CardChest: CardDatabase atau SkillBook tidak ditemukan. Jalankan Tools > Cards > Build Card Data.");
                return;
            }
            opened = true;
            CrownCatacombs.Audio.AudioManager.Play(CrownCatacombs.Audio.Sfx.ChestOpen, transform.position);
            prompt.SetActive(false);
            if (sprite != null) sprite.color = new Color(0.55f, 0.52f, 0.5f);
            CombatFx.Ring(transform.position, new Color(1f, 0.85f, 0.45f, 0.9f), 0.3f, 1.2f, 0.4f);

            int stage = Mathf.Max(1, RunState.Stage);
            SkillData last = null;
            CardChoiceUI.ShowChest(() =>
            {
                var r = new CardChoiceUI.Rolled();
                var pool = new System.Collections.Generic.List<SkillData>(db.passives);
                if (last != null && pool.Count > 1) pool.Remove(last);     // reroll memberi kartu lain
                r.card = pool[Random.Range(0, pool.Count)];
                r.tier = stage <= 1 ? 1 : (Random.value < 0.7f ? 2 : 3);
                last = r.card;
                return r;
            }, book, null);
        }

        GameObject MakePrompt()
        {
            var go = new GameObject("OpenPrompt");
            go.transform.SetParent(transform, false);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var tm = go.AddComponent<TextMesh>();
            tm.text = "[E] Buka";
            tm.font = font; tm.fontSize = 64; tm.characterSize = 0.03f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.color = new Color(1f, 0.9f, 0.6f);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = font.material; mr.sortingOrder = 60;
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(go.transform, false);
            sh.transform.localPosition = new Vector3(0.02f, -0.02f, 0f);
            var ts = sh.AddComponent<TextMesh>();
            ts.text = tm.text; ts.font = font; ts.fontSize = 64; ts.characterSize = tm.characterSize;
            ts.anchor = TextAnchor.MiddleCenter; ts.alignment = TextAlignment.Center; ts.color = new Color(0, 0, 0, 0.85f);
            var ms = sh.GetComponent<MeshRenderer>(); ms.sharedMaterial = font.material; ms.sortingOrder = 59;
            return go;
        }
    }
}
