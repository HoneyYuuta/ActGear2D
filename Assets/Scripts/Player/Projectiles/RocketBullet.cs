using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（短押し）で発射される大口径ロケット弾。
/// 敵や壁に着弾した瞬間に爆発プレハブ（FighterExplosion）を起爆。
/// =========================================================================================
/// </summary>
public class RocketBullet : ProjectileBase
{
    [SerializeField] private GameObject explosionPrefab;

    // 壁接触時に即爆発
    protected override void OnHitWall(RaycastHit2D hit)
    {
        Explode();
    }

    // 敵命中時に即爆発
    protected override void OnHitEnemy(Collider2D enemyCol)
    {
        Explode();
    }

    // 爆発プレハブとSEを生成して消滅
    private void Explode()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.Explosion);
        }
        if (explosionPrefab != null)
        {
            GameObject exp = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            var fe = exp.GetComponent<FighterExplosion>();
            if (fe != null) fe.SetAttackProperty(AttackProperty.GuardBreak);
        }
        Destroy(gameObject);
    }
}