using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのセミチャージ（ナパーム弾）で展開される「弾消し火柱（ファイアウォール）」。
/// 
/// 主な担当機能：
/// 1. 指定時間（2.5秒）その場で燃え盛り、範囲内の敵に一定間隔で継続ダメージを与える
/// 2. 敵の弾（EnemyBullet）だけを消滅させ、味方の弾は素通りさせる防壁機能
/// 3. Rigidbody2Dを内蔵し、雑魚敵がRigidbodyを持たなくても確実にヒットさせる
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class FirePillar : MonoBehaviour
{
    [Header("火柱設定")]
    [Tooltip("火柱が燃え続ける時間（秒）")]
    [SerializeField] private float duration = 2.5f;
    [Tooltip("1ヒットあたりのダメージ量")]
    [SerializeField] private int damagePerHit = 2;
    [Tooltip("継続ヒットする間隔（秒）")]
    [SerializeField] private float damageInterval = 0.4f;

    private float timer = 0f;
    private float hitTimer = 0f;

    // コンポーネントの初期化と出現アニメーション
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        Vector3 targetScale = transform.localScale;
        transform.localScale = new Vector3(targetScale.x, 0f, targetScale.z);
        transform.DOScaleY(targetScale.y, 0.15f).SetEase(Ease.OutBack);
    }

    // 燃焼時間の計測と消滅処理
    void Update()
    {
        timer += Time.deltaTime;
        hitTimer -= Time.deltaTime;

        if (timer >= duration)
        {
            transform.DOScaleY(0f, 0.15f).OnComplete(() => Destroy(gameObject));
            enabled = false;
        }
    }

    // 火柱の中にいる敵への継続ダメージおよび敵弾の消滅判定
    void OnTriggerStay2D(Collider2D other)
    {
        // 範囲内の敵への継続ダメージ
        if (hitTimer <= 0f)
        {
            var enemy = other.GetComponent<DummyEnemy>();
            if (enemy != null)
            {
                enemy.TakeDamage(damagePerHit, hitStop: 0.04f);
                hitTimer = damageInterval;
            }

            var boss = other.GetComponent<SimpleBoss>();
            if (boss != null)
            {
                boss.TakeDamage(damagePerHit, hitStop: 0.04f);
                hitTimer = damageInterval;
            }
        }

        // 触れた敵の弾を燃やし尽くして消滅させる
        var enemyBullet = other.GetComponent<EnemyBullet>();
        if (enemyBullet != null)
        {
            Destroy(other.gameObject);
        }
    }
}