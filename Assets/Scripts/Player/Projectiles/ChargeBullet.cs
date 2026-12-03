using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのサブ武器「水鉄砲バスター弾」クラス。
/// 
/// 主な担当機能：
/// 1. 引き締まった白コア＋鮮明な発光色の二重光弾ビジュアル制御
/// 2. Lv1〜Lv3・拡散弾への「途切れないスプライト残像」適用（Lv0豆は残像なし）
/// 3. Lv3専用：途切れない残像付き細長光弾2本の螺旋追従 ➔ 着弾時の斜め4方向拡散
/// =========================================================================================
/// </summary>
public class ChargeBullet : ProjectileBase
{
    [Header("Lv3つよチャージ設定")]
    [SerializeField] private int mainDamage = 5;
    [SerializeField] private int spreadDamage = 2;
    [SerializeField] private float spreadLifeTime = 0.65f;
    [SerializeField] private float spreadTrailDuration = 0.065f;
    [SerializeField] private float spreadAngularSpeed = 540f;
    [SerializeField] private float spreadRadialSpeed = 11f;
    [SerializeField] private float spreadStartSpeedRatio = 0.2f;
    [SerializeField] private float spreadEndSpeedRatio = 1.8f;
    [SerializeField] private float spreadAccelTime = 0.18f;

    [Header("各レベルの見た目スケール（直径1ユニット基準）")]
    [SerializeField] private Vector2 lv0Scale = new Vector2(0.20f, 0.11f);
    [SerializeField] private Vector2 lv1Scale = new Vector2(0.68f, 0.28f);
    [SerializeField] private Vector2 lv2Scale = new Vector2(1.22f, 0.64f);
    [SerializeField] private Vector2 lv3Scale = new Vector2(1.36f, 0.72f);
    [SerializeField] private Vector2 spreadScale = new Vector2(0.46f, 0.21f);

    [Header("光弾パーツ")]
    [Tooltip("中心で白く光るコアのSpriteRenderer")]
    [SerializeField] private SpriteRenderer coreRenderer;
    [Tooltip("旧軌道残像用のTrailRenderer（自動無効化用）")]
    [SerializeField] private TrailRenderer trailRenderer;

    [Header("Lv3追従オーブ設定")]
    [SerializeField] private float orbitRadiusY = 0.60f;
    [SerializeField] private float orbitRadiusX = 0.16f;
    [SerializeField] private float orbitSpeed = 760f;

    private int chargeLevel = 0;

    private GameObject orb1;
    private GameObject orb2;
    private SpriteRenderer orbSr1;
    private SpriteRenderer orbSr2;
    private Vector3 lastOrb1Pos;
    private Vector3 lastOrb2Pos;
    private bool hasExploded = false;
    private float orbitAngle = 0f;
    private Vector3 spiralOrigin;
    private float spiralAngle = 0f;
    private float spiralRadius = 0.2f;

    // フルチャージ（Lv2）およびLv3拡散弾は壁・地面を貫通
    protected override bool CanPierceWall => (chargeLevel == 2 || chargeLevel == -1);
    // セミ（Lv1）・フル（Lv2）・Lv3拡散弾は敵を貫通
    protected override bool CanPierceEnemy => (chargeLevel == 1 || chargeLevel == 2 || chargeLevel == -1);
    // Lv2・Lv3は盾破壊、Lv0・Lv1・拡散弾は通常（正面の盾に弾かれる）
    protected override AttackProperty BulletAttackProperty => (chargeLevel >= 2) ? AttackProperty.GuardBreak : AttackProperty.Normal;

    protected override float HitStopDuration => (chargeLevel >= 2) ? 0.05f : 0f;

    // パーツ参照取得と黒枠なし発光スプライト適用
    protected override void Awake()
    {
        base.Awake();

        if (trailRenderer == null) trailRenderer = GetComponent<TrailRenderer>();
        if (trailRenderer != null)
        {
            trailRenderer.Clear();
            trailRenderer.emitting = false;
            trailRenderer.enabled = false;
        }

        if (coreRenderer == null)
        {
            Transform coreTr = transform.Find("CoreVisual");
            if (coreTr != null) coreRenderer = coreTr.GetComponent<SpriteRenderer>();
        }

        Sprite glowSprite = GetGlowSprite();
        if (sr != null)
        {
            sr.sprite = glowSprite;
            if (additiveMaterial != null) sr.sharedMaterial = additiveMaterial;
        }
        if (coreRenderer != null)
        {
            coreRenderer.sprite = glowSprite;
            if (additiveMaterial != null) coreRenderer.sharedMaterial = additiveMaterial;
        }
    }

    // チャージレベルに応じた発射初期化
    public void Launch(Vector2 direction, int level)
    {
        chargeLevel = level;

        float yOffset = chargeLevel * 0.08f;
        transform.position += new Vector3(0f, yOffset, 0f);

        Vector2 targetScale = lv0Scale;
        Color bulletColor = Color.yellow;

        switch (chargeLevel)
        {
            case 0:
                damage = 1;
                bulletRadius = 0.12f;
                targetScale = lv0Scale;
                bulletColor = new Color(1f, 0.88f, 0.15f);
                break;

            case 1:
                damage = 2;
                bulletRadius = 0.18f;
                targetScale = lv1Scale;
                bulletColor = new Color(0.15f, 0.95f, 0.35f);
                break;

            case 2:
                damage = 3;
                bulletRadius = 0.32f;
                targetScale = lv2Scale;
                bulletColor = new Color(0.12f, 0.60f, 1f);
                break;

            case 3:
                damage = mainDamage;
                bulletRadius = 0.36f;
                targetScale = lv3Scale;
                bulletColor = new Color(1f, 0.12f, 0.15f);
                break;
        }

        transform.localScale = new Vector3(targetScale.x, targetScale.y, 1f);
        SyncColliderSize(targetScale);
        if (sr != null) sr.color = bulletColor;

        base.Launch(direction);
        ApplyChargeVisuals(chargeLevel);

        if (chargeLevel == 3)
        {
            CreateOrbitingOrbs();
        }
    }

    // 渦巻き拡散光弾としての発射初期化（最初はゆっくり出て直後に加速）
    public void LaunchAsSpreadBullet(Vector3 originPos, float initialAngleDeg)
    {
        chargeLevel = -1;
        hasExploded = false;
        IsDeflected = false;
        lifeTimer = 0f;
        groundIgnoreTimer = 0f;
        hitEnemies.Clear();
        if (col != null) col.enabled = true;

        damage = spreadDamage;
        lifeTime = spreadLifeTime;
        bulletRadius = 0.12f;

        spiralOrigin = originPos;
        spiralAngle = initialAngleDeg;
        spiralRadius = 0.2f;

        Vector2 tangentVel = CalculateSpiralDelta(Time.fixedDeltaTime, spreadStartSpeedRatio) / Time.fixedDeltaTime;
        speed = tangentVel.magnitude;

        Color spreadColor = new Color(1f, 0.78f, 0.1f);
        transform.localScale = new Vector3(spreadScale.x, spreadScale.y, 1f);
        SyncColliderSize(spreadScale);
        if (sr != null) sr.color = spreadColor;

        base.Launch(tangentVel.normalized);
        ApplyChargeVisuals(chargeLevel);
    }

    // 指定時間後・指定速度倍率での渦巻き目標位置への移動ベクトルを算出
    private Vector2 CalculateSpiralDelta(float dt, float speedMultiplier)
    {
        float nextAngle = spiralAngle + spreadAngularSpeed * speedMultiplier * dt;
        float nextRadius = spiralRadius + spreadRadialSpeed * speedMultiplier * dt;
        float rad = nextAngle * Mathf.Deg2Rad;
        Vector3 nextPos = spiralOrigin + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * nextRadius;
        return (Vector2)(nextPos - transform.position);
    }

    // チャージ段階に応じた白コアと途切れない半透明ベール残像を設定
    private void ApplyChargeVisuals(int level)
    {
        if (coreRenderer != null)
        {
            coreRenderer.enabled = true;
            if (level == 0)
            {
                coreRenderer.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
                coreRenderer.color = new Color(1f, 1f, 0.85f, 0.7f);
            }
            else
            {
                coreRenderer.transform.localScale = new Vector3(0.58f, 0.54f, 1f);
                coreRenderer.color = Color.white;
            }
        }

        switch (level)
        {
            case 0:
                InitContinuousTrail(0f);
                break;
            case 1:
                InitContinuousTrail(duration: 0.08f, stepDistance: 0.055f, startAlpha: 0.07f, endScaleRatio: 0.25f);
                break;
            case 2:
                InitContinuousTrail(duration: 0.11f, stepDistance: 0.065f, startAlpha: 0.08f, endScaleRatio: 0.20f);
                break;
            case 3:
                InitContinuousTrail(duration: 0.13f, stepDistance: 0.07f, startAlpha: 0.085f, endScaleRatio: 0.20f);
                break;
            default:
                InitContinuousTrail(duration: spreadTrailDuration, stepDistance: 0.05f, startAlpha: 0.07f, endScaleRatio: 0.25f);
                break;
        }
    }

    // 毎フレームの螺旋公転・オーブ残像・加速渦巻き拡散軌道の更新
    protected override void OnUpdate()
    {
        if (chargeLevel == 3)
        {
            orbitAngle += orbitSpeed * Time.deltaTime;
            float rad1 = orbitAngle * Mathf.Deg2Rad;
            float rad2 = (orbitAngle + 180f) * Mathf.Deg2Rad;

            UpdateOrb(orb1, orbSr1, rad1, ref lastOrb1Pos);
            UpdateOrb(orb2, orbSr2, rad2, ref lastOrb2Pos);
        }
        else if (chargeLevel == -1 && !IsDeflected && Time.deltaTime > 0.0001f)
        {
            float t = Mathf.Clamp01(lifeTimer / Mathf.Max(0.01f, spreadAccelTime));
            float speedMult = Mathf.Lerp(spreadStartSpeedRatio, spreadEndSpeedRatio, t * t);

            spiralAngle += spreadAngularSpeed * speedMult * Time.deltaTime;
            spiralRadius += spreadRadialSpeed * speedMult * Time.deltaTime;

            float rad = spiralAngle * Mathf.Deg2Rad;
            Vector3 nextPos = spiralOrigin + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * spiralRadius;
            Vector2 delta = (Vector2)(nextPos - transform.position);

            if (delta.sqrMagnitude > 0.00001f)
            {
                moveDirection = delta.normalized;
                speed = delta.magnitude / Time.deltaTime;
                float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }

    // Lv3専用：細長光弾＋白コアの螺旋追従オーブ2本を生成
    private void CreateOrbitingOrbs()
    {
        if (sr == null || sr.sprite == null) return;
        orb1 = CreateSingleOrb("OrbitOrb1", out orbSr1);
        orb2 = CreateSingleOrb("OrbitOrb2", out orbSr2);
        lastOrb1Pos = orb1.transform.position;
        lastOrb2Pos = orb2.transform.position;
    }

    private GameObject CreateSingleOrb(string orbName, out SpriteRenderer orbSr)
    {
        GameObject orb = new GameObject(orbName);
        orb.transform.SetParent(transform);
        orb.transform.localPosition = Vector3.zero;
        orb.transform.localRotation = Quaternion.identity;
        orb.transform.localScale = new Vector3(0.32f, 0.24f, 1f);

        orbSr = orb.AddComponent<SpriteRenderer>();
        orbSr.sprite = GetGlowSprite();
        orbSr.color = new Color(1f, 0.85f, 0.1f, 0.95f);
        if (additiveMaterial != null) orbSr.sharedMaterial = additiveMaterial;
        orbSr.sortingLayerID = sr.sortingLayerID;
        orbSr.sortingOrder = sr.sortingOrder + 1;

        GameObject orbCore = new GameObject("OrbCore");
        orbCore.transform.SetParent(orb.transform);
        orbCore.transform.localPosition = Vector3.zero;
        orbCore.transform.localRotation = Quaternion.identity;
        orbCore.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
        var coreSr = orbCore.AddComponent<SpriteRenderer>();
        coreSr.sprite = GetGlowSprite();
        coreSr.color = Color.white;
        if (additiveMaterial != null) coreSr.sharedMaterial = additiveMaterial;
        coreSr.sortingLayerID = sr.sortingLayerID;
        coreSr.sortingOrder = sr.sortingOrder + 2;

        return orb;
    }

    // オーブの公転移動およびワールド座標ベースでの残像発生
    private void UpdateOrb(GameObject orb, SpriteRenderer orbSr, float rad, ref Vector3 lastPos)
    {
        if (orb == null || orbSr == null) return;

        float y = Mathf.Sin(rad) * orbitRadiusY;
        float zDepth = Mathf.Cos(rad);
        float x = zDepth * orbitRadiusX - 0.12f;

        orb.transform.localPosition = new Vector3(x, y, 0f);

        float sizeFactor = (zDepth > 0) ? Mathf.Lerp(1.0f, 1.25f, zDepth) : Mathf.Lerp(1.0f, 0.72f, -zDepth);
        orb.transform.localScale = new Vector3(0.32f * sizeFactor, 0.24f * sizeFactor, 1f);
        orbSr.sortingOrder = (zDepth > 0) ? (sr.sortingOrder + 3) : (sr.sortingOrder - 1);

        // 追従オーブ自身のワールドスケールを計算して途切れない残像を放出
        Vector3 worldScale = new Vector3(
            transform.lossyScale.x * orb.transform.localScale.x,
            transform.lossyScale.y * orb.transform.localScale.y,
            1f
        );

        Material orbGhostMat = (additiveMaterial != null) ? additiveMaterial : sr.sharedMaterial;
        BulletGhost.EmitInterpolatedTrail(
            lastPos,
            orb.transform.position,
            orb.transform.rotation,
            worldScale,
            orbSr.sprite,
            orbSr.color,
            orbGhostMat,
            orbSr.sortingLayerID,
            sr.sortingOrder,
            duration: 0.09f,
            stepDistance: 0.05f,
            startAlpha: 0.08f,
            endScaleRatio: 0.2f
        );

        lastPos = orb.transform.position;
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

    // Lv3着弾時の追従オーブ切り離し破棄および渦巻き4方向拡散
    private void ExplodeAndSpread()
    {
        if (hasExploded) return;
        hasExploded = true;

        if (orb1 != null)
        {
            orb1.transform.SetParent(null);
            Destroy(orb1);
        }
        if (orb2 != null)
        {
            orb2.transform.SetParent(null);
            Destroy(orb2);
        }

        Vector3 centerOrigin = transform.position;
        float[] spreadAngles = new float[] { 45f, 135f, 225f, 315f };

        foreach (float ang in spreadAngles)
        {
            float rad = ang * Mathf.Deg2Rad;
            Vector3 startPos = centerOrigin + new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f) * 0.2f;

            GameObject spreadObj = Instantiate(gameObject, startPos, Quaternion.identity);
            var spreadBullet = spreadObj.GetComponent<ChargeBullet>();
            if (spreadBullet != null)
            {
                spreadBullet.LaunchAsSpreadBullet(centerOrigin, ang);
            }
        }

        Destroy(gameObject);
    }
}