using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム内に存在するすべての投射物（味方弾・敵弾・重火器）の基底クラス。
/// 
/// 主な担当機能：
/// 1. Rigidbody2D（Kinematic/Continuous）およびCollider2Dの自動初期化
/// 2. 毎フレームのCircleCast先読み走査によるトンネル効果（壁すり抜け）の完全防止
/// 3. 壁密着生成時（ゼロ距離撃ち）の即時着弾・消滅検知
/// 4. メインカメラの描画範囲外に出た瞬間の自動破棄（軽量化）
/// 5. 寿命管理および子クラス用フック（壁貫通・着弾・敵命中・破裂イベント）の提供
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

    // 子クラスが上書き可能な設定フラグ・プロパティ
    protected virtual bool CanPierceWall => false;
    protected virtual bool CanPierceEnemy => false;
    protected virtual float HitStopDuration => 0.05f;

    // コンポーネント参照の取得と物理初期設定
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

    // 基本発射処理（壁密着撃ちの即消滅 ＆ 壁ずり時のセーフティ起動）
    public virtual void Launch(Vector2 direction)
    {
        moveDirection = direction.normalized;

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // 壁貫通弾でなければ壁チェック
        if (!CanPierceWall)
        {
            var player = FindFirstObjectByType<PlayerController>();
            var mover = player != null ? player.GetComponent<PlayerMover>() : null;
            bool isWallSliding = mover != null && mover.IsWallSliding;

            // 壁ずり中の発射なら、背中の壁で即死しないよう0.12秒のセーフティを起動！
            if (isWallSliding)
            {
                groundIgnoreTimer = 0.12f;
            }
            else
            {
                // 通常時の前方の壁密着撃ちなら、壁表面で即着弾消滅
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

    // 毎フレームの移動および全自動監視
    protected virtual void Update()
    {
        // 画面外自動消滅
        if (IsOutOfScreen())
        {
            OnOutOfScreen();
            return;
        }

        // 寿命タイマー管理
        lifeTimer += Time.deltaTime;
        if (lifeTimer >= lifeTime)
        {
            OnLifeTimeExpired();
            return;
        }

        // 壁ずり発射セーフティタイマーの減算
        if (groundIgnoreTimer > 0f)
        {
            groundIgnoreTimer -= Time.deltaTime;
        }

        float moveDist = speed * Time.deltaTime;

        // 壁貫通弾でなく、かつセーフティ時間外なら先読み走査で壁抜けを完全防止
        if (!CanPierceWall && groundIgnoreTimer <= 0f)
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

    // 子クラス用の追加Updateフック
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

    // 壁接触時のフック（デフォルトは消滅）
    protected virtual void OnHitWall(RaycastHit2D hit)
    {
        Destroy(gameObject);
    }

    // 寿命切れ時のフック（デフォルトは消滅）
    protected virtual void OnLifeTimeExpired()
    {
        Destroy(gameObject);
    }

    // 画面外到達時のフック（デフォルトは消滅）
    protected virtual void OnOutOfScreen()
    {
        Destroy(gameObject);
    }

    // 敵命中時のフック
    protected virtual void OnHitEnemy(Collider2D enemyCol)
    {
        var enemy = enemyCol.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, HitStopDuration);
            if (!CanPierceEnemy) Destroy(gameObject);
            return;
        }

        var boss = enemyCol.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, HitStopDuration);
            if (!CanPierceEnemy) Destroy(gameObject);
        }
    }

    // 衝突イベント（セーフティ時間中は背中の壁による即死をブロック）
    protected virtual void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<DummyEnemy>() != null || other.GetComponent<SimpleBoss>() != null)
        {
            OnHitEnemy(other);
            return;
        }

        // セーフティ時間（0.12秒）が切れている時のみ壁で消滅
        if (!CanPierceWall && groundIgnoreTimer <= 0f && other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            OnHitWall(default);
        }
    }
}