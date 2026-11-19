using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ロケット着弾時、対空フラック炸開時、正拳突き等で発生する汎用爆発エフェクト・判定クラス。
/// 
/// 主な担当機能：
/// 1. 生成された瞬間に一瞬で広がる爆風アニメーション
/// 2. 爆風の範囲内にいる敵（雑魚・ボス問わず）に確実に範囲ダメージを与える
/// 3. Rigidbody2Dを内蔵し、相手がRigidbodyを持たないTriggerでも確実にヒットを検知する
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class FighterExplosion : MonoBehaviour
{
    [Header("爆風設定")]
    [Tooltip("爆風が与えるダメージ")]
    [SerializeField] private int damage = 5;
    [Tooltip("爆風が消滅するまでの寿命（秒）")]
    [SerializeField] private float lifeTime = 0.25f;
    [SerializeField] private AttackProperty attackProperty = AttackProperty.GuardBreak;

    // 爆発の対盾属性を外部から設定（ロケランはGuardBreak、フラックはNormal等）
    public void SetAttackProperty(AttackProperty prop) => attackProperty = prop;

    // コンポーネントの初期化と重力無視設定
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;

        // 爆風が一瞬ドカンと広がる演出
        Vector3 baseScale = transform.localScale;
        transform.localScale = Vector3.zero;
        transform.DOScale(baseScale * 1.5f, 0.12f).SetEase(Ease.OutBack);

        Destroy(gameObject, lifeTime);
    }

    // 爆風に巻き込まれた敵へ設定された属性でダメージを与える
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null)
        {
            Vector2 effectPos = other.ClosestPoint(transform.position);
            enemy.TakeDamage(damage, hitStop: 0.08f, ignoreInvincible: true, -1f, transform.position, attackProperty, effectPos);
        }
    }
}