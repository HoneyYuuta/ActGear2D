using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーの物理移動・接地判定・壁アクション・突進物理を担当するモータークラス。
/// 
/// 主な担当機能：
/// 1. 左右移動、可変ジャンプ、地上ダッシュ、ダッシュジャンプ慣性維持
/// 2. 壁ずり落ち、壁蹴り、ダッシュ壁蹴り
/// 3. ★突進ステップ（DashStep）：指定時間中、確実に前方にダッシュ速度を維持する
/// 4. 昇竜拳（LaunchShoryuken）：上昇カットに邪魔されず自然な放物線で上空へ跳び上がる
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

    private Rigidbody2D rb;
    private Collider2D col;
    private float wallKickTimer;
    private float recoveryTimer;
    private float knockbackTimer;
    private bool isShoryukenAscending = false;

    // ★突進ステップの維持用変数
    private float dashStepTimer = 0f;
    private float dashStepCurrentSpeed = 0f;

    public float MoveSpeed => moveSpeed;
    public float DashSpeed => dashSpeed;
    public float DashDuration => dashDuration;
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

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
    }

    public void ApplyGearStats(GearData gear)
    {
        moveSpeed = gear.moveSpeed;
        jumpForce = gear.jumpForce;
        dashSpeed = gear.dashSpeed;
        dashDuration = gear.dashDuration;
        rb.gravityScale = gear.gravityScale;

        currentJumpDelay = gear.jumpStartupDelay;
        currentDashDelay = gear.dashStartupDelay;
    }

    public void UpdateTimers(float deltaTime)
    {
        if (wallKickTimer > 0f) wallKickTimer -= deltaTime;
        if (recoveryTimer > 0f) recoveryTimer -= deltaTime;
        if (knockbackTimer > 0f) knockbackTimer -= deltaTime;

        // ★突進タイマーの減算と、突進速度の維持！
        if (dashStepTimer > 0f)
        {
            dashStepTimer -= deltaTime;
            rb.linearVelocity = new Vector2(FacingDirection * dashStepCurrentSpeed, rb.linearVelocity.y);
            if (dashStepTimer <= 0f)
            {
                dashStepCurrentSpeed = 0f;
            }
        }

        if (isShoryukenAscending && rb.linearVelocity.y <= 0f)
        {
            isShoryukenAscending = false;
        }
    }

    public void ApplyRecovery(float duration)
    {
        recoveryTimer = duration;
        SetVelocityX(0f);
    }

    public void CancelRecovery()
    {
        recoveryTimer = 0f;
        knockbackTimer = 0f;
        dashStepTimer = 0f;
        isShoryukenAscending = false;
    }

    public void ApplyKnockback(Vector2 force, float duration = 0.2f)
    {
        knockbackTimer = duration;
        rb.linearVelocity = force;
    }

    /// <summary>
    /// ★セミチャージ用：指定時間中、確実に前方に突進速度を維持する！（元の位置に戻らない）
    /// </summary>
    public void DashStep(float stepSpeed, float duration)
    {
        dashStepSpeed = stepSpeed;
        dashStepTimer = duration; // 指定時間中、UpdateTimersで前進し続ける！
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

    private float dashStepSpeed
    {
        get => dashStepCurrentSpeed;
        set => dashStepCurrentSpeed = value;
    }
}