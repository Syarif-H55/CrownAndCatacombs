using UnityEngine;

namespace CrownCatacombs.Story
{
    // Potret untuk kotak dialog. Asetnya: Data/Characters/Resources/DialoguePortraits.asset.
    public class DialoguePortraits : ScriptableObject
    {
        public const string ResourceName = "DialoguePortraits";

        [Header("Alaric")]
        public Sprite alaricNeutral;
        public Sprite alaricAngry, alaricHappy, alaricSurprised;

        [Header("Demon King")]
        public Sprite demonNeutral;
        public Sprite demonAngry, demonHurt, demonLaugh, demonMock, demonSmirk;

        [Header("Putri")]
        [Tooltip("Belum ada potret putri. Selama kosong, dipakai potongan sprite idle-nya (princessBody).")]
        public Sprite princess;
        public Sprite princessBody;
        [Tooltip("Bagian sprite yang ditampilkan (0..1, dari kiri bawah). Geser kalau wajahnya kurang pas di tengah.")]
        public Rect princessCrop = new Rect(0.25f, 0.34f, 0.5f, 0.5f);

        public Sprite Get(Face face, out Rect crop)
        {
            crop = new Rect(0f, 0f, 1f, 1f);
            switch (face)
            {
                case Face.AlaricNeutral: return alaricNeutral;
                case Face.AlaricAngry: return alaricAngry;
                case Face.AlaricHappy: return alaricHappy;
                case Face.AlaricSurprised: return alaricSurprised;
                case Face.DemonNeutral: return demonNeutral;
                case Face.DemonVoice: return demonNeutral;
                case Face.DemonAngry: return demonAngry;
                case Face.DemonHurt: return demonHurt;
                case Face.DemonLaugh: return demonLaugh;
                case Face.DemonMock: return demonMock;
                case Face.DemonSmirk: return demonSmirk;
            }
            if (princess != null) return princess;
            crop = princessCrop;
            return princessBody;
        }
    }
}
