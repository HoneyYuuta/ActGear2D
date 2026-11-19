using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのサブ武器「水鉄砲バスター弾」クラス。
/// 
/// 主な担当機能：
/// 1. Lv0：小粒・直進・壁で消滅
/// 2. Lv1・Lv2：中〜大弾・壁抜け貫通
/// 3. Lv3：立体スクリュー公転光弾（演出） ➔ 着弾消滅 ➔ 斜め4方向拡散炸裂
/// 4. 拡散弾（Lv -1）：小型拡散弾としての直進
/// =========================================================================================
/// </summary>
public class ChargeBullet : ProjectileBase
{
    [Header("Lv3つよチャージ設定")]
    [SerializeField] private int mainDamage = 5;
    [SerializeField] private int spreadDamage = 2;
    [SerializeField] private float spreadSpeed = 22f;
    [SerializeField] private float spreadLifeTime = 0.35f;

    private int chargeLevel = 0;
    private GameObject orb1;
    private GameObject orb2;
    private SpriteRenderer orbSr1;
    private SpriteRenderer orbSr2;
    private float orbitAngle = 0f;
    private float orbitRadiusY = 0.45f;
    private float orbitRadiusX = 0.15f;
    private float orbitSpeed = 720f;

    // フルチャージ（Lv2）のみ壁を貫通
    protected override bool CanPierceWall => (chargeLevel == 2);
    // セミ（Lv1）とフル（Lv2）は敵を貫通
    protected override bool CanPierceEnemy => (chargeLevel == 1 || chargeLevel == 2);
    // Lv2・Lv3は盾破壊、Lv0・Lv1・拡散弾は通常（正面の盾に弾かれる）
    protected override AttackProperty BulletAttackProperty => (chargeLevel >= 2) ? AttackProperty.GuardBreak : AttackProperty.Normal;

    protected override float HitStopDuration => (chargeLevel >= 2) ? 0.05f : 0f;

    // チャージレベルに応じた発射初期化
    public void Launch(Vector2 direction, int level)
    {
        chargeLevel = level;

        float yOffset = chargeLevel * 0.08f;
        transform.position += new Vector3(0f, yOffset, 0f);

        switch (chargeLevel)
        {
            case 0:
                damage = 1;
                bulletRadius = 0.12f;
                transform.localScale = new Vector3(0.25f, 0.15f, 1f);
                if (sr != null) sr.color = Color.yellow;
                break;

            case 1:
                damage = 2;
                bulletRadius = 0.2f;
                transform.localScale = new Vector3(0.45f, 0.3f, 1f);
                if (sr != null) sr.color = Color.green;
                break;

            case 2:
                damage = 3;
                bulletRadius = 0.3f;
                transform.localScale = new Vector3(0.7f, 0.5f, 1f);
                if (sr != null) sr.color = new Color(0.2f, 0.7f, 1f);
                break;

            case 3:
                damage = mainDamage;
                bulletRadius = 0.35f;
                transform.localScale = new Vector3(1.1f, 0.8f, 1f);
                if (sr != null) sr.color = new Color(1f, 0.15f, 0.15f);
                CreateOrbitingOrbs();
                break;
        }

        base.Launch(direction);
    }

    // 拡散光弾としての発射初期化
    public void LaunchAsSpreadBullet(Vector2 direction)
    {
        chargeLevel = -1;
        damage = spreadDamage;
        speed = spreadSpeed;
        lifeTime = spreadLifeTime;
        bulletRadius = 0.12f;

        transform.localScale = new Vector3(0.35f, 0.2f, 1f);
        if (sr != null) sr.color = new Color(1f, 0.4f, 0.1f);

        base.Launch(direction);
    }

    // Lv3専用：周囲をスクリュー回転する光弾の生成
    private void CreateOrbitingOrbs()
    {
        if (sr == null || sr.sprite == null) return;
        orb1 = CreateSingleOrb("OrbitOrb1", out orbSr1);
        orb2 = CreateSingleOrb("OrbitOrb2", out orbSr2);
    }

    private GameObject CreateSingleOrb(string orbName, out SpriteRenderer orbSr)
    {
        GameObject orb = new GameObject(orbName);
        orb.transform.SetParent(transform);
        orb.transform.localPosition = Vector3.zero;
        orb.transform.localScale = Vector3.one * 0.35f;

        orbSr = orb.AddComponent<SpriteRenderer>();
        orbSr.sprite = sr.sprite;
        orbSr.color = new Color(1f, 0.6f, 0.2f, 0.9f);
        orbSr.sortingLayerID = sr.sortingLayerID;
        orbSr.sortingOrder = sr.sortingOrder + 1;

        return orb;
    }

    // 毎フレームの立体スクリュー公転更新
    protected override void OnUpdate()
    {
        if (chargeLevel == 3)
        {
            orbitAngle += orbitSpeed * Time.deltaTime;
            float rad1 = orbitAngle * Mathf.Deg2Rad;
            float rad2 = (orbitAngle + 180f) * Mathf.Deg2Rad;

            UpdateOrb(orb1, orbSr1, rad1);
            UpdateOrb(orb2, orbSr2, rad2);
        }
    }

    private void UpdateOrb(GameObject orb, SpriteRenderer orbSr, float rad)
    {
        if (orb == null || orbSr == null) return;

        float y = Mathf.Sin(rad) * orbitRadiusY;
        float zDepth = Mathf.Cos(rad);
        float x = zDepth * orbitRadiusX;

        orb.transform.localPosition = new Vector3(x, y, 0f);

        if (zDepth > 0)
        {
            orbSr.sortingOrder = sr.sortingOrder + 1;
            orb.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.48f, zDepth);
        }
        else
        {
            orbSr.sortingOrder = sr.sortingOrder - 1;
            orb.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.22f, -zDepth);
        }
    }

    // 壁接触時
    protected override void OnHitWall(RaycastHit2D hit)
    {
        if (chargeLevel == 3)
        {
            ExplodeAndSpread();
            return;
        }
        base.OnHitWall(hit);
    }

    // 敵命中時（1ヒット記録・跳弾・盾破壊・Lv3拡散・貫通を完結）
    protected override void OnHitEnemy(Collider2D enemyCol)
    {
        var enemy = enemyCol.GetComponent<EnemyBase>();
        if (enemy != null)
        {
            // 既にヒット済みの敵ならスキップ（貫通中の多段ヒットや盾破壊後の追い打ち防止）
            if (hitEnemies.Contains(enemy)) return;
            hitEnemies.Add(enemy);

            Vector2 hitSource = (Vector2)transform.position - moveDirection * 0.5f;
            float bulletAngle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            Color? effectColor = (sr != null) ? sr.color : (Color?)null;
            DamageResult result = enemy.TakeDamage(damage, HitStopDuration, IgnoreEnemyInvincible, -1f, hitSource, BulletAttackProperty, transform.position, HitEffectType, bulletAngle, effectColor);            // 正面の盾に防がれたら斜め上へ跳弾
            if (result == DamageResult.Blocked)
            {
                Deflect();
                return;
            }
        }

        // Lv3つよチャージは着弾で4方向へ拡散して消滅
        if (chargeLevel == 3)
        {
            ExplodeAndSpread();
            return;
        }

        // Lv1・Lv2の貫通弾でなければ消滅
        if (!CanPierceEnemy)
        {
            Destroy(gameObject);
        }
    }

    // Lv3着弾時の消滅および斜め4方向拡散
    private void ExplodeAndSpread()
    {
        if (orb1 != null) Destroy(orb1);
        if (orb2 != null) Destroy(orb2);

        float[] spreadAngles = new float[] { 45f, 135f, 225f, 315f };

        foreach (float ang in spreadAngles)
        {
            float rad = ang * Mathf.Deg2Rad;
            Vector2 spreadDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;

            GameObject spreadObj = Instantiate(gameObject, transform.position, Quaternion.identity);
            var spreadBullet = spreadObj.GetComponent<ChargeBullet>();
            if (spreadBullet != null)
            {
                spreadBullet.LaunchAsSpreadBullet(spreadDir);
            }
        }

        Destroy(gameObject);
    }
}