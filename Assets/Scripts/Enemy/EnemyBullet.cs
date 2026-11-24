using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 敵およびボスが発射する専用弾クラス。
/// 撃ち主の記憶によるジャスト回避逆探知ワープ対応、プレイヤー被弾処理、
/// および高視認性・残像なしの丸光弾ビジュアルを担当。
/// =========================================================================================
/// </summary>
public class EnemyBullet : ProjectileBase
{
    [Header("敵弾ビジュアル設定（視認性重視・残像なし）")]
    [SerializeField] private Vector2 bulletVisualScale = new Vector2(0.36f, 0.36f);
    [SerializeField] private Color outerColor = new Color(1f, 0.1f, 0.48f);

    public Transform ShooterTransform { get; private set; }

    // 発射初期化（撃ち主の記憶と高視認性光弾の適用）
    public void Launch(Vector2 direction, Transform shooter = null)
    {
        ShooterTransform = shooter;

        transform.localScale = new Vector3(bulletVisualScale.x, bulletVisualScale.y, 1f);
        SyncColliderSize(bulletVisualScale);

        base.Launch(direction);
        ApplyGlowVisuals(outerColor, Color.white, new Vector2(0.55f, 0.55f), enableTrail: false);
    }

    // プレイヤー命中判定
    protected override void OnTriggerEnter2D(Collider2D other)
    {
        var playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.HandleIncomingBullet(this, damage, transform.position);
            return;
        }

        base.OnTriggerEnter2D(other);
    }

    // 敵の弾は味方（ボス自身や雑魚敵）には絶対にダメージを与えない（自爆完全防止）
    protected override void OnHitEnemy(Collider2D enemyCol)
    {
        // 何もしない（味方をスルー）
    }
}