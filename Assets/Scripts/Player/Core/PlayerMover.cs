using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーの物理移動・接地判定・壁アクション・特殊機動物理を担当するモータークラス。
/// 
/// 主な担当機能：
/// 1. 左右移動、可変ジャンプ、地上ダッシュ、壁アクション
/// 2. 地上突進の超加速（最高速度26fまで加速）
/// 3. 空中8方向ブースト、空中真横ダッシュ
/// 4. 外部ステートからの要求に応じてダッシュやジャンプを遅延なく確実に実行する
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

    // 各種コンポーネントの初期化と重力設定のメモ
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        defaultGravityScale = rb.gravityScale;
    }

    // 装備ギアの性能数値を移動パラメータへ一括反映する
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

    // 各種タイマーの毎フレーム減算処理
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

    // ホバー用の無重力浮遊を開始する
    public void StartHoverPhysics()
    {
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
    }

    // ホバー中の8方向移動速度を適用する
    public void HoverMove(Vector2 direction)
    {
        rb.linearVelocity = direction.normalized * hoverMoveSpeed;
        if (direction.x != 0) FaceDirection(direction.x);
    }

    // ホバーを終了し通常の重力に戻す
    public void StopHoverPhysics()
    {
        rb.gravityScale = defaultGravityScale;
    }

    // 空中真横ダッシュを開始する
    public void StartAirDashPhysics(float dir)
    {
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(dir * dashSpeed, 0f);
        FaceDirection(dir);
    }

    // 空中ダッシュ中の速度を維持する
    public void MaintainAirDash(float dir)
    {
        rb.linearVelocity = new Vector2(dir * dashSpeed, 0f);
    }

    // ブースト突進の速度を適用する
    public void ApplyBoostVelocity(Vector2 velocity)
    {
        rb.linearVelocity = velocity;
    }

    // 地上突進の初期速度をセットする
    public void InitChargeDash()
    {
        CurrentChargeDashSpeed = chargeDashStartSpeed;
    }

    // 地上突進の速度を時間経過で徐々に加速させる
    public void AccelerateChargeDash(float deltaTime, float dir)
    {
        CurrentChargeDashSpeed = Mathf.MoveTowards(CurrentChargeDashSpeed, chargeDashMaxSpeed, chargeDashAccelRate * deltaTime);
        rb.linearVelocity = new Vector2(dir * CurrentChargeDashSpeed, rb.linearVelocity.y);
    }

    // 後隙硬直時間を設定し足を止める
    public void ApplyRecovery(float duration)
    {
        recoveryTimer = duration;
        SetVelocityX(0f);
    }

    // 硬直タイマーを強制リセットして即座に行動可能にする
    public void CancelRecovery()
    {
        recoveryTimer = 0f;
        knockbackTimer = 0f;
        dashStepTimer = 0f;
        isShoryukenAscending = false;
    }

    // 被弾時のノックバック初速を与える
    public void ApplyKnockback(Vector2 force, float duration = 0.2f)
    {
        knockbackTimer = duration;
        rb.linearVelocity = force;
    }

    // 指定時間だけ前方に一定速度で滑り込む
    public void DashStep(float stepSpeed, float duration)
    {
        dashStepCurrentSpeed = stepSpeed;
        dashStepTimer = duration;
        rb.linearVelocity = new Vector2(FacingDirection * stepSpeed, rb.linearVelocity.y);
    }

    // 上空へ打ち上がる昇竜拳物理を実行する
    public void LaunchShoryuken(float upwardForce, float forwardForce)
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        isShoryukenAscending = true;
        rb.linearVelocity = new Vector2(FacingDirection * forwardForce, upwardForce);
    }

    // ジャンプボタン離し時に上昇速度をカットする
    public void CutJump()
    {
        if (isShoryukenAscending) return;
        if (rb.linearVelocity.y > 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        }
    }

    // 接地および左右の壁接触をBoxCastで判定する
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

    // 水平方向への通常移動速度を適用する
    public void Move(float direction)
    {
        if (IsPreparingAction || IsInRecovery) return;
        SetVelocityX(direction * moveSpeed);
        FaceDirection(direction);
    }

    // 物理エンジンの水平速度を直接設定する
    public void SetVelocityX(float vx)
    {
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    // 壁ずり落ち中の最大落下速度を制限する
    public void ApplyWallSlide()
    {
        if (rb.linearVelocity.y < wallSlideSpeed)
        {
            rb.linearVelocity = new Vector2(0f, wallSlideSpeed);
        }
    }

    // 通常ジャンプを実行する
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

    // 上方向へのジャンプ初速を与える
    private void ExecuteJumpPhysics()
    {
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
    }

    // ダッシュの予備動作を開始し、タメ時間後に確実に発進コールバックを呼ぶ
    public void PrepareDash(Action onDashLaunched)
    {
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

    // 壁を蹴って斜め上方向へ跳び上がる
    public void WallJump(bool isDashKick)
    {
        int kickDir = -WallDirection;
        FaceDirection(kickDir);

        Vector2 force = isDashKick ? dashWallKickForce : normalWallKickForce;
        rb.linearVelocity = new Vector2(kickDir * force.x, force.y);

        wallKickTimer = wallKickLockTime;
    }

    // キャラクタースプライトの向きを左右反転させる
    public void FaceDirection(float direction)
    {
        if (direction != 0 && !IsPreparingAction && !IsInRecovery)
        {
            transform.localScale = new Vector3(Mathf.Sign(direction), 1f, 1f);
        }
    }

    // ダッシュ中フラグを設定する
    public void SetIsDashing(bool dashing)
    {
        IsDashing = dashing;
    }

    // エディタ上で接地判定のボックスを可視化表示する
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