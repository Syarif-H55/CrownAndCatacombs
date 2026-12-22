using System;
using UnityEngine;

namespace CrownCatacombs.Enemies
{
    // Frame animasi satu jenis musuh (sprite menghadap kanan, dibalik untuk kiri).
    // Dibuat otomatis oleh Tools > Enemies > Build Enemy Prefabs.
    [CreateAssetMenu(menuName = "Crown & Catacombs/Enemy Sprite Set")]
    public class EnemySpriteSet : ScriptableObject
    {
        [Serializable]
        public class Anim
        {
            public string name;
            public float fps = 6f;
            public bool loop = true;
            public Sprite[] frames;
        }

        public Anim[] anims;

        public Anim Get(string animName)
        {
            if (anims == null) return null;
            foreach (var a in anims) if (a != null && a.name == animName) return a;
            return null;
        }
    }
}
