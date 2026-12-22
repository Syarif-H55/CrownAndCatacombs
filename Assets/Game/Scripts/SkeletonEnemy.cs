using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Skeleton: walks up to the player, raises its sword while blinking red (the parry window), then slashes.
/// Your player code talks to it through TakeHit(damage, fromPosition) and TryParry(fromPosition).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer), typeof(Animator))]
public class SkeletonEnemy : MonoBehaviour
{
    enum State { Idle, Chase, Attack, Hurt, Stunned, Dead }

    [Header("Stats")]
    public int maxHealth = 60;
    public int damage = 10;

    [Header("Movement (world units)")]
    public float moveSpeed = 1.5f;
    public float detectRange = 7f;
    public float loseRange = 10f;
    [Tooltip("Distance at which it stops walking and starts to attack.")]
    public float attackRange = 1f;
    [Tooltip("Reach of the slash. A little more than attackRange.")]
    public float hitRange = 1.35f;
    [Tooltip("The slash is a flat arc: how far up or down it still connects.")]
    public float hitHeight = 0.8f;

    [Header("Timing (seconds, matches Skeleton_attack.anim)")]
    public float raiseTime = 0.12f;
    [Tooltip("Red blink. Parry works during this time.")]
    public float warningTime = 0.5f;
    [Tooltip("Extra time after the blink in which a parry still counts.")]
    public float parryGrace = 0.08f;
    public float recoverTime = 0.43f;
    public float attackCooldown = 0.9f;
    public float hurtTime = 0.22f;
    public float stunTime = 1.5f;

    [Header("Knockback (world units)")]
    public float hitKnockback = 0.25f;
    public float parryKnockback = 1f;
    public float knockbackTime = 0.12f;
    [Tooltip("Ignores repeat hits this soon after the last one, so one slash that touches two colliders counts once.")]
    public float hitImmunity = 0.15f;

    [Header("Player")]
    public string playerTag = "Player";
    [Tooltip("Method called on the player when the slash lands. It must take one int.")]
    public string playerDamageMethod = "TakeDamage";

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
    Coroutine action;
    Vector2 knockbackVelocity;
    float knockbackUntil;
    float nextAttackTime;
    float nextHitTime;
    float nextPlayerSearch;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
        Health = maxHealth;
    }

    void FixedUpdate()
    {
        Vector2 velocity = Vector2.zero;
        if (state == State.Idle || state == State.Chase) velocity = Think();
        if (Time.time < knockbackUntil) velocity = knockbackVelocity;
        body.linearVelocity = velocity;
    }

    Vector2 Think()
    {
        if (!FindPlayer())
        {
            SetMoving(false);
            return Vector2.zero;
        }

        Vector2 toPlayer = (Vector2)player.position - body.position;
        float distance = toPlayer.magnitude;
        if (distance > (state == State.Chase ? loseRange : detectRange))
        {
            SetMoving(false);
            return Vector2.zero;
        }

        Face(toPlayer.x);
        bool inReach = Mathf.Abs(toPlayer.x) <= attackRange && Mathf.Abs(toPlayer.y) <= hitHeight * 0.6f;
        if (inReach)
        {
            if (Time.time >= nextAttackTime) Begin(Attack());
            else SetMoving(false);
            return Vector2.zero;
        }

        // Aim for a spot beside the player, because the slash only reaches sideways.
        float side = toPlayer.x >= 0f ? -1f : 1f;
        Vector2 spot = (Vector2)player.position + new Vector2(side * attackRange * 0.8f, 0f);
        Vector2 step = spot - body.position;
        SetMoving(true);
        return step.sqrMagnitude < 0.0004f ? Vector2.zero : step.normalized * moveSpeed;
    }

    IEnumerator Attack()
    {
        state = State.Attack;
        animator.Play(AttackAnim, 0, 0f);
        yield return new WaitForSeconds(raiseTime);

        CanBeParried = true;
        yield return new WaitForSeconds(warningTime);
        StrikePlayer();
        yield return new WaitForSeconds(parryGrace);
        CanBeParried = false;

        yield return new WaitForSeconds(Mathf.Max(0f, recoverTime - parryGrace));
        nextAttackTime = Time.time + attackCooldown;
        BackToIdle();
    }

    void StrikePlayer()
    {
        if (player == null) return;
        Vector2 toPlayer = (Vector2)player.position - body.position;
        bool inFront = sprite.flipX ? toPlayer.x <= 0.1f : toPlayer.x >= -0.1f;
        if (inFront && Mathf.Abs(toPlayer.x) <= hitRange && Mathf.Abs(toPlayer.y) <= hitHeight)
            player.SendMessage(playerDamageMethod, damage, SendMessageOptions.DontRequireReceiver);
    }

    /// <summary>Call when the player's sword hits this skeleton.</summary>
    public void TakeHit(int amount, Vector2 fromPosition)
    {
        if (IsDead || Time.time < nextHitTime) return;
        nextHitTime = Time.time + hitImmunity;
        Health -= amount;
        Push(fromPosition, hitKnockback);

        if (Health <= 0) Die();
        else if (state == State.Idle || state == State.Chase || state == State.Hurt) Begin(Hurt());
        // Mid-attack or stunned: it takes the damage but keeps going, so the red warning stays readable.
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
        State next = moving ? State.Chase : State.Idle;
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
        if (found != null) player = found.transform;
        return player != null;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position, new Vector3(hitRange * 2f, hitHeight * 2f, 0f));
    }
}
