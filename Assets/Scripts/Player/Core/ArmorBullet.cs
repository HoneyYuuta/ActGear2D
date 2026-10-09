using UnityEngine;

/// <summary>
/// ガトリングから発射される弾
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ArmorBullet : MonoBehaviour
{
    [SerializeField] private float speed = 25f;       // 弾速（超高速）
    [SerializeField] private int damage = 1;          // 威力
    [SerializeField] private float lifeTime = 1.5f;   // 画面外で消えるまでの寿命

    private Vector2 moveDirection;
    private Rigidbody2D rb;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;
    }

    /// <summary>
    /// 弾を発射する
    /// </summary>
    public void Launch(Vector2 direction)
    {
        moveDirection = direction.normalized;
        // 進行方向に向けて弾を回転
        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        Destroy(gameObject, lifeTime); // 寿命で自動消滅
    }

    void Update()
    {
        // まっすぐ飛ぶ
        transform.position += (Vector3)(moveDirection * speed * Time.deltaTime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // 敵に命中！
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        // 床や壁（Groundレイヤー）に当たっても消滅
        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Destroy(gameObject);
        }
    }
}