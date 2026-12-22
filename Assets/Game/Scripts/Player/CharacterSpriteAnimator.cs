using System;
using UnityEngine;

namespace CrownCatacombs.Player
{
    // Animator sprite 8 arah tanpa Animator Controller.
    // Pasang di objek anak yang punya SpriteRenderer (misalnya Player > Visual).
    // - Otomatis idle/walk dari kecepatan Rigidbody2D induk.
    // - Arah hadap mengikuti arah gerak (WASD), kecuali diatur lewat Face()/FaceTowards() (misalnya ke mouse saat menyerang).
    // - Animasi sekali jalan: PlayOnce("attack"), PlayOnce("dodge"), PlayOnce("hurt"), Die().
    [RequireComponent(typeof(SpriteRenderer))]
    public class CharacterSpriteAnimator : MonoBehaviour
    {
        public CharacterSpriteSet spriteSet;
        [Tooltip("Rigidbody2D yang menggerakkan karakter. Kosong = dicari di objek induk.")]
        public Rigidbody2D body;
        [Tooltip("Kecepatan minimum supaya dianggap berjalan.")]
        public float walkThreshold = 0.05f;
        [Tooltip("Gerak isometric: komponen Y kecepatan dikali 2 sebelum menentukan arah, supaya arah diagonal tepat.")]
        public bool isometricCorrection = true;
        [Tooltip("Hadap ke arah gerak saat berjalan.")]
        public bool faceMovement = true;

        public string CurrentAnim { get; private set; } = "idle";
        public bool IsDead { get; private set; }
        public bool IsBusy => oneShot != null;
        public Vector2 Facing => facing;

        SpriteRenderer sr;
        Vector2 facing = Vector2.down;
        Vector2 lastPos;
        Vector2 smoothedVel;
        float timer;
        int frame;
        CharacterSpriteSet.SpriteAnim current;
        CharacterSpriteSet.SpriteAnim oneShot;
        int segStart, segEnd = -1;      // bagian animasi yang sedang diputar (-1 = seluruh animasi)
        bool segLoop;
        Action onOneShotDone;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            if (body == null) body = GetComponentInParent<Rigidbody2D>();
            lastPos = MoverPosition();
            SetAnim("idle", true);
        }

        // ---------- API untuk script lain ----------

        public void Face(Vector2 dir)
        {
            if (dir.sqrMagnitude > 0.0001f) facing = dir.normalized;
        }

        public void FaceTowards(Vector3 worldPoint)
        {
            Vector2 v = worldPoint - transform.position;
            if (isometricCorrection) v.y *= 2f;      // samakan dengan arah gerak di grid isometric
            Face(v);
        }

        // Mainkan animasi sekali (attack, dodge, hurt). onDone dipanggil saat selesai.
        public void PlayOnce(string animName, Action onDone = null)
        {
            if (IsDead || spriteSet == null) return;
            var a = spriteSet.Get(animName);
            if (a == null) { Debug.LogWarning("Animasi '" + animName + "' tidak ada di " + spriteSet.name); return; }
            oneShot = a; onOneShotDone = onDone;
            SetAnim(animName, true);
        }

        // Putar sebagian animasi saja, misalnya satu gerakan combo (frame 2-3) atau loop mengisi tenaga (frame 0-1).
        public void PlaySegment(string animName, int start, int count, bool loop = false, Action onDone = null)
        {
            if (IsDead || spriteSet == null) return;
            var a = spriteSet.Get(animName);
            if (a == null) { Debug.LogWarning("Animasi '" + animName + "' tidak ada di " + spriteSet.name); return; }
            oneShot = a; onOneShotDone = onDone;
            current = a; CurrentAnim = animName;
            segStart = Mathf.Max(0, start); segEnd = segStart + Mathf.Max(1, count) - 1; segLoop = loop;
            frame = segStart; timer = 0f;
            Apply();
        }

        // Hentikan animasi sekali jalan yang sedang diputar (misalnya mengisi tenaga dibatalkan).
        public void StopOneShot()
        {
            if (IsDead || oneShot == null) return;
            oneShot = null; onOneShotDone = null;
            SetAnim("idle", true);
        }

        public void Die(Action onDone = null)
        {
            if (IsDead) return;
            PlayOnce("death", onDone);
            IsDead = true;
        }

        // Dipanggil saat respawn / ulang stage.
        public void Revive()
        {
            lastPos = MoverPosition(); smoothedVel = Vector2.zero;
            IsDead = false; oneShot = null; onOneShotDone = null;
            SetAnim("idle", true);
        }

        // ---------- Loop ----------

        void Update()
        {
            if (spriteSet == null) return;

            Vector2 vel = CurrentVelocity();          // selalu dihitung supaya posisi terakhir tetap terbaru
            if (oneShot == null && !IsDead)
            {
                Vector2 v = vel;
                if (isometricCorrection) v.y *= 2f;
                bool moving = v.magnitude > walkThreshold;
                if (moving && faceMovement) Face(v);
                SetAnim(moving ? "walk" : "idle", false);
            }

            if (current == null) return;
            timer += Time.deltaTime;
            float step = 1f / Mathf.Max(1f, current.fps);
            while (timer >= step)
            {
                timer -= step;
                frame++;
                int count = FrameCount(current);
                int first = segEnd >= 0 ? segStart : 0;
                int last = segEnd >= 0 ? Mathf.Min(segEnd, count - 1) : count - 1;
                bool loop = segEnd >= 0 ? segLoop : current.loop;
                if (frame > last)
                {
                    if (loop) frame = first;
                    else
                    {
                        frame = last;
                        if (oneShot != null) FinishOneShot();
                        break;
                    }
                }
            }
            Apply();
        }

        // Kecepatan dihitung dari perpindahan posisi, bukan dari Rigidbody2D.linearVelocity,
        // supaya tetap benar walaupun script gerak memakai MovePosition() atau transform.position.
        Vector2 MoverPosition()
        {
            return body != null ? body.position : (Vector2)(transform.parent != null ? transform.parent.position : transform.position);
        }

        Vector2 CurrentVelocity()
        {
            Vector2 pos = MoverPosition();
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector2 raw = (pos - lastPos) / dt;
            lastPos = pos;
            if (body != null && body.linearVelocity.sqrMagnitude > raw.sqrMagnitude) raw = body.linearVelocity;
            // sedikit diperhalus supaya tidak berkedip antara idle dan walk di antara langkah fisika
            smoothedVel = Vector2.Lerp(smoothedVel, raw, 1f - Mathf.Exp(-20f * dt));
            return smoothedVel;
        }

        void FinishOneShot()
        {
            var cb = onOneShotDone;
            bool wasDeath = oneShot != null && oneShot.name == "death";
            oneShot = null; onOneShotDone = null;
            if (!wasDeath) SetAnim("idle", true);
            if (cb != null) cb();
        }

        void SetAnim(string animName, bool restart)
        {
            if (!restart && CurrentAnim == animName && current != null) return;
            var a = spriteSet != null ? spriteSet.Get(animName) : null;
            if (a == null) return;
            current = a; CurrentAnim = animName;
            frame = 0; timer = 0f; segEnd = -1;
            Apply();
        }

        int FrameCount(CharacterSpriteSet.SpriteAnim a)
        {
            var f = a.dirs != null && a.dirs.Length > 0 && a.dirs[0] != null ? a.dirs[0].frames : null;
            return f != null ? f.Length : 0;
        }

        void Apply()
        {
            if (current == null || sr == null) return;
            bool flip;
            int d = DirIndex(facing, out flip);
            var frames = current.dirs != null && d < current.dirs.Length && current.dirs[d] != null ? current.dirs[d].frames : null;
            if (frames == null || frames.Length == 0) return;
            sr.sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
            sr.flipX = flip;
        }

        // 8 sektor 45 derajat -> 5 arah gambar + flip untuk sisi kiri.
        public static int DirIndex(Vector2 dir, out bool flip)
        {
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;   // 0 = kanan, 90 = atas
            if (ang < 0f) ang += 360f;
            int sector = Mathf.RoundToInt(ang / 45f) % 8;            // 0 E, 1 NE, 2 N, 3 NW, 4 W, 5 SW, 6 S, 7 SE
            switch (sector)
            {
                case 0: flip = false; return 2;   // E
                case 1: flip = false; return 3;   // NE
                case 2: flip = false; return 4;   // N
                case 3: flip = true;  return 3;   // NW = NE dibalik
                case 4: flip = true;  return 2;   // W  = E dibalik
                case 5: flip = true;  return 1;   // SW = SE dibalik
                case 6: flip = false; return 0;   // S
                default: flip = false; return 1;  // SE
            }
        }
    }
}