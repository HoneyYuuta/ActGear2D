using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのサブ武器「水鉄砲バスター弾」クラス。
/// 
/// 主な担当機能：
/// 1. 黒枠のない発光グラデーションスプライトの自動生成と二重発光コア制御
/// 2. Lv0（控えめな豆弾）〜Lv3までの段階的な光弾サイズと滑らかな軌道残像演出
/// 3. Lv3専用：細長光弾2本の螺旋追従 ➔ 着弾時の斜め4方向拡散
/// =========================================================================================
/// </summary>
public class ChargeBullet : ProjectileBase
{
    [Header("Lv3つよチャージ設定")]
    [SerializeField] private int mainDamage = 5;
    [SerializeField] private int spreadDamage = 2;
    [SerializeField] private float spreadSpeed = 22f;
    [SerializeField] private float spreadLifeTime = 0.35f;

    [Header("各レベルの見た目スケール（直径1ユニット基準）")]
    [SerializeField] private Vector2 lv0Scale = new Vector2(0.20f, 0.11f);
    [SerializeField] private Vector2 lv1Scale = new Vector2(0.52f, 0.21f);
    [SerializeField] private Vector2 lv2Scale = new Vector2(0.95f, 0.50f);
    [SerializeField] private Vector2 lv3Scale = new Vector2(1.05f, 0.56f);
    [SerializeField] private Vector2 spreadScale = new Vector2(0.38f, 0.17f);

    [Header("光弾・軌道パーツ")]
    [Tooltip("中心で白く光るコアのSpriteRenderer")]
    [SerializeField] private SpriteRenderer coreRenderer;
    [Tooltip("軌道残像用のTrailRenderer")]
    [SerializeField] private TrailRenderer trailRenderer;

    [Header("Lv3追従オーブ設定")]
    [SerializeField] private float orbitRadiusY = 0.60f;
    [SerializeField] private float orbitRadiusX = 0.16f;
    [SerializeField] private float orbitSpeed = 760f;



    private static Sprite cachedGlowSprite;

    private int chargeLevel = 0;
    private float baseTrailWidth = 0f;

    private GameObject orb1;
    private GameObject orb2;
    private SpriteRenderer orbSr1;
    private SpriteRenderer orbSr2;
    private float orbitAngle = 0f;

    // フルチャージ（Lv2）のみ壁を貫通
    protected override bool CanPierceWall => (chargeLevel == 2);
    // セミ（Lv1）とフル（Lv2）は敵を貫通
    protected override bool CanPierceEnemy => (chargeLevel == 1 || chargeLevel == 2);
    // Lv2・Lv3は盾破壊、Lv0・Lv1・拡散弾は通常（正面の盾に弾かれる）
    protected override AttackProperty BulletAttackProperty => (chargeLevel >= 2) ? AttackProperty.GuardBreak : AttackProperty.Normal;

    protected override float HitStopDuration => (chargeLevel >= 2) ? 0.05f : 0f;

    // パーツ参照取得と黒枠なし発光スプライト適用
    protected override void Awake()
    {
        base.Awake();

        if (trailRenderer == null) trailRenderer = GetComponent<TrailRenderer>();

        if (coreRenderer == null)
        {
            Transform coreTr = transform.Find("CoreVisual");
            if (coreTr != null) coreRenderer = coreTr.GetComponent<SpriteRenderer>();
        }

        Sprite glowSprite = GetGlowSprite();
        if (sr != null) sr.sprite = glowSprite;
        if (coreRenderer != null)
        {
            coreRenderer.sprite = glowSprite;
        }
    }

    // 黒縁のない輪郭クッキリ・外縁発光グラデーションスプライトを生成・共有
    private static Sprite GetGlowSprite()
    {
        if (cachedGlowSprite != null) return cachedGlowSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - center) / center;
                float dy = (y - center) / center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1.0f, dist));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();

        cachedGlowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        return cachedGlowSprite;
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
                bulletColor = new Color(0.15f, 0.65f, 1f);
                break;

            case 3:
                damage = mainDamage;
                bulletRadius = 0.36f;
                targetScale = lv3Scale;
                bulletColor = new Color(1f, 0.15f, 0.15f);
                break;
        }

        transform.localScale = new Vector3(targetScale.x, targetScale.y, 1f);
        SyncColliderSize(targetScale);
        if (sr != null) sr.color = bulletColor;

        base.Launch(direction);
        ApplyChargeVisuals(chargeLevel, bulletColor, targetScale);

        if (chargeLevel == 3)
        {
            CreateOrbitingOrbs();
        }
    }

    // 拡散光弾としての発射初期化
    public void LaunchAsSpreadBullet(Vector2 direction)
    {
        chargeLevel = -1;
        damage = spreadDamage;
        speed = spreadSpeed;
        lifeTime = spreadLifeTime;
        bulletRadius = 0.12f;

        Color spreadColor = new Color(1f, 0.78f, 0.1f);
        transform.localScale = new Vector3(spreadScale.x, spreadScale.y, 1f);
        SyncColliderSize(spreadScale);
        if (sr != null) sr.color = spreadColor;

        base.Launch(direction);
        ApplyChargeVisuals(chargeLevel, spreadColor, spreadScale);
    }

    // 見た目スケール拡大による当たり判定の肥大化を防ぎ、本来の半径へ正規化
    private void SyncColliderSize(Vector2 scale)
    {
        if (col == null) return;

        if (col is CircleCollider2D circleCol)
        {
            float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            if (maxScale > 0.001f)
            {
                circleCol.radius = bulletRadius / maxScale;
            }
        }
        else if (col is BoxCollider2D boxCol)
        {
            float sx = Mathf.Abs(scale.x);
            float sy = Mathf.Abs(scale.y);
            if (sx > 0.001f && sy > 0.001f)
            {
                boxCol.size = new Vector2((bulletRadius * 2f) / sx, (bulletRadius * 2f) / sy);
            }
        }
    }

    // チャージ段階に応じた二重発光コアと滑らかな軌道残像を設定
    private void ApplyChargeVisuals(int level, Color bulletColor, Vector2 currentScale)
    {
        if (coreRenderer != null)
        {
            coreRenderer.enabled = true;
            // 豆バスターは白コアの主張を抑え、チャージ弾は芯を強く発光させる
            if (level == 0)
            {
                coreRenderer.transform.localScale = new Vector3(0.45f, 0.45f, 1f);
                coreRenderer.color = new Color(1f, 1f, 0.85f, 0.7f);
            }
            else
            {
                coreRenderer.transform.localScale = new Vector3(0.65f, 0.58f, 1f);
                coreRenderer.color = Color.white;
            }
        }

        // 軌道残像（Lv0は無し、Lv1〜Lv3は段階的に太く長くなる滑らかな尾）
        if (trailRenderer != null)
        {
            trailRenderer.Clear();

            if (level == 0)
            {
                trailRenderer.emitting = false;
                trailRenderer.enabled = false;
                baseTrailWidth = 0f;
            }
            else
            {
                trailRenderer.enabled = true;
                trailRenderer.emitting = true;
                trailRenderer.numCapVertices = 6;
                if (sr != null)
                {
                    trailRenderer.sortingLayerID = sr.sortingLayerID;
                    trailRenderer.sortingOrder = sr.sortingOrder - 1;
                }

                float trailTime = level switch
                {
                    1 => 0.07f,
                    2 => 0.105f,
                    3 => 0.125f,
                    _ => 0.055f
                };
                float widthRatio = level switch
                {
                    1 => 0.65f,
                    2 => 0.68f,
                    3 => 0.72f,
                    _ => 0.65f
                };
                baseTrailWidth = currentScale.y * widthRatio;

                trailRenderer.time = trailTime;
                trailRenderer.widthMultiplier = baseTrailWidth;
                trailRenderer.widthCurve = new AnimationCurve(
                    new Keyframe(0f, 0.85f),
                    new Keyframe(0.25f, 1.0f),
                    new Keyframe(0.7f, 0.35f),
                    new Keyframe(1f, 0f)
                );

                Gradient grad = new Gradient();
                grad.SetKeys(
                    new GradientColorKey[]
                    {
                        new GradientColorKey(Color.Lerp(bulletColor, Color.white, 0.4f), 0f),
                        new GradientColorKey(bulletColor, 0.35f),
                        new GradientColorKey(bulletColor, 1f)
                    },
                    new GradientAlphaKey[]
                    {
                        new GradientAlphaKey(0.75f, 0f),
                        new GradientAlphaKey(0.4f, 0.5f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                trailRenderer.colorGradient = grad;
            }
        }
    }

    // 毎フレームの螺旋公転およびエネルギー尾の微細な揺らぎ更新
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

        if (trailRenderer != null && trailRenderer.enabled && baseTrailWidth > 0f)
        {
            float flicker = 1f + Mathf.Sin(Time.time * 50f) * 0.08f;
            trailRenderer.widthMultiplier = baseTrailWidth * flicker;
        }
    }

    // 盾に弾かれた際は軌道残像を止めて跳弾する
    protected override void Deflect()
    {
        if (trailRenderer != null) trailRenderer.emitting = false;
        base.Deflect();
    }

    // Lv3専用：細長光弾＋白コア＋黄色トレイル付きの螺旋追従オーブ2本を生成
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
        orb.transform.localRotation = Quaternion.identity;
        orb.transform.localScale = new Vector3(0.32f, 0.24f, 1f);

        orbSr = orb.AddComponent<SpriteRenderer>();
        orbSr.sprite = GetGlowSprite();
        orbSr.color = new Color(1f, 0.85f, 0.1f, 0.95f);
        orbSr.sortingLayerID = sr.sortingLayerID;
        orbSr.sortingOrder = sr.sortingOrder + 1;

        GameObject orbCore = new GameObject("OrbCore");
        orbCore.transform.SetParent(orb.transform);
        orbCore.transform.localPosition = Vector3.zero;
        orbCore.transform.localRotation = Quaternion.identity;
        orbCore.transform.localScale = new Vector3(0.65f, 0.65f, 1f);
        var coreSr = orbCore.AddComponent<SpriteRenderer>();
        coreSr.sprite = GetGlowSprite();
        coreSr.color = Color.white;
        coreSr.sortingLayerID = sr.sortingLayerID;
        coreSr.sortingOrder = sr.sortingOrder + 2;

        var orbTrail = orb.AddComponent<TrailRenderer>();
        if (trailRenderer != null && trailRenderer.sharedMaterial != null)
        {
            orbTrail.sharedMaterial = trailRenderer.sharedMaterial;
        }
        else if (sr.sharedMaterial != null)
        {
            orbTrail.sharedMaterial = sr.sharedMaterial;
        }
        orbTrail.sortingLayerID = sr.sortingLayerID;
        orbTrail.sortingOrder = sr.sortingOrder;
        orbTrail.numCapVertices = 6;
        orbTrail.time = 0.10f;
        orbTrail.widthMultiplier = transform.localScale.y * 0.16f;
        orbTrail.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.8f),
            new Keyframe(0.3f, 1f),
            new Keyframe(1f, 0f)
        );

        Gradient orbGrad = new Gradient();
        orbGrad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.5f), 0f),
                new GradientColorKey(new Color(1f, 0.7f, 0.05f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.85f, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        orbTrail.colorGradient = orbGrad;

        return orb;
    }

    private void UpdateOrb(GameObject orb, SpriteRenderer orbSr, float rad)
    {
        if (orb == null || orbSr == null) return;

        float y = Mathf.Sin(rad) * orbitRadiusY;
        float zDepth = Mathf.Cos(rad);
        float x = zDepth * orbitRadiusX - 0.12f;

        orb.transform.localPosition = new Vector3(x, y, 0f);

        float sizeFactor = (zDepth > 0) ? Mathf.Lerp(1.0f, 1.25f, zDepth) : Mathf.Lerp(1.0f, 0.72f, -zDepth);
        orb.transform.localScale = new Vector3(0.32f * sizeFactor, 0.24f * sizeFactor, 1f);
        orbSr.sortingOrder = (zDepth > 0) ? (sr.sortingOrder + 3) : (sr.sortingOrder - 1);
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

    // Lv3着弾時の追従オーブ切り離し破棄および斜め4方向拡散
    private void ExplodeAndSpread()
    {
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