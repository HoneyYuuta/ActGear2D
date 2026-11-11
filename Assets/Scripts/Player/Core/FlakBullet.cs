using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（フルチャージ）で発射される対空フラック弾（拡散高射砲）。
/// 
/// 主な担当機能：
/// 1. 頭上・斜め上に向けて高速直進する
/// 2. 敵や天井に触れた瞬間、または一定時間経過で空中で破裂し、爆発プレハブで頭上を爆砕する！
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class FlakBullet : MonoBehaviour
{
    [Header("対空弾設定")]
    [SerializeField] private float speed = 25f;
    [SerializeField] private float airBurstTime = 0.45f;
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

    // 敵または天井に当たった瞬間に起爆（直撃ダメージは与えず爆風に一任）
    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<DummyEnemy>() != null || other.GetComponent<SimpleBoss>() != null || other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Burst();
        }
    }

    // 空中で破裂して爆風エフェクトを生成して消滅する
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