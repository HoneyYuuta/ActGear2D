using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 敵やボスが発射する「敵専用の弾」を制御するクラス。
/// 
/// 主な担当機能：
/// 1. プレイヤーを狙って指定方向に直進する
/// 2. ★撃ち主（ShooterTransform）の記憶：
///    弾をジャスト回避した時に、遠くの撃ち主の背後へワープカウンターできるように親をメモする！
/// 3. プレイヤーへのダメージ付与と、火柱（FirePillar）による消滅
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

    /// <summary>
    /// ★この弾を発射した敵本体のTransform（逆探知ワープ用）
    /// </summary>
    public Transform ShooterTransform { get; private set; }

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
    }

    /// <summary>
    /// 弾の発射初期化（撃ち主のTransformを受け取って記憶する）
    /// </summary>
    public void Launch(Vector2 direction, Transform shooter = null)
    {
        moveDirection = direction.normalized;
        ShooterTransform = shooter; // 撃ち主をメモ！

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
        var playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            // ★プレイヤー側に「この弾自身（EnemyBullet）」を渡して判定！
            playerHealth.HandleIncomingBullet(this, damage, transform.position);
            return;
        }

        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Destroy(gameObject);
        }
    }
}