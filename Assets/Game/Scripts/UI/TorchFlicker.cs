using UnityEngine;
using UnityEngine.UI;

namespace CrownCatacombs.UI
{
    // Animasi api obor di UI: ganti frame sprite secara acak dan kedipkan cahaya di sekitarnya.
    public class TorchFlicker : MonoBehaviour
    {
        public Image flame;
        public Sprite[] frames;
        public float frameTime = 0.11f;
        public Image glow;
        public float glowMin = 0.65f;
        public float glowMax = 1f;
        public float glowSpeed = 3.5f;

        float timer;
        int last;
        float seed;

        void Awake()
        {
            seed = Random.value * 100f;
        }

        void Update()
        {
            if (flame != null && frames != null && frames.Length > 1)
            {
                timer += Time.unscaledDeltaTime;
                if (timer >= frameTime)
                {
                    timer = 0f;
                    int next = Random.Range(0, frames.Length - 1);
                    if (next >= last) next++;            // selalu ganti ke frame lain
                    last = next;
                    flame.sprite = frames[next];
                }
            }
            if (glow != null)
            {
                float n = Mathf.PerlinNoise(seed, Time.unscaledTime * glowSpeed);
                var c = glow.color;
                c.a = Mathf.Lerp(glowMin, glowMax, n);
                glow.color = c;
            }
        }
    }
}
