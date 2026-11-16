using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのメイン武器「マシンガン実体弾」クラス。
/// ProjectileBaseを継承し、プレイヤーの慣性速度加算およびヒットストップなしの連射性能を実現。
/// =========================================================================================
/// </summary>
public class ArmorBullet : ProjectileBase
{
    // ヒットストップなしで軽快に連射
    protected override float HitStopDuration => 0f;

    // プレイヤーの進行方向速度を弾速へ上乗せして発射
    public void Launch(Vector2 direction, float additionalSpeed)
    {
        speed += Mathf.Max(0f, additionalSpeed);
        base.Launch(direction);
    }
}