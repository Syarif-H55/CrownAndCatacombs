using UnityEngine;

namespace CrownCatacombs.Enemies
{
    // Cultist: menjaga jarak, lalu menembakkan bola sihir ke arah pemain.
    public class CultistAI : EnemyBase
    {
        protected override CrownCatacombs.Audio.Sfx AttackSound => CrownCatacombs.Audio.Sfx.CultistCast;

        public EnemyProjectile projectilePrefab;
        public float preferredMin = 2.2f;     // terlalu dekat -> mundur
        public float preferredMax = 4f;       // terlalu jauh -> maju
        public float castCooldown = 2.4f;
        public float windup = 0.6f;
        public float castTime = 0.2f;
        public float recover = 0.45f;
        public float projectileSpeed = 4f;
        public Vector2 staffTip = new Vector2(0.15f, 0.55f);   // posisi bola tongkat (relatif kaki, menghadap kanan)

        float nextCast;
        bool cast;

        protected override void Awake()
        {
            base.Awake();
            nextCast = Time.time + Random.Range(0.8f, 1.6f);
        }

        protected override void Think()
        {
            float d = FlatDistance();
            switch (state)
            {
                case State.Idle:
                    PlayAnim("idle");
                    if (CanSeePlayer()) Enter(State.Chase);
                    break;
                case State.Chase:
                    if (d > preferredMax) MoveToward(DirToPlayer(), moveSpeed);
                    else if (d < preferredMin) MoveToward(-DirToPlayer(), moveSpeed * 0.8f);
                    PlayAnim(desiredVelocity.sqrMagnitude > 0.01f ? "walk" : "idle");
                    if (Time.time >= nextCast && d <= preferredMax + 1.5f) { Enter(State.Windup); cast = false; }
                    break;
                case State.Windup:
                    ShowFrame("attack", 0);
                    if (stateTime >= windup) Enter(State.Attack);
                    break;
                case State.Attack:
                    ShowFrame("attack", 1);
                    if (!cast) { cast = true; Shoot(); }
                    if (stateTime >= castTime) Enter(State.Recover);
                    break;
                case State.Recover:
                    ShowFrame("attack", 2);
                    if (stateTime >= recover) { nextCast = Time.time + castCooldown; Enter(State.Chase); }
                    break;
            }
        }

        void Shoot()
        {
            if (projectilePrefab == null || player == null) return;
            bool left = body != null && body.flipX;
            Vector3 s = transform.lossyScale;      // posisi ujung tongkat ikut skala prefab
            Vector3 tip = transform.position + new Vector3((left ? -staffTip.x : staffTip.x) * s.x, staffTip.y * s.y, 0f);
            Vector2 aim = (Vector2)(player.position + new Vector3(0f, 0.3f, 0f) - tip);
            var p = Instantiate(projectilePrefab, tip, Quaternion.identity);
            p.Launch(aim.normalized * projectileSpeed, damage, gameObject);
        }
    }
}
