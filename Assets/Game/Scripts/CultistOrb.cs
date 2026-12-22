using UnityEngine;

/// <summary>
/// Violet magic orb. Flies straight, hurts the player once, bursts on walls.
/// The player cancels it with TryParry() or simply dodges out of its path.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(SpriteRenderer))]
public class CultistOrb : MonoBehaviour
{
    public int damage = 12;
    public float speed = 4f;
    public float lifetime = 4f;

    [Header("Player")]
    public string playerTag = "Player";
    [Tooltip("Method called on the player on a hit. It must take one int.")]
    public string playerDamageMethod = "TakeDamage";

    [Header("Animation")]
    public Sprite[] flyFrames;
    public Sprite[] burstFrames;
    public float framesPerSecond = 12f;
    [Tooltip("Optional child object with the light. It goes out when the orb bursts.")]
    public GameObject glow;

    public bool IsActive { get; private set; }

    Rigidbody2D body;
    SpriteRenderer sprite;
    GameObject owner;
    float frameClock;
    float dieAt;

    void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        sprite = GetComponent<SpriteRenderer>();
        dieAt = Time.time + lifetime;
        IsActive = true;
    }

    public void Launch(Vector2 direction, GameObject shooter)
    {
        owner = shooter;
        body.linearVelocity = direction.normalized * speed;
    }

    void Update()
    {
        if (IsActive && Time.time >= dieAt) Burst();

        frameClock += Time.deltaTime * framesPerSecond;
        int frame = (int)frameClock;
        Sprite[] frames = IsActive ? flyFrames : burstFrames;
        if (frames == null || frames.Length == 0)
        {
            if (!IsActive) Destroy(gameObject);
            return;
        }

        if (IsActive) sprite.sprite = frames[frame % frames.Length];
        else if (frame < frames.Length) sprite.sprite = frames[frame];
        else Destroy(gameObject);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsActive) return;
        Rigidbody2D otherBody = other.attachedRigidbody;
        GameObject target = otherBody != null ? otherBody.gameObject : other.gameObject;
        if (target == owner) return;

        if (target.CompareTag(playerTag))
        {
            target.SendMessage(playerDamageMethod, damage, SendMessageOptions.DontRequireReceiver);
            Burst();
            return;
        }

        // Solid scenery stops it. Triggers and other characters do not.
        bool scenery = otherBody == null || otherBody.bodyType == RigidbodyType2D.Static;
        if (scenery && !other.isTrigger) Burst();
    }

    /// <summary>Call when the player parries near the orb. Returns true when it was cancelled.</summary>
    public bool TryParry()
    {
        if (!IsActive) return false;
        Burst();
        return true;
    }

    void Burst()
    {
        IsActive = false;
        frameClock = 0f;
        body.linearVelocity = Vector2.zero;
        if (glow != null) glow.SetActive(false);
    }
}
