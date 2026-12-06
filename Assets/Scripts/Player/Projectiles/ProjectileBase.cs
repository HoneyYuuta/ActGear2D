using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム内に存在するすべての投射物（味方弾・敵弾・重火器）の基底クラス。
/// 
/// 主な担当機能：
/// 1. 壁抜け完全防止（CircleCast先読み走査 ＆ 壁密着生成時チェック ＆ 壁ずりセーフティ）
/// 2. 画面外自動消滅および寿命管理
/// 3. ロックマン風「カキン！」斜め上跳弾演出（Deflect）および画面内弾数カウント除外
/// 4. 攻撃属性（AttackProperty）と弾の飛来方向座標の自動伝達
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public abstract class ProjectileBase : MonoBehaviour
{
    [Header("基本投射物設定")]
    [SerializeField] protected float speed = 20f;
    [SerializeField] protected int damage = 1;
    [SerializeField] protected float lifeTime = 2.0f;
    [SerializeField] protected float bulletRadius = 0.15f;
    [SerializeField] protected LayerMask groundLayer;
    [SerializeField] protected float outOfScreenMargin = 2.5f;

    [Tooltip("加算合成（Additive）用の発光マテリアル（未設定時は通常マテリアル）")]
    [SerializeField] protected Material additiveMaterial;

    protected Vector2 moveDirection = Vector2.right;
    protected Rigidbody2D rb;
    protected Collider2D col;
    protected SpriteRenderer sr;
    protected float lifeTimer = 0f;
    protected float groundIgnoreTimer = 0f;
    // 敵貫通弾が同じ敵に多段ヒットしないための記録リスト
    protected readonly System.Collections.Generic.HashSet<EnemyBase> hitEnemies = new System.Collections.Generic.HashSet<EnemyBase>(); public bool IsDeflected { get; protected set; } = false;

    private static Sprite cachedGlowSprite;
    protected TrailRenderer cachedTrail;
    protected SpriteRenderer coreVisualSr;

    private bool useContinuousGhostTrail = false;
    private float ghostDuration = 0.1f;
    private float ghostStepDistance = 0.06f;
    private float ghostStartAlpha = 0.3f;
    private float ghostEndScaleRatio = 0.2f;
    private Vector3 lastGhostPos;

    protected virtual bool CanPierceWall => false;
    protected virtual bool CanPierceEnemy => false;
    protected virtual float HitStopDuration => 0f;
    protected virtual bool IgnoreEnemyInvincible => false;
    protected virtual AttackProperty BulletAttackProperty => AttackProperty.Normal;
    protected virtual EffectType HitEffectType => EffectType.BulletHit;
    protected virtual bool UseBulletColorForEffect => true;

    // コンポーネント初期化
    protected virtual void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        sr = GetComponent<SpriteRenderer>();

        if (groundLayer == 0)
        {
            groundLayer = LayerMask.GetMask("Ground");
        }
    }

    // 基本発射処理
    public virtual void Launch(Vector2 direction)
    {
        moveDirection = direction.normalized;

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        if (!CanPierceWall)
        {
            var player = FindAnyObjectByType<PlayerController>();
            var mover = player != null ? player.GetComponent<PlayerMover>() : null;
            bool isWallSliding = mover != null && mover.IsWallSliding;

            if (isWallSliding)
            {
                groundIgnoreTimer = 0.12f;
            }
            else
            {
                int groundMask = LayerMask.GetMask("Ground");
                Vector3 checkStart = player != null ? player.transform.position : (transform.position - (Vector3)(moveDirection * 0.3f));
                Vector2 toBullet = (Vector2)transform.position - (Vector2)checkStart;
                float dist = toBullet.magnitude;

                if (dist > 0.01f)
                {
                    RaycastHit2D hit = Physics2D.Raycast(checkStart, toBullet.normalized, dist, groundMask);
                    if (hit.collider != null)
                    {
                        transform.position = hit.point;
                        OnHitWall(hit);
                        return;
                    }
                }
            }
        }
    }

    // 毎フレームの移動および壁・画面外チェック
    protected virtual void Update()
    {
        if (IsOutOfScreen())
        {
            OnOutOfScreen();
            return;
        }

        lifeTimer += Time.deltaTime;
        if (lifeTimer >= lifeTime)
        {
            OnLifeTimeExpired();
            return;
        }

        if (groundIgnoreTimer > 0f)
        {
            groundIgnoreTimer -= Time.deltaTime;
        }

        float moveDist = speed * Time.deltaTime;

        // 跳弾中および壁貫通弾でなく、セーフティ時間外なら壁先読み走査を実行
        if (!IsDeflected && !CanPierceWall && groundIgnoreTimer <= 0f)
        {
            RaycastHit2D hit = Physics2D.CircleCast(transform.position, bulletRadius, moveDirection, moveDist, groundLayer);
            if (hit.collider != null)
            {
                transform.position = hit.centroid;
                OnHitWall(hit);
                return;
            }
        }

        Vector3 prevPos = transform.position;
        transform.position += (Vector3)(moveDirection * moveDist);

        if (useContinuousGhostTrail && !IsDeflected && sr != null)
        {
            Material ghostMat = (additiveMaterial != null) ? additiveMaterial : sr.sharedMaterial;
            BulletGhost.EmitInterpolatedTrail(
                lastGhostPos,
                transform.position,
                transform.rotation,
                transform.localScale,
                sr.sprite,
                sr.color,
                ghostMat,
                sr.sortingLayerID,
                sr.sortingOrder - 1,
                ghostDuration,
                ghostStepDistance,
                ghostStartAlpha,
                ghostEndScaleRatio
            );
            lastGhostPos = transform.position;
        }

        OnUpdate();
    }

    protected virtual void OnUpdate() { }

    // 画面外判定
    protected virtual bool IsOutOfScreen()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 camPos = cam.transform.position;
        float h = cam.orthographicSize;
        float w = h * cam.aspect;

        return (Mathf.Abs(transform.position.x - camPos.x) > w + outOfScreenMargin) ||
               (Mathf.Abs(transform.position.y - camPos.y) > h + outOfScreenMargin);
    }

    // 壁着弾エフェクト・SEを生成して弾を破棄
    protected virtual void OnHitWall(RaycastHit2D hit)
    {
        if (EffectManager.Instance != null)
        {
            Vector2 wallPos = (hit.collider != null) ? hit.point : (Vector2)transform.position;
            EffectManager.Instance.Play(EffectType.WallHit, wallPos, 1f);
        }
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.WallHit);
        }
        Destroy(gameObject);
    }
    protected virtual void OnLifeTimeExpired() => Destroy(gameObject);
    protected virtual void OnOutOfScreen() => Destroy(gameObject);

    // 敵命中処理（貫通弾の同一個体多段ヒット防止 ＆ 盾弾かれ時の跳弾）
    protected virtual void OnHitEnemy(Collider2D enemyCol)
    {
        var enemy = enemyCol.GetComponent<EnemyBase>();
        if (enemy == null) return;

        // 既にこの弾がヒット済みの敵ならスキップ（貫通時の多段ヒット・盾破壊後の追い打ち防止）
        if (hitEnemies.Contains(enemy)) return;
        hitEnemies.Add(enemy);

        Vector2 hitSource = (Vector2)transform.position - moveDirection * 0.5f;
        float bulletAngle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        Color? effectColor = (UseBulletColorForEffect && sr != null) ? sr.color : (Color?)null;
        DamageResult result = enemy.TakeDamage(damage, HitStopDuration, IgnoreEnemyInvincible, -1f, hitSource, BulletAttackProperty, transform.position, HitEffectType, bulletAngle, effectColor); if (result == DamageResult.Blocked)
        {
            Deflect();
            return;
        }

        if (!CanPierceEnemy) Destroy(gameObject);
    }

    // 盾に防がれた時のロックマン風「カキン！」斜め上跳弾演出
    protected virtual void Deflect()
    {
        IsDeflected = true;
        useContinuousGhostTrail = false;
        if (col != null) col.enabled = false;

        float reverseX = (moveDirection.x != 0) ? -Mathf.Sign(moveDirection.x) : -1f;
        moveDirection = new Vector2(reverseX * 0.7f, 0.85f).normalized;
        speed = Mathf.Max(speed, 16f);

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        lifeTimer = 0f;
        lifeTime = 0.22f;
    }

    // 衝突イベント
    protected virtual void OnTriggerEnter2D(Collider2D other)
    {
        if (IsDeflected) return;

        if (other.GetComponent<EnemyBase>() != null)
        {
            OnHitEnemy(other);
            return;
        }

        if (!CanPierceWall && groundIgnoreTimer <= 0f && other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            OnHitWall(default);
        }
    }

    // 黒縁のない輪郭クッキリ・外縁発光グラデーションスプライトを生成・共有
    protected static Sprite GetGlowSprite()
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

    // 見た目スケール拡大による当たり判定の肥大化を防ぎ、本来のbulletRadius基準へ正規化
    protected void SyncColliderSize(Vector2 scale)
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

    // 二重発光コアとトレイル（または残像なし）を自動セットアップ
    protected void ApplyGlowVisuals(Color outerColor, Color coreColor, Vector2 coreScaleRatio, bool enableTrail, float trailTime = 0.06f, float trailWidth = 0.15f)
    {
        Sprite glow = GetGlowSprite();

        if (sr != null)
        {
            sr.sprite = glow;
            sr.color = outerColor;
            if (additiveMaterial != null) sr.sharedMaterial = additiveMaterial;
        }

        // 中心コアが未配置なら自動生成し、既存があれば再利用
        if (coreVisualSr == null)
        {
            Transform coreTr = transform.Find("CoreVisual");
            if (coreTr == null)
            {
                GameObject coreObj = new GameObject("CoreVisual");
                coreObj.transform.SetParent(transform);
                coreObj.transform.localPosition = Vector3.zero;
                coreObj.transform.localRotation = Quaternion.identity;
                coreTr = coreObj.transform;
            }
            coreVisualSr = coreTr.GetComponent<SpriteRenderer>();
            if (coreVisualSr == null) coreVisualSr = coreTr.gameObject.AddComponent<SpriteRenderer>();
        }

        coreVisualSr.enabled = true;
        coreVisualSr.sprite = glow;
        coreVisualSr.color = coreColor;
        coreVisualSr.transform.localScale = new Vector3(coreScaleRatio.x, coreScaleRatio.y, 1f);
        if (additiveMaterial != null) coreVisualSr.sharedMaterial = additiveMaterial;
        if (sr != null)
        {
            coreVisualSr.sortingLayerID = sr.sortingLayerID;
            coreVisualSr.sortingOrder = sr.sortingOrder + 1;
        }

        // トレイル設定（無効時は確実に停止）
        if (cachedTrail == null) cachedTrail = GetComponent<TrailRenderer>();
        if (!enableTrail)
        {
            if (cachedTrail != null)
            {
                cachedTrail.Clear();
                cachedTrail.emitting = false;
                cachedTrail.enabled = false;
            }
            return;
        }

        if (cachedTrail == null)
        {
            cachedTrail = gameObject.AddComponent<TrailRenderer>();
        }

        if (additiveMaterial != null)
        {
            cachedTrail.sharedMaterial = additiveMaterial;
        }
        else if (cachedTrail.sharedMaterial == null && sr != null && sr.sharedMaterial != null)
        {
            cachedTrail.sharedMaterial = sr.sharedMaterial;
        }

        cachedTrail.Clear();
        cachedTrail.enabled = true;
        cachedTrail.emitting = true;
        cachedTrail.numCapVertices = 6;
        if (sr != null)
        {
            cachedTrail.sortingLayerID = sr.sortingLayerID;
            cachedTrail.sortingOrder = sr.sortingOrder - 1;
        }

        cachedTrail.time = trailTime;
        cachedTrail.widthMultiplier = trailWidth;
        cachedTrail.widthCurve = new AnimationCurve(
            new Keyframe(0f, 0.88f),
            new Keyframe(0.35f, 0.42f),
            new Keyframe(1f, 0f)
        );

        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.Lerp(outerColor, Color.white, 0.4f), 0f),
                new GradientColorKey(outerColor, 0.35f),
                new GradientColorKey(outerColor, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.75f, 0f),
                new GradientAlphaKey(0.38f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        cachedTrail.colorGradient = grad;
    }

    // 途切れないスプライト残像のパラメータを設定して開始位置を記録
    protected void InitContinuousTrail(float duration, float stepDistance = 0.06f, float startAlpha = 0.3f, float endScaleRatio = 0.2f)
    {
        useContinuousGhostTrail = (duration > 0f);
        ghostDuration = duration;
        ghostStepDistance = stepDistance;
        ghostStartAlpha = startAlpha;
        ghostEndScaleRatio = endScaleRatio;
        lastGhostPos = transform.position;
    }
}