using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 敵やボスが発射する「敵専用の弾」を制御するクラス。
/// 
/// 主な担当機能：
/// 1. プレイヤーを狙って指定方向に直進する
/// 2. プレイヤー（PlayerHealth）に当たった時だけダメージを与える（ボスや敵には絶対当たらない＝自滅ゼロ！）
/// 3. 火柱（FirePillar）に触れると消滅させられる
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyBullet : MonoBehaviour
{
    [SerializeField] private float speed = 12f;
    [SerializeField] private int damage = 2;
    [SerializeField] private float lifeTime = 3.0f;

    private Vector2 moveDirection;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    public void Launch(Vector2 direction)
    {
        moveDirection = direction.normalized;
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
        // ★プレイヤーに当たった時だけダメージを与える！
        var playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(damage, transform.position);
            Destroy(gameObject);
            return;
        }

        // 床や壁に当たったら消滅（※ボスや敵には反応しないので自滅しません！）
        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Destroy(gameObject);
        }
    }
}