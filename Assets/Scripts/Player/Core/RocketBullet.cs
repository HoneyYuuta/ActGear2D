using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（短押し）で発射される大口径ロケット弾。
/// 
/// 主な担当機能：
/// 1. 高速で前方に直進する
/// 2. 実弾そのものにはダメージを持たせず、敵や地形に着弾した瞬間に爆発プレハブを起爆させる！
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class RocketBullet : MonoBehaviour
{
    [SerializeField] private float speed = 18f;
    [SerializeField] private GameObject explosionPrefab;

    private Vector2 moveDir;

    // コンポーネントの初期化
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    // ロケット弾を前方に発射する
    public void Launch(Vector2 direction)
    {
        moveDir = direction.normalized;
        float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        Destroy(gameObject, 2.0f);
    }

    // 直進移動
    void Update()
    {
        transform.position += (Vector3)(moveDir * speed * Time.deltaTime);
    }

    // 敵または地形に触れた瞬間に起爆する（直撃ダメージは与えず爆風に一任）
    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<DummyEnemy>() != null || other.GetComponent<SimpleBoss>() != null || other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Explode();
        }
    }

    // 爆発プレハブを生成して自身を消滅させる
    private void Explode()
    {
        if (explosionPrefab != null)
        {
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);
        }
        Destroy(gameObject);
    }
}