using System.Collections.Generic;
using UnityEngine;

// Hangi tuşlarla yürür: tek oyuncuda ikisi de çalışır, co-op'ta herkesin kendi tuşları var
public enum PlayerControls { Any, Wasd, Arrows }

// Enemy.FixedUpdate (varsayılan 0) çalıştıktan hemen sonra çalışsın ki temastaki düşmanları yana ayırabilsin
[DefaultExecutionOrder(10)]
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    private static PhysicsMaterial2D frictionlessMaterial;
    private static readonly List<PlayerController> all = new();

    // Sahnedeki oyuncular. Ölen de listede kalır; ilk sıradaki hep 1. oyuncudur (XP ve seviye onda)
    public static IReadOnlyList<PlayerController> All => all;
    public static PlayerController Primary => all.Count > 0 ? all[0] : null;

    [SerializeField] private float moveSpeed = 5f;
    [Tooltip("Oyuncu yürürken önündeki düşmanları iki yana ayırma hızı çarpanı")]
    [SerializeField, Range(0f, 2f)] private float enemyPartRatio = 0.85f;

    private readonly ContactPoint2D[] contacts = new ContactPoint2D[32];

    private Rigidbody2D rb;
    private Collider2D playerCollider;
    private Animator animator;
    private SpriteRenderer spriteRenderer;

    private Vector2 moveInput;

    // Silahlar vs. için son bakılan yön (oyuncu dururken de geçerli kalır)
    public Vector2 LastMoveDirection { get; private set; } = Vector2.right;

    public PlayerControls Controls { get; set; }
    public PlayerHealth Health { get; private set; }
    public PlayerExperience Experience { get; private set; }
    public bool IsAlive => Health == null || Health.IsAlive;
    public Vector2 Center => playerCollider != null ? (Vector2)playerCollider.bounds.center : rb.position;

    // Hayatta olan oyuncuların ortası (hepsi öldüyse hepsinin); kamera ve düşman doğuşu buna bakar
    public static Vector2 FocusPoint
    {
        get
        {
            GetBounds(out Vector2 min, out Vector2 max);
            return (min + max) * 0.5f;
        }
    }

    // Hayatta olan oyuncuların birbirine yatay ve dikey uzaklığı
    public static Vector2 Spread
    {
        get
        {
            GetBounds(out Vector2 min, out Vector2 max);
            return max - min;
        }
    }

    public static PlayerController ClosestAlive(Vector2 position)
    {
        PlayerController closest = null;
        float closestSqr = float.MaxValue;
        foreach (var player in all)
        {
            if (!player.IsAlive) continue;
            float sqr = ((Vector2)player.transform.position - position).sqrMagnitude;
            if (sqr < closestSqr)
            {
                closestSqr = sqr;
                closest = player;
            }
        }
        return closest;
    }

    public static PlayerController RandomAlive()
    {
        PlayerController picked = null;
        int aliveCount = 0;
        foreach (var player in all)
        {
            if (!player.IsAlive) continue;
            aliveCount++;
            if (Random.Range(0, aliveCount) == 0)
                picked = player;
        }
        return picked;
    }

    private static void GetBounds(out Vector2 min, out Vector2 max)
    {
        min = max = Vector2.zero;
        bool anyAlive = ClosestAlive(Vector2.zero) != null;
        bool found = false;
        foreach (var player in all)
        {
            if (anyAlive && !player.IsAlive) continue;
            Vector2 position = player.transform.position;
            min = found ? Vector2.Min(min, position) : position;
            max = found ? Vector2.Max(max, position) : position;
            found = true;
        }
    }

    public static PhysicsMaterial2D FrictionlessMaterial
    {
        get
        {
            if (frictionlessMaterial == null)
            {
                frictionlessMaterial = new PhysicsMaterial2D("FrictionlessCharacter")
                {
                    friction = 0f,
                    bounciness = 0f
                };
            }
            return frictionlessMaterial;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        frictionlessMaterial = null;
        all.Clear();
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        playerCollider = GetComponent<Collider2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        Health = GetComponent<PlayerHealth>();
        Experience = GetComponent<PlayerExperience>();
        all.Add(this);

        // Top-down oyun: yerçekimi yok, karakter dönmesin, düşmanlar tarafından ittirilemesin (Kinematic)
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        if (playerCollider != null && playerCollider.sharedMaterial == null)
            playerCollider.sharedMaterial = FrictionlessMaterial;
    }

    void OnDestroy() => all.Remove(this);

    // Co-op'ta ölen oyuncu: diğeri oynamaya devam ederken ekrandan kalkar, silahları susar
    public void SetDowned()
    {
        if (spriteRenderer != null)
            spriteRenderer.enabled = false;
        if (playerCollider != null)
            playerCollider.enabled = false;
        if (TryGetComponent(out PlayerWeapons weapons))
            weapons.SetWeaponsActive(false);
    }

    private Vector2 ReadMoveInput()
    {
        switch (Controls)
        {
            case PlayerControls.Wasd:
                return new Vector2(KeyAxis(KeyCode.D, KeyCode.A), KeyAxis(KeyCode.W, KeyCode.S));
            case PlayerControls.Arrows:
                return new Vector2(KeyAxis(KeyCode.RightArrow, KeyCode.LeftArrow), KeyAxis(KeyCode.UpArrow, KeyCode.DownArrow));
            default:
                return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        }
    }

    private static float KeyAxis(KeyCode positive, KeyCode negative) =>
        (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);

    void Update()
    {
        if (Time.deltaTime <= 0f) return;

        moveInput = ReadMoveInput();

        // Çaprazda daha hızlı gitmesin diye normalize et
        if (moveInput.sqrMagnitude > 1f)
            moveInput.Normalize();

        if (moveInput.sqrMagnitude > 0.01f)
            LastMoveDirection = moveInput.normalized;

        if (spriteRenderer != null && moveInput.x != 0f)
            spriteRenderer.flipX = moveInput.x < 0f;

        if (animator != null)
            animator.SetFloat("Speed", moveInput.magnitude);
    }

    void FixedUpdate()
    {
        Vector2 velocity = ApplyPartnerLimit(moveInput * (moveSpeed * (1f + PlayerPassives.GetBonus(this, PassiveStat.MoveSpeed))));
        rb.velocity = velocity;

        if (velocity.sqrMagnitude > 0.01f && enemyPartRatio > 0f)
            PartTouchingEnemies(velocity);
    }

    // Co-op: ikisi de kameraya sığsın diye diğer oyuncudan sınırdan fazla uzaklaşamaz
    private Vector2 ApplyPartnerLimit(Vector2 velocity)
    {
        Vector2 limit = CameraFollow.MaxPlayerSeparation;
        if (limit == Vector2.zero) return velocity;

        foreach (var other in all)
        {
            if (other == this || !other.IsAlive) continue;

            Vector2 offset = rb.position - other.rb.position;
            if (Mathf.Abs(offset.x) >= limit.x && offset.x * velocity.x > 0f)
                velocity.x = 0f;
            if (Mathf.Abs(offset.y) >= limit.y && offset.y * velocity.y > 0f)
                velocity.y = 0f;
        }
        return velocity;
    }

    private void PartTouchingEnemies(Vector2 playerVelocity)
    {
        float speed = playerVelocity.magnitude;
        Vector2 forward = playerVelocity / speed;
        Vector2 perp = new Vector2(-forward.y, forward.x);
        Vector2 playerCenter = playerCollider != null ? (Vector2)playerCollider.bounds.center : rb.position;
        float minSideSpeed = speed * enemyPartRatio;

        int contactCount = rb.GetContacts(contacts);
        for (int i = 0; i < contactCount; i++)
        {
            Rigidbody2D otherRb = contacts[i].rigidbody != rb ? contacts[i].rigidbody : contacts[i].otherRigidbody;
            if (otherRb == null || otherRb.bodyType != RigidbodyType2D.Dynamic)
                continue;

            Vector2 toEnemy = otherRb.position - playerCenter;
            if (Vector2.Dot(toEnemy, forward) < -0.15f)
                continue;

            float sideDist = Vector2.Dot(toEnemy, perp);
            float sideSign = Mathf.Abs(sideDist) > 0.02f
                ? Mathf.Sign(sideDist)
                : ((otherRb.GetInstanceID() & 1) == 0 ? 1f : -1f);

            Vector2 sideDir = perp * sideSign;
            float currentSideSpeed = Vector2.Dot(otherRb.velocity, sideDir);
            if (currentSideSpeed < minSideSpeed)
                otherRb.velocity += sideDir * (minSideSpeed - currentSideSpeed);
        }
    }
}
