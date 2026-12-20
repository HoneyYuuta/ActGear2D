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
/// 4. 被弾ノックバック初速の付与およびノックバック中の可変ジャンプ誤爆防止（CutJump保護）
/// 5. 外部ステートからの要求に応じたダッシュ・ジャンプの遅延なし実行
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
    [SerializeField] private LayerMask oneWayPlatformLayer;
    [SerializeField] private float oneWayDropDuration = 0.25f;
    [SerializeField] private float castDistance = 0.05f;
    [SerializeField][Range(0.1f, 1.0f)] private float boxWidthRatio = 0.9f;

    private float currentJumpDelay = 0f;
    private float currentDashDelay = 0f;
    private float defaultGravityScale = 3f;
    private float wallKickUpMultiplier = 1.0f;

    private Rigidbody2D rb;
    private Collider2D col;
    private float wallKickTimer;
    private float recoveryTimer;
    private float knockbackTimer;
    private bool isShoryukenAscending = false;
    private float dashStepTimer = 0f;
    private float dashStepCurrentSpeed = 0f;

    private float dropThroughTimer = 0f;
    private bool isGroundedOnSolid = false;
    private bool isGroundedOnOneWay = false;
    private readonly System.Collections.Generic.List<Collider2D> ignoredPlatforms = new System.Collections.Generic.List<Collider2D>();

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
    public bool IsKnockedBack => knockbackTimer > 0f;
    public bool IsShoryukenAscending => isShoryukenAscending;
    public bool IsCustomPhysicsActive { get; private set; }
    public bool LockCustomHorizontal { get; private set; }
    public bool LockCustomAirActions { get; private set; }
    public bool PreventJumpCut { get; private set; }
    public bool IsVariableJumpActive { get; private set; }

    // コンポーネント参照の取得とレイヤー自動設定
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        defaultGravityScale = rb.gravityScale;

        if (oneWayPlatformLayer == 0)
        {
            int layerIdx = LayerMask.NameToLayer("OneWayPlatform");
            if (layerIdx >= 0) oneWayPlatformLayer = 1 << layerIdx;
        }
    }

    // 装備ギアのパラメータを反映
    public void ApplyGearStats(GearData gear)
    {
        moveSpeed = gear.moveSpeed;
        jumpForce = gear.jumpForce;
        dashSpeed = gear.dashSpeed;
        dashDuration = gear.dashDuration;
        defaultGravityScale = gear.gravityScale;
        wallKickUpMultiplier = (gear.wallKickUpMultiplier > 0f) ? gear.wallKickUpMultiplier : 1.0f;
        rb.gravityScale = defaultGravityScale;

        currentJumpDelay = gear.jumpStartupDelay;
        currentDashDelay = gear.dashStartupDelay;
    }

    // 各種タイマーの減算更新とすり抜け床の衝突復帰
    public void UpdateTimers(float deltaTime)
    {
        if (wallKickTimer > 0f) wallKickTimer -= deltaTime;
        if (recoveryTimer > 0f) recoveryTimer -= deltaTime;
        if (knockbackTimer > 0f) knockbackTimer -= deltaTime;

        if (dropThroughTimer > 0f)
        {
            dropThroughTimer -= deltaTime;
            if (dropThroughTimer <= 0f)
            {
                RestoreIgnoredPlatforms();
            }
        }

        if (IsVariableJumpActive && rb.linearVelocity.y <= 0f)
        {
            IsVariableJumpActive = false;
        }

        if (dashStepTimer > 0f)
        {
            dashStepTimer -= deltaTime;
            rb.linearVelocity = new Vector2(FacingDirection * dashStepCurrentSpeed, rb.linearVelocity.y);
            if (dashStepTimer <= 0f) dashStepCurrentSpeed = 0f;
        }

        if (isShoryukenAscending && rb.linearVelocity.y <= 0f)
        {
            isShoryukenAscending = false;
            EndCustomPhysics(false, false);
        }
    }

    // ホバー・ブースト用の無重力浮遊開始
    public void StartHoverPhysics()
    {
        IsVariableJumpActive = false;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
    }

    // ホバー中の8方向移動速度の適用
    public void HoverMove(Vector2 direction)
    {
        rb.linearVelocity = direction.normalized * hoverMoveSpeed;
        if (direction.x != 0) FaceDirection(direction.x);
    }

    // ホバー終了による重力復帰
    public void StopHoverPhysics()
    {
        rb.gravityScale = defaultGravityScale;
    }

    // 空中真横ダッシュの開始
    public void StartAirDashPhysics(float dir)
    {
        IsVariableJumpActive = false;
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(dir * dashSpeed, 0f);
        FaceDirection(dir);
    }

    // 空中ダッシュ速度の維持
    public void MaintainAirDash(float dir)
    {
        rb.linearVelocity = new Vector2(dir * dashSpeed, 0f);
    }

    // 空中ブースト速度の適用
    public void ApplyBoostVelocity(Vector2 velocity)
    {
        rb.linearVelocity = velocity;
    }

    // 地上突進の初期速度セット
    public void InitChargeDash()
    {
        CurrentChargeDashSpeed = chargeDashStartSpeed;
    }

    // 地上突進の加速更新
    public void AccelerateChargeDash(float deltaTime, float dir)
    {
        CurrentChargeDashSpeed = Mathf.MoveTowards(CurrentChargeDashSpeed, chargeDashMaxSpeed, chargeDashAccelRate * deltaTime);
        rb.linearVelocity = new Vector2(dir * CurrentChargeDashSpeed, rb.linearVelocity.y);
    }

    // 後隙硬直の設定（接地時のみ水平速度をリセットし、空中や昇竜上昇中は維持）
    public void ApplyRecovery(float duration)
    {
        recoveryTimer = duration;
        if (IsGrounded && !isShoryukenAscending) SetVelocityX(0f);
    }

    // 攻撃硬直やタメの中断解除（被弾ノックバック時間は消さない）
    public void CancelRecovery()
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        isShoryukenAscending = false;
        if (IsPreparingAction)
        {
            IsPreparingAction = false;
            transform.DOKill();
            transform.localScale = new Vector3(FacingDirection, 1f, 1f);
        }
        EndCustomPhysics(false, false);
    }

    // 被弾ノックバック初速の付与
    public void ApplyKnockback(Vector2 force, float duration = 0.2f)
    {
        knockbackTimer = duration;
        IsVariableJumpActive = false;
        isShoryukenAscending = false;
        if (IsPreparingAction)
        {
            IsPreparingAction = false;
            transform.DOKill();
            transform.localScale = new Vector3(FacingDirection, 1f, 1f);
        }
        EndCustomPhysics(false, false);
        rb.linearVelocity = force;
    }

    // ダッシュステップ速度の適用
    public void DashStep(float stepSpeed, float duration)
    {
        dashStepCurrentSpeed = stepSpeed;
        dashStepTimer = duration;
        rb.linearVelocity = new Vector2(FacingDirection * stepSpeed, rb.linearVelocity.y);
    }

    // 昇竜拳による上空跳躍（地上発動時は軌道を維持し、空中発動時は横操作を縛らない）
    public void LaunchShoryuken(float upwardForce, float forwardForce, bool lockHorizontal = true)
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        IsVariableJumpActive = false;
        isShoryukenAscending = true;
        Vector2 initialVelocity = lockHorizontal
            ? new Vector2(FacingDirection * forwardForce, upwardForce)
            : new Vector2(rb.linearVelocity.x, upwardForce);
        BeginCustomPhysics(lockHorizontal, false, true, false, initialVelocity);
    }

    // ジャンプボタン離し時の上昇速度カット（通常ジャンプ・壁蹴り上昇中のみ有効）
    public void CutJump()
    {
        if (!IsVariableJumpActive || isShoryukenAscending || IsInRecovery || PreventJumpCut) return;
        IsVariableJumpActive = false;
        if (rb.linearVelocity.y > 0)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
        }
    }

    // 空中コンボ命中時などによるふわっとした浮き上がりを適用（CutJumpの対象外）
    public void ApplyAirLift(float liftForceY)
    {
        if (IsGrounded || rb == null) return;
        IsVariableJumpActive = false;
        if (rb.linearVelocity.y < liftForceY)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, liftForceY);
        }
    }

    // 接地（通常地面＋すり抜け床の上端表面）および壁接触の衝突判定
    public void CheckCollisions(float inputDirection)
    {
        Bounds bounds = col.bounds;

        Vector2 groundBoxSize = new Vector2(bounds.size.x * boxWidthRatio, bounds.size.y);
        RaycastHit2D solidHit = Physics2D.BoxCast(bounds.center, groundBoxSize, 0f, Vector2.down, castDistance, groundLayer);
        isGroundedOnSolid = solidHit.collider != null;

        isGroundedOnOneWay = false;
        if (oneWayPlatformLayer != 0 && dropThroughTimer <= 0f && rb.linearVelocity.y <= 0.1f)
        {
            Vector2 footBoxSize = new Vector2(bounds.size.x * boxWidthRatio, 0.02f);
            Vector2 footOrigin = new Vector2(bounds.center.x, bounds.min.y + 0.06f);
            float footCastDist = castDistance + 0.06f;
            RaycastHit2D oneWayHit = Physics2D.BoxCast(footOrigin, footBoxSize, 0f, Vector2.down, footCastDist, oneWayPlatformLayer);
            if (oneWayHit.collider != null && oneWayHit.distance > 0.001f)
            {
                isGroundedOnOneWay = true;
            }
        }

        IsGrounded = isGroundedOnSolid || isGroundedOnOneWay;

        Vector2 wallBoxSize = new Vector2(bounds.size.x, bounds.size.y * 0.8f);
        RaycastHit2D rightWallHit = Physics2D.BoxCast(bounds.center, wallBoxSize, 0f, Vector2.right, wallCheckDistance, groundLayer);
        RaycastHit2D leftWallHit = Physics2D.BoxCast(bounds.center, wallBoxSize, 0f, Vector2.left, wallCheckDistance, groundLayer);

        if (rightWallHit.collider != null) WallDirection = 1;
        else if (leftWallHit.collider != null) WallDirection = -1;
        else WallDirection = 0;

        bool isPushingWall = (WallDirection != 0) && (Mathf.Sign(inputDirection) == WallDirection && inputDirection != 0);
        IsWallSliding = !IsGrounded && (WallDirection != 0) && isPushingWall && rb.linearVelocity.y < 0;
    }

    // すり抜け床の上にのみ立っている時、一時的に床との衝突を無効化して下へ降りる
    public bool TryDropThroughOneWayPlatform()
    {
        if (oneWayPlatformLayer == 0 || isGroundedOnSolid || !isGroundedOnOneWay) return false;

        Bounds bounds = col.bounds;
        Vector2 footBoxSize = new Vector2(bounds.size.x * boxWidthRatio, 0.02f);
        Vector2 footOrigin = new Vector2(bounds.center.x, bounds.min.y + 0.06f);
        RaycastHit2D[] hits = Physics2D.BoxCastAll(footOrigin, footBoxSize, 0f, Vector2.down, castDistance + 0.12f, oneWayPlatformLayer);
        if (hits.Length == 0) return false;

        foreach (var h in hits)
        {
            if (h.collider != null && !ignoredPlatforms.Contains(h.collider))
            {
                Physics2D.IgnoreCollision(col, h.collider, true);
                ignoredPlatforms.Add(h.collider);
            }
        }

        dropThroughTimer = oneWayDropDuration;
        IsGrounded = false;
        isGroundedOnOneWay = false;
        IsVariableJumpActive = false;
        return true;
    }

    // 無効化していたすり抜け床との衝突を元に戻す
    private void RestoreIgnoredPlatforms()
    {
        for (int i = 0; i < ignoredPlatforms.Count; i++)
        {
            if (ignoredPlatforms[i] != null && col != null)
            {
                Physics2D.IgnoreCollision(col, ignoredPlatforms[i], false);
            }
        }
        ignoredPlatforms.Clear();
    }

    // 地上通常移動
    public void Move(float direction)
    {
        if (IsPreparingAction || IsInRecovery) return;
        SetVelocityX(direction * moveSpeed);
        FaceDirection(direction);
    }

    // 水平速度の直接設定
    public void SetVelocityX(float vx)
    {
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    // 壁ずり落ち時の最大落下速度制限
    public void ApplyWallSlide()
    {
        if (rb.linearVelocity.y < wallSlideSpeed)
        {
            rb.linearVelocity = new Vector2(0f, wallSlideSpeed);
        }
    }

    // 通常ジャンプの実行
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

    // ジャンプ初速の適用
    private void ExecuteJumpPhysics()
    {
        IsVariableJumpActive = true;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.Jump);
    }

    // ダッシュの予備動作と発進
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

    // 壁蹴りジャンプ
    public void WallJump(bool isDashKick)
    {
        int kickDir = -WallDirection;
        FaceDirection(kickDir);

        Vector2 force = isDashKick ? dashWallKickForce : normalWallKickForce;
        IsVariableJumpActive = true;
        rb.linearVelocity = new Vector2(kickDir * force.x, force.y * wallKickUpMultiplier);

        wallKickTimer = wallKickLockTime;
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.WallKick);
    }

    // キャラクタースプライトの向き制御
    public void FaceDirection(float direction)
    {
        if (direction != 0 && !IsPreparingAction && !IsInRecovery)
        {
            transform.localScale = new Vector3(Mathf.Sign(direction), 1f, 1f);
        }
    }

    // ダッシュ状態フラグの設定
    public void SetIsDashing(bool dashing)
    {
        IsDashing = dashing;
    }

    // 接地判定ギズモの描画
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

    // カスタム物理の開始
    public void BeginCustomPhysics(bool lockHorizontal, bool lockAirActions, bool preventJumpCut, bool disableGravity, Vector2? initialVelocity = null)
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        IsVariableJumpActive = false;
        IsCustomPhysicsActive = true;
        LockCustomHorizontal = lockHorizontal;
        LockCustomAirActions = lockAirActions;
        PreventJumpCut = preventJumpCut;
        rb.gravityScale = disableGravity ? 0f : defaultGravityScale;
        if (initialVelocity.HasValue) rb.linearVelocity = initialVelocity.Value;
    }

    public void SetCustomVelocity(Vector2 velocity)
    {
        if (IsCustomPhysicsActive) rb.linearVelocity = velocity;
    }

    public void SetCustomVelocityX(float vx)
    {
        if (IsCustomPhysicsActive) rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    public void SetCustomVelocityY(float vy)
    {
        if (IsCustomPhysicsActive) rb.linearVelocity = new Vector2(rb.linearVelocity.x, vy);
    }

    // カスタム物理の終了および重力の復元
    public void EndCustomPhysics(bool resetVelocityOnGround = false, bool dampVelocityInAir = false)
    {
        if (!IsCustomPhysicsActive) return;

        rb.gravityScale = defaultGravityScale;
        IsCustomPhysicsActive = false;
        LockCustomHorizontal = false;
        LockCustomAirActions = false;
        PreventJumpCut = false;
        if (resetVelocityOnGround && IsGrounded)
        {
            rb.linearVelocity = Vector2.zero;
        }
        else if (dampVelocityInAir && !IsGrounded)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.4f, Mathf.Min(rb.linearVelocity.y, 0f));
        }
    }
}