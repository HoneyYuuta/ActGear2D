using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ロケット着弾時、対空フラック炸開時、闘気纏い・魔神拳等で発生する汎用爆発エフェクト・判定クラス。
/// 
/// 主な担当機能：
/// 1. 外部指定スケールを反映した爆風拡大アニメーション（Start時に確定再生）
/// 2. カスタム設定（ダメージ・無敵貫通・ヒットストップ・蒼色等のカラー変更）対応
/// 3. 同一の敵への多段ヒット防止および範囲ダメージの適用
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

    private float hitStopDuration = 0.08f;
    private bool ignoreInvincible = true;
    private float customInvincibleTime = -1f;
    private bool hasCustomScale = false;
    private Vector3 customTargetScale = Vector3.one;

    private readonly HashSet<EnemyBase> hitEnemies = new HashSet<EnemyBase>();

    // 爆発の対盾属性を外部から設定（ロケランはGuardBreak、フラックはNormal等）
    public void SetAttackProperty(AttackProperty prop) => attackProperty = prop;

    // 闘気纏い等の範囲補強用パラメータ（ダメージ・無敵・属性・スケール・色）を一括設定
    public void SetupCustom(
        int newDamage,
        float newHitStop,
        bool shouldIgnoreInvincible,
        float newInvincibleTime,
        AttackProperty prop,
        float scaleMultiplier,
        Color? tintColor = null)
    {
        damage = newDamage;
        hitStopDuration = newHitStop;
        ignoreInvincible = shouldIgnoreInvincible;
        customInvincibleTime = newInvincibleTime;
        attackProperty = prop;

        hasCustomScale = true;
        customTargetScale = transform.localScale * scaleMultiplier;

        if (tintColor.HasValue)
        {
            ApplyTintColor(tintColor.Value);
        }
    }

    // SpriteRendererおよびParticleSystemの色を指定カラーへ染める
    private void ApplyTintColor(Color tint)
    {
        var renderers = GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var sr in renderers)
        {
            sr.color = new Color(tint.r, tint.g, tint.b, sr.color.a);
        }

        var particles = GetComponentsInChildren<ParticleSystem>(true);
        foreach (var ps in particles)
        {
            var main = ps.main;
            main.startColor = tint;
        }
    }

    // コンポーネントの初期化と重力無視設定
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    // 外部からのスケール変更を受け取った後に爆風拡大アニメーションを開始
    void Start()
    {
        Vector3 baseScale = hasCustomScale ? customTargetScale : transform.localScale;
        transform.DOKill();
        transform.localScale = Vector3.zero;
        transform.DOScale(baseScale * 1.5f, 0.12f).SetEase(Ease.OutBack);

        Destroy(gameObject, lifeTime);
    }

    // 爆風に巻き込まれた敵へ設定された属性で1回ずつダメージを与える
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null && !hitEnemies.Contains(enemy))
        {
            hitEnemies.Add(enemy);
            Vector2 effectPos = other.ClosestPoint(transform.position);
            enemy.TakeDamage(damage, hitStop: hitStopDuration, ignoreInvincible: ignoreInvincible, customInvincibleTime: customInvincibleTime, hitSourcePos: transform.position, attackProperty: attackProperty, hitEffectPos: effectPos);
        }
    }
}