using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 敵およびボスが発射する専用弾クラス。
/// 撃ち主の記憶によるジャスト回避逆探知ワープ対応、およびプレイヤー被弾処理を担当。
/// =========================================================================================
/// </summary>
public class EnemyBullet : ProjectileBase
{
    public Transform ShooterTransform { get; private set; }

    // 発射初期化（撃ち主を記憶）
    public void Launch(Vector2 direction, Transform shooter = null)
    {
        ShooterTransform = shooter;
        base.Launch(direction);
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