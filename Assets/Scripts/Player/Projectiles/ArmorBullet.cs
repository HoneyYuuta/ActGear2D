using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのメイン武器「マシンガン実体弾」クラス。
/// プレイヤーの慣性速度加算、ヒットストップなしの連射性能、および細長曳光弾の見た目を担当。
/// =========================================================================================
/// </summary>
public class ArmorBullet : ProjectileBase
{
    [Header("マシンガン光弾見た目設定")]
    [SerializeField] private Vector2 bulletVisualScale = new Vector2(0.46f, 0.13f);
    [SerializeField] private Color outerColor = new Color(1f, 0.72f, 0.1f);
    [SerializeField] private float trailTime = 0.045f;

    // ヒットストップなしで軽快に連射
    protected override float HitStopDuration => 0f;

    // プレイヤーの進行方向速度を弾速へ上乗せして発射
    public void Launch(Vector2 direction, float additionalSpeed)
    {
        speed += Mathf.Max(0f, additionalSpeed);

        transform.localScale = new Vector3(bulletVisualScale.x, bulletVisualScale.y, 1f);
        SyncColliderSize(bulletVisualScale);

        base.Launch(direction);
        ApplyGlowVisuals(outerColor, Color.white, new Vector2(0.65f, 0.55f), true, trailTime, bulletVisualScale.y * 0.72f);
    }

    // 盾に弾かれた際は残像を止めて跳弾する
    protected override void Deflect()
    {
        if (cachedTrail != null) cachedTrail.emitting = false;
        base.Deflect();
    }
}