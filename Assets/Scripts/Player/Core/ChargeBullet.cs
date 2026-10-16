using UnityEngine;

/// <summary>
/// チャージ段階（Lv0〜Lv3）によって性能と見た目が変化するバスター弾
/// （大型弾の地面めり込み消滅防止セーフティ付き完全版）
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class ChargeBullet : MonoBehaviour
{
    [SerializeField] private float speed = 20f;
    [SerializeField] private float lifeTime = 1.5f;
    [SerializeField] private float groundIgnoreDuration = 0.08f; // ★発射直後に地面で消えない猶予時間

    private int damage = 1;
    private int chargeLevel = 0;
    private bool canPierce = false;
    private Vector2 moveDirection;
    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private float groundIgnoreTimer;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        sr = GetComponent<SpriteRenderer>();
        groundIgnoreTimer = groundIgnoreDuration; // セーフルール開始
    }

    public void Launch(Vector2 direction, int level)
    {
        chargeLevel = level;
        moveDirection = direction.normalized;

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        // ★大型弾ほど、少しだけY座標（高さ）を持ち上げて地面擦りを防ぐ！
        float yOffset = chargeLevel * 0.08f;
        transform.position += new Vector3(0f, yOffset, 0f);

        switch (chargeLevel)
        {
            case 0: // 通常弾
                damage = 1;
                transform.localScale = new Vector3(0.25f, 0.15f, 1f);
                if (sr != null) sr.color = Color.yellow;
                break;

            case 1: // セミチャージ（緑）
                damage = 2;
                transform.localScale = new Vector3(0.45f, 0.3f, 1f);
                if (sr != null) sr.color = Color.green;
                break;

            case 2: // フルチャージ（青）
                damage = 3;
                transform.localScale = new Vector3(0.7f, 0.5f, 1f);
                if (sr != null) sr.color = new Color(0.2f, 0.7f, 1f);
                break;

            case 3: // ★つよつよチャージ（赤・特大・貫通！）
                damage = 5;
                canPierce = true;
                transform.localScale = new Vector3(1.1f, 0.8f, 1f);
                if (sr != null) sr.color = new Color(1f, 0.1f, 0.1f);
                break;
        }

        Destroy(gameObject, lifeTime);
    }

    void Update()
    {
        // 地形スルータイマー減算
        if (groundIgnoreTimer > 0f)
        {
            groundIgnoreTimer -= Time.deltaTime;
        }

        transform.position += (Vector3)(moveDirection * speed * Time.deltaTime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // 敵には0フレーム目から即座にヒット！
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            float hitStop = (chargeLevel >= 2) ? 0.04f : 0f;
            enemy.TakeDamage(damage, hitStop);

            if (!canPierce) Destroy(gameObject);
            return;
        }

        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStop: 0.05f);
            if (!canPierce) Destroy(gameObject);
            return;
        }

        // ★最重要：発射直後（0.08秒間）は、地面に擦っても消滅させない！
        if (groundIgnoreTimer <= 0f && other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Destroy(gameObject);
        }
    }
}