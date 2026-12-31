namespace CrownCatacombs.Audio
{
    // Semua suara yang dipakai game. Isinya (file audio mana) diatur di aset SoundLibrary,
    // jadi file suara bisa diganti tanpa mengubah kode.
    public enum Sfx
    {
        // UI
        UiHover, UiClick, UiBack, UiDenied, PanelOpen, PanelClose, UseItem,
        // Pemain
        Footstep, Swing, SwingFinisher, HeavyCharged, HeavyRelease, HitEnemy, PlayerHurt, Dodge, ParryTry, ParrySuccess, PlayerDeath,
        // Musuh
        EnemyAlert, EnemyWindup, SkeletonSlash, GhoulLunge, CultistCast, OrbBurst, EnemyDeath,
        // Raja Iblis
        BossAwaken, BossSlash, BossDash, BossNova, BossPhase2, BossDeath,
        // Kartu
        CardFlip, CardPick, ChestOpen, Reroll, Discard, PassiveUpgrade,
        FireCast, Explosion, BloodCast, Heal, BuffAttack, BuffDefense, Curse, ShadowStep, Stealth, Revive, BurnStart,
        // Stage
        StageStart, KeyPickup, DoorOpen, PrincessFreed, Victory, GameOver,
        // Kartu (tambahan; selalu ditambah di akhir supaya isi SoundLibrary yang sudah ada tidak bergeser)
        CardDeal, CardFan, CardReplace
    }

    public enum Music { None, Stage1, Stage2, Stage3, Boss, BossPhase2, Victory }
}
