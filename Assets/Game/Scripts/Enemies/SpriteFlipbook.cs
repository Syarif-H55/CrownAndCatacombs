using UnityEngine;

namespace CrownCatacombs.Enemies
{
    // Memutar deretan sprite sekali lalu menghapus objeknya (efek pecah bola sihir, dll).
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteFlipbook : MonoBehaviour
    {
        Sprite[] frames; float fps; float t; SpriteRenderer sr;

        public void Play(Sprite[] f, float framesPerSecond)
        {
            frames = f; fps = Mathf.Max(1f, framesPerSecond); t = 0f;
            sr = GetComponent<SpriteRenderer>();
            if (frames.Length > 0) sr.sprite = frames[0];
        }

        void Update()
        {
            if (frames == null) return;
            t += Time.deltaTime;
            int i = (int)(t * fps);
            if (i >= frames.Length) { Destroy(gameObject); return; }
            sr.sprite = frames[i];
        }
    }
}
