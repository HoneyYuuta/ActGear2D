using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのサブ攻撃「気功弾」クラス。
/// セミ（高速・小・長射程）とフル（低速・大・短射程）の性能切り替えを担当。
/// =========================================================================================
/// </summary>
public class KiBullet : ProjectileBase
{
    [Header("【セミチャージ設定】")]
    [SerializeField] private float semiSpeed = 24f;
    [SerializeField] private int semiDamage = 2;
    [SerializeField] private float semiLifeTime = 1.5f;

    [Header("【フルチャージ設定】")]
    [SerializeField] private float fullSpeed = 9f;
    [SerializeField] private int fullDamage = 4;
    [SerializeField] private float fullLifeTime = 0.6f;

    private bool isFullChargeBullet = false;
    protected override AttackProperty BulletAttackProperty => isFullChargeBullet ? AttackProperty.GuardBreak : AttackProperty.Normal;
    protected override EffectType HitEffectType => EffectType.KiExplosion;

    // 気功弾の発射初期化
    public void Launch(Vector2 direction, bool isFullCharge)
    {
        isFullChargeBullet = isFullCharge;
        if (isFullCharge)
        {
            speed = fullSpeed;
            damage = fullDamage;
            lifeTime = fullLifeTime;
            bulletRadius = 0.35f;
            transform.localScale = new Vector3(0.9f, 0.9f, 1f);
            if (sr != null) sr.color = new Color(0.2f, 0.6f, 1f);
            transform.position += new Vector3(0f, 0.15f, 0f);
        }
        else
        {
            speed = semiSpeed;
            damage = semiDamage;
            lifeTime = semiLifeTime;
            bulletRadius = 0.18f;
            transform.localScale = new Vector3(0.4f, 0.4f, 1f);
            if (sr != null) sr.color = new Color(0.4f, 0.9f, 1f);
        }

        base.Launch(direction);
    }
}