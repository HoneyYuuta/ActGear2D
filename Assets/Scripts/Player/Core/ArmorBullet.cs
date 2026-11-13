using UnityEngine;

[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class ArmorBullet : MonoBehaviour
{
    [SerializeField] private float speed = 25f;
    [SerializeField] private int damage = 1;
    [SerializeField] private float lifeTime = 1.5f;

    private Vector2 moveDirection;
    private Rigidbody2D rb;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    // 弾の発射初期化（プレイヤーの進行方向速度を弾速に加算）
    public void Launch(Vector2 direction, float additionalSpeed = 0f)
    {
        moveDirection = direction.normalized;
        speed += Mathf.Max(0f, additionalSpeed); // プレイヤーの前進速度を加算

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        Destroy(gameObject, lifeTime);
    }

    void Update()
    {
        transform.position += (Vector3)(moveDirection * speed * Time.deltaTime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, hitStop: 0f);
            Destroy(gameObject);
            return;
        }

        // ボスへのダメージを追加！
        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStop: 0f);
            Destroy(gameObject);
            return;
        }

        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Destroy(gameObject);
        }
    }
}