using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（フルチャージ）で発射される対空散弾。
/// 壁・天井接触または時間経過による空中破裂で爆発を生成。
/// =========================================================================================
/// </summary>
public class FlakBullet : ProjectileBase
{
    [SerializeField] private GameObject explosionPrefab;

    // 壁・天井接触時に破裂
    protected override void OnHitWall(RaycastHit2D hit)
    {
        Burst();
    }

    // 敵命中時に破裂
    protected override void OnHitEnemy(Collider2D enemyCol)
    {
        Burst();
    }

    // 寿命（空中破裂時間）切れ時に破裂
    protected override void OnLifeTimeExpired()
    {
        Burst();
    }

    // 爆風を生成して消滅
    private void Burst()
    {
        if (explosionPrefab != null)
        {
            GameObject exp = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            exp.transform.localScale = Vector3.one * 0.8f;
            var fe = exp.GetComponent<FighterExplosion>();
            if (fe != null) fe.SetAttackProperty(AttackProperty.Normal); // フラック爆風は正面ガードされる
        }
        Destroy(gameObject);
    }
}