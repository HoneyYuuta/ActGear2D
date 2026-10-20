using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（短押し）で発射される大口径ロケット弾。
/// 
/// 主な担当機能：
/// 1. 高速で前方に直進する
/// 2. 敵や地形にぶつかった瞬間、爆発プレハブを生成して周囲を巻き込む範囲ダメージを発生させる
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class RocketBullet : MonoBehaviour
{
    [SerializeField] private float speed = 18f;
    [SerializeField] private GameObject explosionPrefab; // 着弾時の爆発プレハブ

    private Vector2 moveDir;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    public void Launch(Vector2 direction)
    {
        moveDir = direction.normalized;
        float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        Destroy(gameObject, 2.0f); // 2秒で寿命
    }

    void Update()
    {
        transform.position += (Vector3)(moveDir * speed * Time.deltaTime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // 敵または地形に当たったら起爆！
        if (other.GetComponent<DummyEnemy>() != null || other.GetComponent<SimpleBoss>() != null || other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Explode();
        }
    }

    private void Explode()
    {
        if (explosionPrefab != null)
        {
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);
        }
        Destroy(gameObject);
    }
}