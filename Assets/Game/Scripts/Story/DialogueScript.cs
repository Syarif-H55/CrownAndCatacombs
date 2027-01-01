namespace CrownCatacombs.Story
{
    // Skenario Stage 3 di naskah:
    //   CageHidden  = skenario 1: sangkar dan putri tidak terlihat sampai Demon King kalah.
    //   CageVisible = skenario 2: putri terlihat di dalam sangkar sejak awal dan ikut berbicara.
    public enum Stage3Scenario { CageHidden, CageVisible }

    public enum DialogueLanguage { Both, English, Indonesian }

    // Siapa yang berbicara beserta ekspresi potretnya. DemonVoice = hanya suara (potret jadi siluet).
    public enum Face
    {
        AlaricNeutral, AlaricAngry, AlaricHappy, AlaricSurprised,
        DemonNeutral, DemonAngry, DemonHurt, DemonLaugh, DemonMock, DemonSmirk, DemonVoice,
        Princess
    }

    // Satu kotak dialog.
    public class DialogueLine
    {
        public readonly Face face;
        public readonly string english, indonesian;

        public DialogueLine(Face face, string english, string indonesian)
        {
            this.face = face; this.english = english; this.indonesian = indonesian;
        }
    }

    // Naskah dialog The Crown and Catacombs. Untuk mengubah kalimat atau ekspresi, cukup ubah file ini.
    // Kapan tiap adegan diputar diatur di StoryDirector.
    public static class DialogueScript
    {
        // ---------- Pengaturan ----------

        public static Stage3Scenario Scenario = Stage3Scenario.CageVisible;
        public static DialogueLanguage Language = DialogueLanguage.English;

        static DialogueLine L(Face face, string english, string indonesian) { return new DialogueLine(face, english, indonesian); }

        // ---------- Stage 1: Ancient Temple ----------

        public static readonly DialogueLine[] Stage1Enter =
        {
            L(Face.AlaricNeutral, "So this is the temple my ancestors swore never to speak of.",
                "Jadi inilah kuil yang leluhurku bersumpah tak akan pernah membicarakannya."),
            L(Face.AlaricNeutral, "Their seal held for centuries, until the blood moon tore it open.",
                "Segel mereka bertahan berabad-abad, sampai gerhana darah mengoyaknya."),
            L(Face.AlaricAngry, "Hold on, my princess. I will reach you before the ritual is complete.",
                "Bertahanlah, putriku. Aku akan tiba sebelum ritual itu selesai."),
        };

        // Setelah pintu di belakang Alaric terkunci.
        public static readonly DialogueLine[] Stage1DoorSealed =
        {
            L(Face.AlaricSurprised, "The door! It has sealed itself behind me.",
                "Pintunya! Pintu itu terkunci sendiri di belakangku."),
            L(Face.DemonVoice, "Another prince, another grave. My temple never runs out of room.",
                "Satu pangeran lagi, satu makam lagi. Kuilku tak pernah kehabisan tempat."),
            L(Face.AlaricAngry, "Show yourself, coward!",
                "Tunjukkan dirimu, pengecut!"),
            L(Face.DemonVoice, "You have yet to earn that honour. Survive my guardians first.",
                "Kau belum layak mendapat kehormatan itu. Bertahanlah dulu dari para penjagaku."),
        };

        // Setelah monster muncul.
        public static readonly DialogueLine[] Stage1Fight =
        {
            L(Face.AlaricAngry, "Very well. If the key lies with them, I'll cut my way through every last one.",
                "Baiklah. Jika kuncinya ada pada mereka, akan kutebas semuanya sampai habis."),
        };

        // ---------- Stage 3, skenario 1: sangkar tersembunyi ----------

        static readonly DialogueLine[] HiddenBefore =
        {
            L(Face.DemonMock, "So, you have made it here at last, little human.",
                "Akhirnya kau sampai juga, manusia kecil."),
            L(Face.AlaricAngry, "Where is my princess?",
                "Di mana putriku?"),
            L(Face.DemonSmirk, "Closer than you think, yet further than you will ever reach.",
                "Lebih dekat dari dugaanmu, tetapi lebih jauh dari yang bisa kau jangkau."),
            L(Face.AlaricAngry, "Enough riddles! What have you done to her?",
                "Cukup teka-tekinya! Apa yang telah kau lakukan padanya?"),
            L(Face.DemonNeutral, "She still breathes. A sacrifice is worthless once its heart has stopped.",
                "Dia masih bernapas. Tumbal tak ada gunanya jika jantungnya sudah berhenti."),
            L(Face.AlaricNeutral, "Then I am not too late.",
                "Berarti aku belum terlambat."),
            L(Face.DemonSmirk, "My magic hides her from your eyes. As long as I stand, you will never find her.",
                "Sihirku menyembunyikannya dari matamu. Selama aku masih berdiri, kau tak akan pernah menemukannya."),
            L(Face.AlaricHappy, "Thank you. You have just told me exactly what I need to do.",
                "Terima kasih. Kau baru saja memberitahuku apa yang harus kulakukan."),
            L(Face.DemonLaugh, "Your ancestors needed an army to seal me away. You have come alone.",
                "Leluhurmu butuh satu pasukan untuk menyegelku. Kau datang sendirian."),
            L(Face.AlaricAngry, "They sealed you. I intend to finish what they started.",
                "Mereka menyegelmu. Aku akan menuntaskan apa yang mereka mulai."),
        };

        static readonly DialogueLine[] HiddenHalfHp =
        {
            L(Face.DemonAngry, "Why do you keep getting up? You don't even know whether I told you the truth!",
                "Mengapa kau terus bangkit? Kau bahkan tak tahu apakah aku berkata jujur!"),
            L(Face.AlaricNeutral, "Your magic is fading, and I can hear her voice. That is proof enough.",
                "Sihirmu memudar, dan aku bisa mendengar suaranya. Itu sudah cukup sebagai bukti."),
        };

        static readonly DialogueLine[] HiddenDefeated =
        {
            L(Face.DemonHurt, "Impossible... brought to my knees by a mere human...",
                "Mustahil... aku dibuat berlutut oleh manusia biasa..."),
            L(Face.AlaricAngry, "It's over. Lift your spell!",
                "Semua sudah berakhir. Cabut sihirmu!"),
            L(Face.DemonHurt, "There is no need. It dies... with me.",
                "Tak perlu. Sihir itu akan mati... bersamaku."),
        };

        // Setelah tirai sihir runtuh dan sangkar muncul.
        public static readonly DialogueLine[] HiddenRevealed =
        {
            L(Face.Princess, "Alaric! Can you finally see me?",
                "Alaric! Apa kau akhirnya bisa melihatku?"),
            L(Face.AlaricSurprised, "You were here... all this time?",
                "Kau ada di sini... selama ini?"),
            L(Face.Princess, "I watched every blow you took. I screamed your name, but the spell swallowed my voice.",
                "Aku melihat setiap serangan yang mengenaimu. Aku meneriakkan namamu, tetapi sihir itu menelan suaraku."),
            L(Face.AlaricHappy, "Not all of it. In the end, I heard you.",
                "Tidak semuanya. Pada akhirnya, aku mendengarmu."),
        };

        static readonly DialogueLine[] HiddenFreed =
        {
            L(Face.Princess, "I never doubted that you would come.",
                "Aku tak pernah ragu kau akan datang."),
            L(Face.AlaricHappy, "Come, let's go home. You have been in the dark long enough.",
                "Ayo, kita pulang. Kau sudah terlalu lama berada dalam kegelapan."),
        };

        // ---------- Stage 3, skenario 2: sangkar terlihat ----------

        static readonly DialogueLine[] VisibleBefore =
        {
            L(Face.DemonMock, "So, you have made it here at last, little human.",
                "Akhirnya kau sampai juga, manusia kecil."),
            L(Face.Princess, "Alaric! Help me, please!",
                "Alaric! Tolong aku, kumohon!"),
            L(Face.AlaricAngry, "Let my princess go!",
                "Lepaskan putriku!"),
            L(Face.DemonLaugh, "Let her go? When the ritual is only moments from completion?",
                "Melepaskannya? Saat ritualnya tinggal sesaat lagi selesai?"),
            L(Face.Princess, "Don't let him finish it! He needs my life to restore his dark magic!",
                "Jangan biarkan dia menyelesaikannya! Dia butuh nyawaku untuk memulihkan sihir hitamnya!"),
            L(Face.DemonSmirk, "Clever girl. Her royal blood will give back everything your ancestors stole from me.",
                "Gadis pintar. Darah bangsawannya akan mengembalikan semua yang dirampas leluhurmu dariku."),
            L(Face.AlaricAngry, "Your quarrel is with my bloodline, not hers. Face me instead!",
                "Urusanmu dengan garis keturunanku, bukan dengannya. Hadapi aku!"),
            L(Face.DemonLaugh, "Oh, I shall. I want her to watch as her last hope crumbles.",
                "Oh, tentu. Aku ingin dia menyaksikan harapan terakhirnya hancur."),
            L(Face.Princess, "Alaric, he is weaker than he pretends to be. Without the ritual, he is only a shadow!",
                "Alaric, dia lebih lemah dari yang dia tunjukkan. Tanpa ritual itu, dia hanyalah bayangan!"),
            L(Face.DemonAngry, "Silence!",
                "Diam!"),
            L(Face.AlaricNeutral, "You sound frightened, Demon King.",
                "Kau terdengar ketakutan, Demon King."),
            L(Face.DemonAngry, "Then come, little prince, and I will teach you what fear truly is.",
                "Kalau begitu majulah, pangeran kecil, akan kuajarkan arti ketakutan yang sesungguhnya."),
        };

        static readonly DialogueLine[] VisibleHalfHp =
        {
            L(Face.Princess, "The circle is breaking! Keep going, Alaric!",
                "Lingkarannya mulai retak! Teruskan, Alaric!"),
            L(Face.DemonAngry, "Enough! I will bury you both beneath these catacombs!",
                "Cukup! Akan kukubur kalian berdua di bawah katakomba ini!"),
            L(Face.AlaricAngry, "Not while I can still hold a sword.",
                "Tidak selama aku masih sanggup menggenggam pedang."),
        };

        static readonly DialogueLine[] VisibleDefeated =
        {
            L(Face.DemonHurt, "Centuries of waiting... undone by one stubborn prince...",
                "Penantian berabad-abad... digagalkan oleh satu pangeran keras kepala..."),
            L(Face.AlaricNeutral, "Not by me alone. You should have listened to her.",
                "Bukan olehku seorang. Seharusnya kau mendengarkan dia."),
        };

        static readonly DialogueLine[] VisibleFreed =
        {
            L(Face.AlaricSurprised, "Are you hurt?",
                "Apa kau terluka?"),
            L(Face.Princess, "No, but you are. You reckless, wonderful fool.",
                "Tidak, tetapi kau yang terluka. Dasar nekat, bodoh, tetapi luar biasa."),
            L(Face.AlaricHappy, "I would walk through all three of those halls again for you.",
                "Demi dirimu, aku rela melewati ketiga tempat itu sekali lagi."),
            L(Face.Princess, "Please don't. Just take me home.",
                "Jangan. Bawa saja aku pulang."),
            L(Face.AlaricHappy, "As you wish, my princess.",
                "Sesuai keinginanmu, putriku."),
        };

        // ---------- Pilihan sesuai skenario ----------

        static bool Hidden { get { return Scenario == Stage3Scenario.CageHidden; } }
        public static DialogueLine[] BossBefore { get { return Hidden ? HiddenBefore : VisibleBefore; } }
        public static DialogueLine[] BossHalfHp { get { return Hidden ? HiddenHalfHp : VisibleHalfHp; } }
        public static DialogueLine[] BossDefeated { get { return Hidden ? HiddenDefeated : VisibleDefeated; } }
        public static DialogueLine[] PrincessFreed { get { return Hidden ? HiddenFreed : VisibleFreed; } }

        public static string SpeakerName(Face face)
        {
            if (face <= Face.AlaricSurprised) return "Alaric";
            if (face <= Face.DemonVoice) return "Demon King";
            return Language == DialogueLanguage.Indonesian ? "Putri" : "Princess";
        }
    }
}
