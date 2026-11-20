using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのサブ武器「水鉄砲バスター弾」クラス。
/// 
/// 主な担当機能：
/// 1. Lv0〜Lv3および拡散弾の性能・判定・色・サイズ管理
/// 2. 二重発光コア・軌道残像（TrailRenderer）・先端衝撃波（LineRenderer）の段階的演出
/// 3. Lv3専用：X軸立体スクリュー公転光弾 ➔ 着弾消滅 ➔ 斜め4方向拡散炸裂
/// =========================================================================================
/// </summary>
public class ChargeBullet : ProjectileBase
{
    [Header("Lv3つよチャージ設定")]
    [SerializeField] private int mainDamage = 5;
    [SerializeField] private int spreadDamage = 2;
    [SerializeField] private float spreadSpeed = 22f;
    [SerializeField] private float spreadLifeTime = 0.35f;

    [Header("光弾・軌道・衝撃波パーツ")]
    [Tooltip("中心で白く光るコアのSpriteRenderer")]
    [SerializeField] private SpriteRenderer coreRenderer;
    [Tooltip("軌道残像用のTrailRenderer")]
    [SerializeField] private TrailRenderer trailRenderer;
    [Tooltip("先端を覆う衝撃波オーラ用のLineRenderer")]
    [SerializeField] private LineRenderer shockwaveLine;

    [Header("衝撃波の形状調整")]
    [SerializeField] private int shockwaveSegments = 15;
    [SerializeField] private float shockwaveTipOffset = 0.62f;
    [SerializeField] private float shockwaveSweepBack = 0.78f;
    [SerializeField] private float shockwaveWidthY = 0.68f;

    private int chargeLevel = 0;
    private float baseShockwaveLineWidth = 0f;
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

    // パーツ参照の自動取得および初期セットアップ
    protected override void Awake()
    {
        base.Awake();

        if (trailRenderer == null) trailRenderer = GetComponent<TrailRenderer>();
        if (shockwaveLine == null) shockwaveLine = GetComponentInChildren<LineRenderer>(true);

        if (coreRenderer == null)
        {
            Transform coreTr = transform.Find("CoreVisual");
            if (coreTr != null) coreRenderer = coreTr.GetComponent<SpriteRenderer>();
        }

        SetupShockwaveGeometry();
    }

    // チャージレベルに応じた発射初期化
    public void Launch(Vector2 direction, int level)
    {
        chargeLevel = level;

        float yOffset = chargeLevel * 0.08f;
        transform.position += new Vector3(0f, yOffset, 0f);

        Color bulletColor = Color.yellow;

        switch (chargeLevel)
        {
            case 0:
                damage = 1;
                bulletRadius = 0.12f;
                transform.localScale = new Vector3(0.28f, 0.18f, 1f);
                bulletColor = Color.yellow;
                break;

            case 1:
                damage = 2;
                bulletRadius = 0.2f;
                transform.localScale = new Vector3(0.5f, 0.34f, 1f);
                bulletColor = Color.green;
                break;

            case 2:
                damage = 3;
                bulletRadius = 0.3f;
                transform.localScale = new Vector3(0.75f, 0.52f, 1f);
                bulletColor = new Color(0.2f, 0.7f, 1f);
                break;

            case 3:
                damage = mainDamage;
                bulletRadius = 0.35f;
                transform.localScale = new Vector3(1.1f, 0.8f, 1f);
                bulletColor = new Color(1f, 0.15f, 0.15f);
                CreateOrbitingOrbs();
                break;
        }

        if (sr != null) sr.color = bulletColor;

        base.Launch(direction);
        ApplyChargeVisuals(chargeLevel, bulletColor);
    }

    // 拡散光弾としての発射初期化
    public void LaunchAsSpreadBullet(Vector2 direction)
    {
        chargeLevel = -1;
        damage = spreadDamage;
        speed = spreadSpeed;
        lifeTime = spreadLifeTime;
        bulletRadius = 0.12f;

        Color spreadColor = new Color(1f, 0.4f, 0.1f);
        transform.localScale = new Vector3(0.35f, 0.2f, 1f);
        if (sr != null) sr.color = spreadColor;

        base.Launch(direction);
        ApplyChargeVisuals(chargeLevel, spreadColor);
    }

    // チャージ段階に応じた軌道残像・コア・先端衝撃波の強弱を設定
    private void ApplyChargeVisuals(int level, Color bulletColor)
    {
        if (coreRenderer != null)
        {
            coreRenderer.enabled = true;
            coreRenderer.color = Color.white;
        }

        // 軌道残像（TrailRenderer）の段階設定（位置決定後にClearしてワープ線を防ぐ）
        if (trailRenderer != null)
        {
            trailRenderer.Clear();

            if (level <= 0)
            {
                trailRenderer.emitting = false;
                trailRenderer.enabled = false;
            }
            else
            {
                trailRenderer.enabled = true;
                trailRenderer.emitting = true;

                float trailTime = level switch
                {
                    1 => 0.08f,
                    2 => 0.14f,
                    3 => 0.18f,
                    _ => 0.05f
                };
                float trailWidth = level switch
                {
                    1 => 0.24f,
                    2 => 0.44f,
                    3 => 0.68f,
                    _ => 0.1f
                };

                trailRenderer.time = trailTime;
                trailRenderer.widthMultiplier = trailWidth;

                Gradient grad = new Gradient();
                grad.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(Color.Lerp(bulletColor, Color.white, 0.5f), 0f),
                        new GradientColorKey(bulletColor, 0.4f),
                        new GradientColorKey(bulletColor, 1f)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0.85f, 0f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                trailRenderer.colorGradient = grad;
            }
        }

        // 先端衝撃波オーラ（LineRenderer）の段階設定
        if (shockwaveLine != null)
        {
            if (level <= 0)
            {
                shockwaveLine.enabled = false;
                baseShockwaveLineWidth = 0f;
            }
            else
            {
                shockwaveLine.enabled = true;

                baseShockwaveLineWidth = level switch
                {
                    1 => 0.07f,
                    2 => 0.13f,
                    3 => 0.2f,
                    _ => 0.05f
                };
                float alpha = level switch
                {
                    1 => 0.6f,
                    2 => 0.85f,
                    3 => 1.0f,
                    _ => 0.5f
                };

                shockwaveLine.widthMultiplier = baseShockwaveLineWidth;

                Color tipColor = Color.Lerp(bulletColor, Color.white, 0.65f);
                Color tailColor = bulletColor;
                Gradient swGrad = new Gradient();
                swGrad.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(tailColor, 0f),
                        new GradientColorKey(tipColor, 0.5f),
                        new GradientColorKey(tailColor, 1f)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(alpha, 0.5f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                shockwaveLine.colorGradient = swGrad;
            }
        }
    }

    // 先端衝撃波の放物線ジオメトリと太さカーブを構築
    private void SetupShockwaveGeometry()
    {
        if (shockwaveLine == null) return;

        shockwaveLine.useWorldSpace = false;
        shockwaveLine.positionCount = shockwaveSegments;

        if (shockwaveLine.sharedMaterial == null && sr != null && sr.sharedMaterial != null)
        {
            shockwaveLine.sharedMaterial = sr.sharedMaterial;
        }

        if (sr != null)
        {
            shockwaveLine.sortingLayerID = sr.sortingLayerID;
            shockwaveLine.sortingOrder = sr.sortingOrder + 2;
        }

        // 中央が太く両端が針のように尖る幅カーブを設定
        AnimationCurve widthCurve = new AnimationCurve(
            new Keyframe(0f, 0f),
            new Keyframe(0.5f, 1f),
            new Keyframe(1f, 0f)
        );
        shockwaveLine.widthCurve = widthCurve;

        UpdateShockwavePoints(1f);
    }

    // 脈動倍率に応じて放物線状の衝撃波頂点を更新
    private void UpdateShockwavePoints(float pulseScale)
    {
        if (shockwaveLine == null) return;

        for (int i = 0; i < shockwaveSegments; i++)
        {
            float t = Mathf.Lerp(-1f, 1f, (float)i / (shockwaveSegments - 1));
            float x = (shockwaveTipOffset * pulseScale) - (shockwaveSweepBack * pulseScale) * (t * t);
            float y = (shockwaveWidthY * pulseScale) * t;
            shockwaveLine.SetPosition(i, new Vector3(x, y, 0f));
        }
    }

    // 毎フレームの立体スクリュー公転および先端衝撃波の脈動アニメーション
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

        if (shockwaveLine != null && shockwaveLine.enabled && baseShockwaveLineWidth > 0f)
        {
            float pulseSpeed = (chargeLevel == 3) ? 45f : 30f;
            float pulseAmount = (chargeLevel == 3) ? 0.14f : 0.08f;
            float wave = Mathf.Sin(Time.time * pulseSpeed);
            float pulseScale = 1f + wave * pulseAmount;

            UpdateShockwavePoints(pulseScale);
            shockwaveLine.widthMultiplier = baseShockwaveLineWidth * (1f + wave * 0.2f);
        }
    }

    // 盾に弾かれた際は衝撃波と軌道残像を消して跳弾する
    protected override void Deflect()
    {
        if (shockwaveLine != null) shockwaveLine.enabled = false;
        if (trailRenderer != null) trailRenderer.emitting = false;
        base.Deflect();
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
            if (hitEnemies.Contains(enemy)) return;
            hitEnemies.Add(enemy);

            Vector2 hitSource = (Vector2)transform.position - moveDirection * 0.5f;
            float bulletAngle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            Color? effectColor = (sr != null) ? sr.color : (Color?)null;
            DamageResult result = enemy.TakeDamage(damage, HitStopDuration, IgnoreEnemyInvincible, -1f, hitSource, BulletAttackProperty, transform.position, HitEffectType, bulletAngle, effectColor);

            if (result == DamageResult.Blocked)
            {
                Deflect();
                return;
            }
        }

        if (chargeLevel == 3)
        {
            ExplodeAndSpread();
            return;
        }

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