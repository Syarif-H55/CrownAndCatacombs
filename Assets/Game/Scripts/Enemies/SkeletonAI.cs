using UnityEngine;

namespace CrownCatacombs.Enemies
{
    // Skeleton: mendekat, mengangkat pedang (kedip merah), lalu menebas di depannya.
    public class SkeletonAI : EnemyBase
    {
        public float attackRange = 0.9f;      // mulai ancang-ancang dalam jarak ini (petak)
        public float hitRange = 1.15f;        // tebasan kena kalau pemain masih dalam jarak ini
        public float windup = 0.5f;
        public float strikeTime = 0.15f;
        public float recover = 0.55f;

        bool struck;

        protected override void Think()
        {
            switch (state)
            {
                case State.Idle:
                    PlayAnim("idle");
                    if (CanSeePlayer()) Enter(State.Chase);
                    break;
                case State.Chase:
                    if (FlatDistance() <= attackRange) { Enter(State.Windup); struck = false; break; }
                    MoveToward(DirToPlayer(), moveSpeed);
                    PlayAnim("walk");
                    break;
                case State.Windup:
                    ShowFrame("attack", 0);
                    if (stateTime >= windup) Enter(State.Attack);
                    break;
                case State.Attack:
                    ShowFrame("attack", 1);
                    if (!struck) { struck = true; if (FlatDistance() <= hitRange) HitPlayer(damage); }
                    if (stateTime >= strikeTime) Enter(State.Recover);
                    break;
                case State.Recover:
                    ShowFrame("attack", 2);
                    if (stateTime >= recover) Enter(State.Chase);
                    break;
            }
        }
    }
}
