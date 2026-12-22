using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Cultist: keeps its distance, backs away when approached, and every few seconds
/// blinks red and fires a violet orb. A hit or a parry during the blink breaks the spell.
/// Your player code talks to it through TakeHit(damage, fromPosition) and TryParry(fromPosition).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer), typeof(Animator))]
public class CultistEnemy : MonoBehaviour
{
    enum State { Idle, Walk, Attack, Hurt, Stunned, Dead }

    [Header("Stats")]
    public int maxHealth = 40;
    public int orbDamage = 12;

    [Header("Movement (world units)")]
    public float moveSpeed = 1.2f;
    public float detectRange = 8f;
    public float loseRange = 11f;
    [Tooltip("Backs away when the player is closer than this.")]
    public float minDistance = 2f;
    [Tooltip("Walks closer when the player is further than this.")]
    public float maxDistance = 4f;

    [Header("Spell")]
    public CultistOrb orbPrefab;
    [Tooltip("Where the orb appears, measured from the feet while facing right.")]
    public Vector2 castOffset = new Vector2(1.09f, 1.22f);
    [Tooltip("Seconds from one spell to the next.")]
    public float castInterval = 2.4f;

    [Header("Timing (seconds, matches Cultist_attack.anim)")]
    public float raiseTime = 0.12f;
    [Tooltip("Red blink. Parry works during this time.")]
    public float warningTime = 0.5f;
    public float recoverTime = 0.43f;
    public float hurtTime = 0.22f;
    public float stunTime = 1.5f;

    [Header("Knockback (world units)")]
    public float hitKnockback = 0.25f;
    public float parryKnockback = 1f;
    public float knockbackTime = 0.12f;
    [Tooltip("Ignores repeat hits this soon after the last one, so one sword swing that touches two colliders counts once.")]
    public float hitImmunity = 0.15f;

    [Header("Player")]
    public string playerTag = "Player";

    [Header("Events")]
    public UnityEvent onDeath = new UnityEvent();
    public float removeAfterDeath = 2.5f;

    public int Health { get; private set; }
    public bool IsDead { get { return state == State.Dead; } }
    public bool CanBeParried { get; private set; }

    static readonly int IdleAnim = Animator.StringToHash("idle");
    static readonly int WalkAnim = Animator.StringToHash("walk");
    static readonly int AttackAnim = Animator.StringToHash("attack");
    static readonly int HurtAnim = Animator.StringToHash("hurt");
    static readonly int DeathAnim = Animator.StringToHash("death");

    State state = State.Idle;
    Rigidbody2D body;
    SpriteRenderer sprite;
    Animator animator;
    Transform player;
    Collider2D playerCollider;
    bool noticed;
    Coroutine action;
    Vector2 knockbackVelocity;
    float knockbackUntil;
    float nextCastTime;
    float stuckTime;
    float strafeSide = 1f;
    float strafeUntil;
    Vector2 lastPosition;
    float nextHitTime;
    float nextPlayerSearch;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        Health = maxHealth;
        lastPosition = body.position;
        // Not all cultists in a room fire at the same moment.
        nextCastTime = Time.time + Random.Range(0.6f, castInterval);
    }

    void FixedUpdate()
    {
        Vector2 velocity = Vector2.zero;
        if (state == State.Idle || state == State.Walk) velocity = Think();
        if (Time.time < knockbackUntil) velocity = knockbackVelocity;
        body.linearVelocity = velocity;
    }

    Vector2 Think()
    {
        Vector2 moved = body.position - lastPosition;
        lastPosition = body.position;

        if (!FindPlayer()) return Stop();

        Vector2 toPlayer = AimPoint() - body.position;
        float distance = toPlayer.magnitude;
        noticed = distance <= (noticed ? loseRange : detectRange);
        if (!noticed) return Stop();

        Face(toPlayer.x);
        if (Time.time >= nextCastTime)
        {
            Begin(Attack());
            return Vector2.zero;
        }

        if (distance > maxDistance)
        {
            stuckTime = 0f;
            SetMoving(true);
            return toPlayer.normalized * moveSpeed;
        }
        if (distance >= minDistance) return Stop();

        // Backing away. With a wall behind it, slip sideways for a moment instead.
        Vector2 away = distance > 0.01f ? toPlayer.normalized * -1f : Vector2.right;
        bool blocked = state == State.Walk && moved.magnitude < moveSpeed * Time.fixedDeltaTime * 0.3f;
        stuckTime = blocked ? stuckTime + Time.fixedDeltaTime : 0f;
        if (stuckTime > 0.15f)
        {
            stuckTime = 0f;
            strafeSide = -strafeSide;
            strafeUntil = Time.time + 0.6f;
        }
        SetMoving(true);
        if (Time.time < strafeUntil) away = new Vector2(-away.y, away.x) * strafeSide;
        return away * moveSpeed;
    }

    Vector2 Stop()
    {
        stuckTime = 0f;
        SetMoving(false);
        return Vector2.zero;
    }

    // The middle of the player's collider, so the orb flies at something it can actually hit.
    Vector2 AimPoint()
    {
        return playerCollider != null ? (Vector2)playerCollider.bounds.center : (Vector2)player.position;
    }

    IEnumerator Attack()
    {
        state = State.Attack;
        nextCastTime = Time.time + castInterval;
        animator.Play(AttackAnim, 0, 0f);
        yield return new WaitForSeconds(raiseTime);

        CanBeParried = true;
        yield return new WaitForSeconds(warningTime);
        CanBeParried = false;
        FireOrb();

        yield return new WaitForSeconds(recoverTime);
        BackToIdle();
    }

    void FireOrb()
    {
        if (orbPrefab == null || player == null) return;
        Vector2 target = AimPoint();
        Face(target.x - body.position.x);
        Vector2 offset = new Vector2(sprite.flipX ? -castOffset.x : castOffset.x, castOffset.y);
        Vector2 from = body.position + offset;
        Vector2 direction = target - from;

        // Player closer than the staff head: start at the body so the orb does not fly backwards.
        bool behindStaff = sprite.flipX ? direction.x > 0f : direction.x < 0f;
        if (behindStaff)
        {
            from = body.position + new Vector2(0f, castOffset.y * 0.5f);
            direction = target - from;
        }
        if (direction.sqrMagnitude < 0.0001f) direction = sprite.flipX ? Vector2.left : Vector2.right;

        CultistOrb orb = Instantiate(orbPrefab, from, Quaternion.identity);
        orb.damage = orbDamage;
        orb.Launch(direction, gameObject);
    }

    /// <summary>Call when the player's sword hits this cultist.</summary>
    public void TakeHit(int amount, Vector2 fromPosition)
    {
        if (IsDead || Time.time < nextHitTime) return;
        nextHitTime = Time.time + hitImmunity;
        Health -= amount;
        Push(fromPosition, hitKnockback);

        if (Health <= 0) Die();
        else if (state != State.Stunned) Begin(Hurt());   // also breaks a spell in progress
    }

    /// <summary>Same as TakeHit, for code that only sends an amount.</summary>
    public void TakeDamage(int amount)
    {
        TakeHit(amount, player != null ? (Vector2)player.position : body.position);
    }

    /// <summary>Call when the player parries. Returns true when the timing was right.</summary>
    public bool TryParry(Vector2 fromPosition)
    {
        if (IsDead || !CanBeParried) return false;
        Push(fromPosition, parryKnockback);
        Begin(Stunned());
        return true;
    }

    IEnumerator Hurt()
    {
        state = State.Hurt;
        animator.Play(HurtAnim, 0, 0f);
        yield return new WaitForSeconds(hurtTime);
        BackToIdle();
    }

    IEnumerator Stunned()
    {
        state = State.Stunned;
        animator.Play(HurtAnim, 0, 0f);
        yield return new WaitForSeconds(stunTime);
        BackToIdle();
    }

    void Die()
    {
        if (action != null) StopCoroutine(action);
        action = null;
        CanBeParried = false;
        state = State.Dead;
        animator.Play(DeathAnim, 0, 0f);
        foreach (Collider2D hitbox in GetComponentsInChildren<Collider2D>()) hitbox.enabled = false;
        onDeath.Invoke();
        Destroy(gameObject, removeAfterDeath);
    }

    void Begin(IEnumerator routine)
    {
        if (action != null) StopCoroutine(action);
        CanBeParried = false;
        action = StartCoroutine(routine);
    }

    void BackToIdle()
    {
        action = null;
        state = State.Idle;
        animator.Play(IdleAnim, 0, 0f);
    }

    void SetMoving(bool moving)
    {
        State next = moving ? State.Walk : State.Idle;
        if (state == next) return;
        state = next;
        animator.Play(moving ? WalkAnim : IdleAnim, 0, 0f);
    }

    void Push(Vector2 fromPosition, float distance)
    {
        Vector2 away = body.position - fromPosition;
        if (away.sqrMagnitude < 0.0001f) return;
        knockbackVelocity = away.normalized * (distance / knockbackTime);
        knockbackUntil = Time.time + knockbackTime;
    }

    void Face(float x)
    {
        if (Mathf.Abs(x) > 0.05f) sprite.flipX = x < 0f;
    }

    bool FindPlayer()
    {
        if (player != null) return true;
        if (Time.time < nextPlayerSearch) return false;
        nextPlayerSearch = Time.time + 0.5f;
        GameObject found = GameObject.FindGameObjectWithTag(playerTag);
        if (found != null)
        {
            player = found.transform;
            playerCollider = found.GetComponentInChildren<Collider2D>();
        }
        return player != null;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, minDistance);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, maxDistance);
    }
}
