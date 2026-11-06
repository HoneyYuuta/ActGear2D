using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーの物理移動・接地判定・壁アクション・特殊機動物理を担当するモータークラス。
/// 
/// 主な担当機能：
/// 1. 通常移動、ジャンプ、ダッシュ、壁アクション
/// 2. 地上突進の超加速（最高速度26fまで加速）
/// 3. 空中8方向ブースト、空中真横ダッシュ
/// 4. ★後隙ダッシュキャンセル受付フラグ（CanDashCancel）：
///    振りの最中はfalse、振りが終わった純粋な後隙中だけtrueにしてダッシュキャンセルを可能にする！
/// =========================================================================================
/// </summary>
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

    [Header("アーマー×バランス：地上突進超加速設定")]
    [SerializeField] private float chargeDashStartSpeed = 12f;
    [SerializeField] private float chargeDashMaxSpeed = 26f;
    [SerializeField] private float chargeDashAccelRate = 14f;

    [Header("アーマー×バランス：空中ブースト設定")]
    [SerializeField] private float airBoostFreezeDuration = 0.07f;
    [SerializeField] private float airBoostDuration = 0.2f;
    [SerializeField] private float airBoostSpeed = 24f;

    [Header("ホバー設定")]
    [SerializeField] private float hoverMoveSpeed = 7f;

    [Header("壁アクション設定")]
    [SerializeField] private float wallSlideSpeed = -3.5f;
    [SerializeField] private Vector2 normalWallKickForce = new Vector2(10f, 15f);
    [SerializeField] private Vector2 dashWallKickForce = new Vector2(16f, 15f);
    [SerializeField] private float wallKickLockTime = 0.15f;
    [SerializeField] private float wallCheckDistance = 0.08f;

    [Header("接地判定 (BoxCast)")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private float castDistance = 0.05f;
    [SerializeField][Range(0.1f, 1.0f)] private float boxWidthRatio = 0.9f;

    private float currentJumpDelay = 0f;
    private float currentDashDelay = 0f;
    private float defaultGravityScale = 3f;

    private Rigidbody2D rb;
    private Collider2D col;
    private float wallKickTimer;
    private float recoveryTimer;
    private float knockbackTimer;
    private bool isShoryukenAscending = false;
    private float dashStepTimer = 0f;
    private float dashStepCurrentSpeed = 0f;

    public float CurrentChargeDashSpeed { get; set; }
    public float ChargeDashMaxSpeed => chargeDashMaxSpeed;

    public float MoveSpeed => moveSpeed;
    public float DashSpeed => dashSpeed;
    public float DashDuration => dashDuration;
    public float HoverMoveSpeed => hoverMoveSpeed;

    public float AirBoostFreezeDuration => airBoostFreezeDuration;
    public float AirBoostDuration => airBoostDuration;
    public float AirBoostSpeed => airBoostSpeed;

    public float CurrentVelocityY => rb.linearVelocity.y;
    public bool IsGrounded { get; private set; }
    public bool IsDashing { get; private set; }
    public int WallDirection { get; private set; }
    public bool IsWallSliding { get; private set; }
    public bool CanWallJump => !IsGrounded && WallDirection != 0;
    public bool IsWallKickLocked => wallKickTimer > 0f;
    public int FacingDirection => transform.localScale.x > 0 ? 1 : -1;
    public bool IsPreparingAction { get; private set; }
    public bool IsInRecovery => recoveryTimer > 0f || knockbackTimer > 0f || dashStepTimer > 0f;

    // ★純粋な後隙中（ダッシュキャンセル可能）かどうかのフラグ
    public bool CanDashCancel { get; private set; } = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        defaultGravityScale = rb.gravityScale;
    }

    public void ApplyGearStats(GearData gear)
    {
        moveSpeed = gear.moveSpeed;
        jumpForce = gear.jumpForce;
        dashSpeed = gear.dashSpeed;
        dashDuration = gear.dashDuration;
        defaultGravityScale = gear.gravityScale;
        rb.gravityScale = defaultGravityScale;

        currentJumpDelay = gear.jumpStartupDelay;
        currentDashDelay = gear.dashStartupDelay;
    }

    public void UpdateTimers(float deltaTime)
    {
        if (wallKickTimer > 0f) wallKickTimer -= deltaTime;
        if (recoveryTimer > 0f) recoveryTimer -= deltaTime;
        if (knockbackTimer > 0f) knockbackTimer -= deltaTime;

        if (dashStepTimer > 0f)
        {
            dashStepTimer -= deltaTime;
            rb.linearVelocity = new Vector2(FacingDirection * dashStepCurrentSpeed, rb.linearVelocity.y);
            if (dashStepTimer <= 0f) dashStepCurrentSpeed = 0f;
        }

        if (isShoryukenAscending && rb.linearVelocity.y <= 0f)
        {
            isShoryukenAscending = false;
        }
    }

    public void StartHoverPhysics()
    {
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
    }

    public void HoverMove(Vector2 direction)
    {
        rb.linearVelocity = direction.normalized * hoverMoveSpeed;
        if (direction.x != 0) FaceDirection(direction.x);
    }

    public void StopHoverPhysics()
    {
        rb.gravityScale = defaultGravityScale;
    }

    public void StartAirDashPhysics(float dir)
    {
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(dir * dashSpeed, 0f);
        FaceDirection(dir);
    }

    public void MaintainAirDash(float dir)
    {
        rb.linearVelocity = new Vector2(dir * dashSpeed, 0f);
    }

    public void ApplyBoostVelocity(Vector2 velocity)
    {
        rb.linearVelocity = velocity;
    }

    public void InitChargeDash()
    {
        CurrentChargeDashSpeed = chargeDashStartSpeed;
    }

    public void AccelerateChargeDash(float deltaTime, float dir)
    {
        CurrentChargeDashSpeed = Mathf.MoveTowards(CurrentChargeDashSpeed, chargeDashMaxSpeed, chargeDashAccelRate * deltaTime);
        rb.linearVelocity = new Vector2(dir * CurrentChargeDashSpeed, rb.linearVelocity.y);
    }

    public void ApplyRecovery(float duration)
    {
        recoveryTimer = duration;
        SetVelocityX(0f);
    }

    /// <summary>
    /// ★攻撃スクリプトから呼ばれ、後隙ダッシュキャンセルの可否を切り替える関数
    /// </summary>
    public void SetCanDashCancel(bool enable)
    {
        CanDashCancel = enable;
    }

    public void CancelRecovery()
    {
        recoveryTimer = 0f;
        knockbackTimer = 0f;
        dashStepTimer = 0f;
        CanDashCancel = false;
        isShoryukenAscending = false;
    }

    public void ApplyKnockback(Vector2 force, float duration = 0.2f)
    {
        knockbackTimer = duration;
        rb.linearVelocity = force;
    }

    public void DashStep(float stepSpeed, float duration)
    {
        dashStepCurrentSpeed = stepSpeed;
        dashStepTimer = duration;
        rb.linearVelocity = new Vector2(FacingDirection * stepSpeed, rb.linearVelocity.y);
    }

    public void LaunchShoryuken(float upwardForce, float forwardForce)
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        isShoryukenAscending = true;
        rb.linearVelocity = new Vector2(FacingDirection * forwardForce, upwardForce);
    }

    public void CutJump()
    {
        if (isShoryukenAscending) return;
        if (rb.linearVelocity.y > 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        }
    }

    public void CheckCollisions(float inputDirection)
    {
        Bounds bounds = col.bounds;

        Vector2 groundBoxSize = new Vector2(bounds.size.x * boxWidthRatio, bounds.size.y);
        RaycastHit2D groundHit = Physics2D.BoxCast(bounds.center, groundBoxSize, 0f, Vector2.down, castDistance, groundLayer);
        IsGrounded = groundHit.collider != null;

        Vector2 wallBoxSize = new Vector2(bounds.size.x, bounds.size.y * 0.8f);
        RaycastHit2D rightWallHit = Physics2D.BoxCast(bounds.center, wallBoxSize, 0f, Vector2.right, wallCheckDistance, groundLayer);
        RaycastHit2D leftWallHit = Physics2D.BoxCast(bounds.center, wallBoxSize, 0f, Vector2.left, wallCheckDistance, groundLayer);

        if (rightWallHit.collider != null) WallDirection = 1;
        else if (leftWallHit.collider != null) WallDirection = -1;
        else WallDirection = 0;

        bool isPushingWall = (WallDirection != 0) && (Mathf.Sign(inputDirection) == WallDirection && inputDirection != 0);
        IsWallSliding = !IsGrounded && (WallDirection != 0) && isPushingWall && rb.linearVelocity.y < 0;
    }

    public void Move(float direction)
    {
        if (IsPreparingAction || IsInRecovery) return;
        SetVelocityX(direction * moveSpeed);
        FaceDirection(direction);
    }

    public void SetVelocityX(float vx)
    {
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    public void ApplyWallSlide()
    {
        if (rb.linearVelocity.y < wallSlideSpeed)
        {
            rb.linearVelocity = new Vector2(0f, wallSlideSpeed);
        }
    }

    public void Jump(Action onJumpLaunched = null)
    {
        if (IsInRecovery) return;

        if (currentJumpDelay <= 0f)
        {
            ExecuteJumpPhysics();
            onJumpLaunched?.Invoke();
            return;
        }

        IsPreparingAction = true;
        SetVelocityX(0f);
        transform.DOKill(complete: true);

        transform.DOScale(new Vector3(1.25f * FacingDirection, 0.7f, 1f), currentJumpDelay)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                transform.localScale = new Vector3(FacingDirection, 1f, 1f);
                ExecuteJumpPhysics();
                IsPreparingAction = false;
                onJumpLaunched?.Invoke();
            });
    }

    private void ExecuteJumpPhysics()
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
    }

    public void PrepareDash(Action onDashLaunched)
    {
        if (IsInRecovery) return;

        if (currentDashDelay <= 0f)
        {
            onDashLaunched?.Invoke();
            return;
        }

        IsPreparingAction = true;
        SetVelocityX(0f);
        transform.DOKill(complete: true);

        transform.DOScale(new Vector3(1.3f * FacingDirection, 0.75f, 1f), currentDashDelay)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                transform.localScale = new Vector3(FacingDirection, 1f, 1f);
                IsPreparingAction = false;
                onDashLaunched?.Invoke();
            });
    }

    public void WallJump(bool isDashKick)
    {
        int kickDir = -WallDirection;
        FaceDirection(kickDir);

        Vector2 force = isDashKick ? dashWallKickForce : normalWallKickForce;
        rb.linearVelocity = new Vector2(kickDir * force.x, force.y);

        wallKickTimer = wallKickLockTime;
    }

    public void FaceDirection(float direction)
    {
        if (direction != 0 && !IsPreparingAction && !IsInRecovery)
        {
            transform.localScale = new Vector3(Mathf.Sign(direction), 1f, 1f);
        }
    }

    public void SetIsDashing(bool dashing)
    {
        IsDashing = dashing;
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