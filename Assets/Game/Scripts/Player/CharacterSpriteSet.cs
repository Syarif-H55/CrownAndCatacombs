using System;
using UnityEngine;

namespace CrownCatacombs.Player
{
    // Kumpulan sprite animasi satu karakter: per animasi, per arah (S, SE, E, NE, N).
    // Arah kiri (SW, W, NW) memakai arah kanan yang dibalik (flipX).
    // Dibuat otomatis oleh Tools > Character > Build Prince Sprite Set.
    [CreateAssetMenu(menuName = "Crown & Catacombs/Character Sprite Set")]
    public class CharacterSpriteSet : ScriptableObject
    {
        public const int DirCount = 5;   // 0 S, 1 SE, 2 E, 3 NE, 4 N

        [Serializable]
        public class DirFrames
        {
            public Sprite[] frames;
        }

        [Serializable]
        public class SpriteAnim
        {
            public string name;
            public float fps = 10f;
            public bool loop = true;
            public DirFrames[] dirs = new DirFrames[DirCount];
        }

        public SpriteAnim[] anims;

        public SpriteAnim Get(string animName)
        {
            if (anims == null) return null;
            foreach (var a in anims)
                if (a != null && a.name == animName) return a;
            return null;
        }
    }
}
