using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（フルチャージ）で発射される対空フラック弾（拡散高射砲）。
/// 
/// 主な担当機能：
/// 1. 頭上・斜め上に向けて高速直進する対空散弾
/// 2. 上空の敵に直撃してダメージを与える
/// 3. 一定時間（0.4秒）で空中で破裂して小爆発を起こし、頭上の空間を制圧する
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class FlakBullet : MonoBehaviour
{
    [Header("対空弾設定")]
    [SerializeField] private float speed = 25f;
    [SerializeField] private int damage = 3;
    [SerializeField] private float airBurstTime = 0.45f; // 空中破裂までの時間
    [SerializeField] private GameObject explosionPrefab;

    private Vector2 moveDir;
    private float timer = 0f;

    // コンポーネントの初期化
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    // 指定された角度・方向へ対空射出する
    public void Launch(Vector2 direction)
    {
        moveDir = direction.normalized;
        float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    // 直進移動と空中破裂のカウントダウン
    void Update()
    {
        transform.position += (Vector3)(moveDir * speed * Time.deltaTime);

        timer += Time.deltaTime;
        if (timer >= airBurstTime)
        {
            Burst();
        }
    }

    // 敵または天井に当たった瞬間に起爆
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, hitStop: 0.06f);
            Burst();
            return;
        }

        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStop: 0.08f);
            Burst();
            return;
        }

        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Burst();
        }
    }

    // 空中で破裂して小爆風を残して消滅する
    private void Burst()
    {
        if (explosionPrefab != null)
        {
            GameObject exp = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            exp.transform.localScale = Vector3.one * 0.8f;
        }
        Destroy(gameObject);
    }
}