using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 足場を左右にパトロール巡回する基本の地上歩行敵クラス。
/// EnemyBaseを継承し、壁・崖検知による自動反転および重力物理での吹き飛びに対応。
/// 
/// 主な担当機能：
/// 1. 起動範囲（activationRange）内にプレイヤーがいる時のみ巡回歩行を実行
/// 2. 前方の壁および足元の崖（床の途切れ）をRaycastで自動検知して反転折り返し
/// 3. 接地時のみ歩行速度を適用（吹き飛ばされ中や落下中は物理挙動を妨げない）
/// 4. Sceneビュー上への起動範囲・センサー線のギズモ可視化
/// =========================================================================================
/// </summary>
public class PatrolEnemy : EnemyBase
{
    [Header("パトロール歩行設定")]
    [SerializeField] private float moveSpeed = 3.0f;
    [SerializeField] private float activationRange = 16.0f;
    [SerializeField] private bool startFacingRight = true;

    [Header("壁・崖センサー設定")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float wallCheckDistance = 0.2f;
    [SerializeField] private float ledgeCheckDepth = 0.6f;

    private int moveDir = 1;
    private float flipCooldown = 0f;
    private Transform playerTransform;

    // 物理制約と向きおよびレイヤー初期化
    protected override void Awake()
    {
        base.Awake();
        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
        if (groundLayer == 0)
        {
            groundLayer = LayerMask.GetMask("Ground");
        }
        moveDir = startFacingRight ? 1 : -1;
        UpdateFacingVisual();
    }

    // プレイヤー参照の取得
    protected override void Start()
    {
        base.Start();
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null) playerTransform = player.transform;
    }

    // タイマー更新とセンサー反転チェック
    protected override void Update()
    {
        base.Update();

        if (currentHp <= 0) return;
        if (flipCooldown > 0f) flipCooldown -= Time.deltaTime;

        if (!IsPlayerInActivationRange()) return;

        // 接地している時のみ壁・崖を検知して反転
        if (IsGrounded() && flipCooldown <= 0f)
        {
            if (IsHittingWall() || IsAtLedge())
            {
                Flip();
            }
        }
    }

    // 歩行速度の物理適用
    void FixedUpdate()
    {
        if (currentHp <= 0 || rb == null) return;

        if (!IsPlayerInActivationRange())
        {
            if (IsGrounded()) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            return;
        }

        // 接地していて吹き飛び中でない時のみ歩行速度を適用
        if (IsGrounded() && Mathf.Abs(rb.linearVelocity.x) <= moveSpeed + 1.5f)
        {
            rb.linearVelocity = new Vector2(moveDir * moveSpeed, rb.linearVelocity.y);
        }
    }

    // 起動範囲内にプレイヤーがいるか判定
    private bool IsPlayerInActivationRange()
    {
        if (playerTransform == null) return true;
        return Vector2.Distance(transform.position, playerTransform.position) <= activationRange;
    }

    // 足元の接地判定
    private bool IsGrounded()
    {
        if (col == null) return false;
        Bounds b = col.bounds;
        RaycastHit2D hit = Physics2D.BoxCast(b.center, new Vector2(b.size.x * 0.8f, 0.1f), 0f, Vector2.down, b.extents.y + 0.08f, groundLayer);
        return hit.collider != null;
    }

    // 前方の壁検知
    private bool IsHittingWall()
    {
        if (col == null) return false;
        Bounds b = col.bounds;
        Vector2 origin = new Vector2(b.center.x + moveDir * b.extents.x, b.center.y);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.right * moveDir, wallCheckDistance, groundLayer);
        return hit.collider != null;
    }

    // 前方足元の崖（床の途切れ）検知
    private bool IsAtLedge()
    {
        if (col == null) return false;
        Bounds b = col.bounds;
        Vector2 origin = new Vector2(b.center.x + moveDir * (b.extents.x + 0.1f), b.min.y + 0.1f);
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, ledgeCheckDepth, groundLayer);
        return hit.collider == null;
    }

    // 進行方向と見た目の反転
    private void Flip()
    {
        moveDir *= -1;
        flipCooldown = 0.2f;
        UpdateFacingVisual();
    }

    // スプライトの向き反映
    private void UpdateFacingVisual()
    {
        transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * moveDir, transform.localScale.y, 1f);
    }

    // Sceneビューでの起動範囲とセンサーの可視化
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, activationRange);
    }
}