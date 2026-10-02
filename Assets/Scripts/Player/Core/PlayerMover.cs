using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class PlayerMover : MonoBehaviour
{
    [Header("通常移動")]
    [SerializeField] private float moveSpeed = 8f;
    [SerializeField] private float jumpForce = 14f;

    [Header("ダッシュ設定")]
    [SerializeField] private float dashSpeed = 16f;
    [SerializeField] private float dashDuration = 0.35f;

    [Header("壁アクション設定")]
    [SerializeField] private float wallSlideSpeed = -3.5f;          // 壁ずり時の最大落下速度
    [SerializeField] private Vector2 normalWallKickForce = new Vector2(10f, 15f); // 通常壁蹴りの初速
    [SerializeField] private Vector2 dashWallKickForce = new Vector2(16f, 15f);   // ダッシュ壁蹴りの初速
    [SerializeField] private float wallKickLockTime = 0.15f;        // 蹴った直後の壁吸い付き防止タイマー
    [SerializeField] private float wallCheckDistance = 0.08f;

    [Header("接地判定 (BoxCast)")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float castDistance = 0.05f;
    [SerializeField][Range(0.1f, 1.0f)] private float boxWidthRatio = 0.9f;

    private Rigidbody2D rb;
    private Collider2D col;

    private float dashTimer;
    private float dashDirection;
    private float wallKickTimer;

    public bool IsGrounded { get; private set; }
    public bool IsDashing { get; private set; }
    public bool IsDashJumping { get; private set; }

    // 壁関連のプロパティ
    public int WallDirection { get; private set; }      // 左壁=-1, 右壁=1, 壁なし=0
    public bool IsWallSliding { get; private set; }     // 壁ずり落ち中か
    public bool CanWallJump => !IsGrounded && WallDirection != 0; // 壁蹴り可能な状態か
    public int FacingDirection => transform.localScale.x > 0 ? 1 : -1;

    public bool ShouldEmitTrail => IsDashing || (IsDashJumping && Mathf.Abs(rb.linearVelocity.x) > moveSpeed);

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
    }

    /// <summary>
    /// 接地と左右の壁判定（入力方向も考慮して壁ずりを判定）
    /// </summary>
    public void CheckCollisions(float inputDirection)
    {
        Bounds bounds = col.bounds;

        // 1. 接地チェック
        Vector2 groundBoxSize = new Vector2(bounds.size.x * boxWidthRatio, bounds.size.y);
        RaycastHit2D groundHit = Physics2D.BoxCast(bounds.center, groundBoxSize, 0f, Vector2.down, castDistance, groundLayer);

        bool wasGrounded = IsGrounded;
        IsGrounded = groundHit.collider != null;

        // 地面に着地したら、ダッシュジャンプ慣性をリセット
        if (!wasGrounded && IsGrounded)
        {
            IsDashJumping = false;
        }

        // 2. 左右の壁チェック（左右両方に短いBoxCastを飛ばす）
        Vector2 wallBoxSize = new Vector2(bounds.size.x, bounds.size.y * 0.8f);
        RaycastHit2D rightWallHit = Physics2D.BoxCast(bounds.center, wallBoxSize, 0f, Vector2.right, wallCheckDistance, groundLayer);
        RaycastHit2D leftWallHit = Physics2D.BoxCast(bounds.center, wallBoxSize, 0f, Vector2.left, wallCheckDistance, groundLayer);

        if (rightWallHit.collider != null)
        {
            WallDirection = 1;
        }
        else if (leftWallHit.collider != null)
        {
            WallDirection = -1;
        }
        else
        {
            WallDirection = 0;
        }

        // 左右どちらかの壁に触れたら、前回のダッシュジャンプ空中慣性は一旦切る
        if (WallDirection != 0)
        {
            IsDashJumping = false;
        }

        // 3. 壁ずり落ち判定：
        // 「空中で壁に触れていて、落下中で、かつ【壁の方向に移動キーを入力している時】」だけ発生！
        bool isPushingAgainstWall = (WallDirection != 0) && (Mathf.Sign(inputDirection) == WallDirection && inputDirection != 0);
        IsWallSliding = !IsGrounded && (WallDirection != 0) && isPushingAgainstWall && rb.linearVelocity.y < 0;
    }

    public void StartDash()
    {
        if (!IsGrounded || IsDashing) return;
        IsDashing = true;
        dashTimer = dashDuration;
        dashDirection = FacingDirection;
    }

    public void StopDash()
    {
        IsDashing = false;
    }

    public void TickMovement(float inputDirection, float deltaTime)
    {
        if (wallKickTimer > 0f)
        {
            wallKickTimer -= deltaTime;
        }

        // 1. 壁ずり落ち中（落下速度を制限）
        if (IsWallSliding)
        {
            if (rb.linearVelocity.y < wallSlideSpeed)
            {
                rb.linearVelocity = new Vector2(0f, wallSlideSpeed);
            }
            return;
        }

        // 2. 地上ダッシュ中
        if (IsDashing)
        {
            dashTimer -= deltaTime;
            rb.linearVelocity = new Vector2(dashDirection * dashSpeed, rb.linearVelocity.y);

            if (dashTimer <= 0f || !IsGrounded)
            {
                StopDash();
            }
            return;
        }

        // 3. ダッシュジャンプ中（ゼロ式空中制御）
        if (IsDashJumping)
        {
            if (inputDirection != 0 && wallKickTimer <= 0f)
            {
                rb.linearVelocity = new Vector2(inputDirection * dashSpeed, rb.linearVelocity.y);
                transform.localScale = new Vector3(Mathf.Sign(inputDirection), 1f, 1f);
            }
            else if (wallKickTimer <= 0f)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }
            return;
        }

        // 4. 通常移動
        if (wallKickTimer > 0f) return;

        rb.linearVelocity = new Vector2(inputDirection * moveSpeed, rb.linearVelocity.y);

        if (inputDirection != 0)
        {
            transform.localScale = new Vector3(Mathf.Sign(inputDirection), 1f, 1f);
        }
    }

    public void Jump()
    {
        if (IsDashing)
        {
            IsDashing = false;
            IsDashJumping = true; // ダッシュジャンプ慣性を付与
        }

        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
    }

    /// <summary>
    /// 壁蹴りジャンプ（通常 / ダッシュの切り替え対応）
    /// </summary>
    public void WallJump(bool isDashKick)
    {
        int kickDir = -WallDirection; // 壁と逆向き
        transform.localScale = new Vector3(kickDir, 1f, 1f);

        if (isDashKick)
        {
            // ★ダッシュ壁蹴り：高速で跳び、着地するまでダッシュジャンプ状態を維持！
            IsDashJumping = true;
            rb.linearVelocity = new Vector2(kickDir * dashWallKickForce.x, dashWallKickForce.y);
        }
        else
        {
            // 通常壁蹴り
            IsDashJumping = false;
            rb.linearVelocity = new Vector2(kickDir * normalWallKickForce.x, normalWallKickForce.y);
        }

        wallKickTimer = wallKickLockTime;
    }

    public void CutJump()
    {
        if (rb.linearVelocity.y > 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (col == null) col = GetComponent<Collider2D>();
        if (col == null) return;

        Bounds bounds = col.bounds;
        Vector2 boxSize = new Vector2(bounds.size.x * boxWidthRatio, bounds.size.y);
        Vector3 targetCenter = bounds.center + Vector3.down * castDistance;

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(targetCenter, boxSize);
    }
}