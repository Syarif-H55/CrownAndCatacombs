using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Ghoul: runs at the player, crouches while blinking red, then leaps in a straight line.
/// The direction is locked when the blink starts, so a sidestep during the crouch always works.
/// Your player code talks to it through TakeHit(damage, fromPosition) and TryParry(fromPosition).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer), typeof(Animator))]
public class GhoulEnemy : MonoBehaviour
{
    enum State { Idle, Chase, Attack, Hurt, Stunned, Dead }

    [Header("Stats")]
    public int maxHealth = 45;
    public int damage = 14;

    [Header("Movement (world units)")]
    public float moveSpeed = 3.4f;
    public float detectRange = 8f;
    public float loseRange = 12f;

    [Header("Leap (world units)")]
    [Tooltip("Crouches when the player is this close.")]
    public float leapRange = 2.6f;
    public float leapDistance = 3.8f;
    [Tooltip("How close it must pass to hit, sideways and up/down, measured from the feet.")]
    public Vector2 hitSize = new Vector2(0.7f, 0.45f);

    [Header("Timing (seconds, matches Ghoul_attack.anim)")]
    public float crouchTime = 0.12f;
    [Tooltip("Red blink. Parry works from here until the leap ends.")]
    public float warningTime = 0.5f;
    public float leapTime = 0.35f;
    [Tooltip("Pause after landing: the player's chance to strike back.")]
    public float recoverTime = 0.55f;
    public float attackCooldown = 0.8f;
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
    [Tooltip("Method called on the player when the leap connects. It must take one int.")]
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
    Vector2 leapVelocity;
    bool passingThrough;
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
        else if (state == State.Attack) velocity = leapVelocity;
        // Nothing pushes it off course in mid-leap, except a parry, which ends the leap.
        if (Time.time < knockbackUntil && leapVelocity.sqrMagnitude < 0.0001f) velocity = knockbackVelocity;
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
        if (distance <= leapRange)
        {
            if (Time.time >= nextAttackTime) Begin(Attack());
            else SetMoving(false);
            return Vector2.zero;
        }

        SetMoving(true);
        return toPlayer.normalized * moveSpeed;
    }

    IEnumerator Attack()
    {
        state = State.Attack;
        animator.Play(AttackAnim, 0, 0f);
        yield return new WaitForSeconds(crouchTime);

        // Locked here: from now on it no longer follows the player.
        Vector2 direction = sprite.flipX ? Vector2.left : Vector2.right;
        if (player != null)
        {
            Vector2 toPlayer = (Vector2)player.position - body.position;
            if (toPlayer.sqrMagnitude > 0.0001f) direction = toPlayer.normalized;
            Face(direction.x);
        }
        CanBeParried = true;
        yield return new WaitForSeconds(warningTime);

        PassThroughPlayer(true);
        leapVelocity = direction * (leapDistance / leapTime);
        bool hasHit = false;
        float endTime = Time.time + leapTime;
        while (Time.time < endTime)
        {
            yield return new WaitForFixedUpdate();
            if (!hasHit) hasHit = StrikePlayer();
        }
        EndLeap();
        CanBeParried = false;

        yield return new WaitForSeconds(recoverTime);
        nextAttackTime = Time.time + attackCooldown;
        BackToIdle();
    }

    bool StrikePlayer()
    {
        if (player == null) return false;
        Vector2 toPlayer = (Vector2)player.position - body.position;
        if (Mathf.Abs(toPlayer.x) > hitSize.x || Mathf.Abs(toPlayer.y) > hitSize.y) return false;
        player.SendMessage(playerDamageMethod, damage, SendMessageOptions.DontRequireReceiver);
        return true;
    }

    void EndLeap()
    {
        leapVelocity = Vector2.zero;
        PassThroughPlayer(false);
    }

    // During the leap it flies past the player instead of shoving them along.
    void PassThroughPlayer(bool ignore)
    {
        if (player == null || passingThrough == ignore) return;
        passingThrough = ignore;
        foreach (Collider2D mine in GetComponentsInChildren<Collider2D>())
            foreach (Collider2D theirs in player.GetComponentsInChildren<Collider2D>())
                if (!mine.isTrigger && !theirs.isTrigger) Physics2D.IgnoreCollision(mine, theirs, ignore);
    }

    /// <summary>Call when the player's sword hits this ghoul.</summary>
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
        EndLeap();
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
        EndLeap();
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
        Gizmos.DrawWireSphere(transform.position, leapRange);
    }
}
