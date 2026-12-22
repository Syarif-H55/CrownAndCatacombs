using UnityEngine;

namespace CrownCatacombs.Combat
{
    // Siapa yang dikejar musuh: pemain, umpan bayangan (Shadow Step), atau tidak ada (Veil of Dusk).
    public static class PlayerPresence
    {
        public static Transform Decoy;
        public static float DecoyUntil;
        public static float HiddenUntil;

        public static bool IsHidden => Time.time < HiddenUntil;
        public static bool HasDecoy => Decoy != null && Time.time < DecoyUntil;

        public static Transform Target(Transform realPlayer)
        {
            if (HasDecoy) return Decoy;
            if (IsHidden) return null;
            return realPlayer;
        }

        public static void Clear()
        {
            Decoy = null; DecoyUntil = 0f; HiddenUntil = 0f;
        }
    }
}
