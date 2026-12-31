using UnityEngine;

namespace CrownCatacombs.Enemies
{
    // Ghoul: berlari cepat mendekat, merunduk (kedip merah), lalu menerjang lurus ke posisi pemain.
    public class GhoulAI : EnemyBase
    {
        protected override CrownCatacombs.Audio.Sfx AttackSound => CrownCatacombs.Audio.Sfx.GhoulLunge;

        public float lungeTrigger = 2.2f;     // jarak mulai merunduk (petak)
        public float windup = 0.45f;
        public float lungeSpeed = 6.5f;
        public float lungeTime = 0.28f;
        public float contactRange = 0.6f;
        public float recover = 0.9f;
        public float lungeCooldown = 1.6f;

        Vector2 lungeDir;
        bool hit;
        float nextLunge;

        protected override void Think()
        {
            switch (state)
            {
                case State.Idle:
                    PlayAnim("idle");
                    if (CanSeePlayer()) Enter(State.Chase);
                    break;
                case State.Chase:
                    MoveToward(DirToPlayer(), moveSpeed);
                    PlayAnim("walk");
                    if (FlatDistance() <= lungeTrigger && Time.time >= nextLunge) Enter(State.Windup);
                    break;
                case State.Windup:
                    ShowFrame("attack", 0);
                    lungeDir = DirToPlayer();                 // arah dikunci di akhir ancang-ancang
                    if (stateTime >= windup) { Enter(State.Attack); hit = false; }
                    break;
                case State.Attack:
                    ShowFrame("attack", 1);
                    desiredVelocity = lungeDir * lungeSpeed;
                    rb.linearVelocity = desiredVelocity;      // langsung melesat, tanpa percepatan
                    if (!hit && FlatDistance() <= contactRange) { hit = true; HitPlayer(damage); }
                    if (stateTime >= lungeTime) Enter(State.Recover);
                    break;
                case State.Recover:
                    ShowFrame("attack", 2);
                    if (stateTime >= recover) { nextLunge = Time.time + lungeCooldown; Enter(State.Chase); }
                    break;
            }
        }
    }
}
