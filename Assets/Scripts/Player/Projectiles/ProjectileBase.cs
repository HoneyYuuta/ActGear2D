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

    protected Vector2 moveDirection = Vector2.right;
    protected Rigidbody2D rb;
    protected Collider2D col;
    protected SpriteRenderer sr;
    protected float lifeTimer = 0f;
    protected float groundIgnoreTimer = 0f;
    // 敵貫通弾が同じ敵に多段ヒットしないための記録リスト
    protected readonly System.Collections.Generic.HashSet<EnemyBase> hitEnemies = new System.Collections.Generic.HashSet<EnemyBase>(); public bool IsDeflected { get; protected set; } = false;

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

        transform.position += (Vector3)(moveDirection * moveDist);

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

    // 壁着弾エフェクトを生成して弾を破棄
    protected virtual void OnHitWall(RaycastHit2D hit)
    {
        if (EffectManager.Instance != null)
        {
            Vector2 wallPos = (hit.collider != null) ? hit.point : (Vector2)transform.position;
            EffectManager.Instance.Play(EffectType.WallHit, wallPos, 1f);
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
}