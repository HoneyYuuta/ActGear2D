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
    private bool isShoryukenHorizontalLocked = false;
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
    public bool IsKnockedBack => knockbackTimer > 0f;
    public bool IsDivingAttack { get; private set; }
    public bool IsActionFreezeActive { get; private set; }
    public bool IsDashKickActive { get; private set; }
    public bool IsShoryukenAscending => isShoryukenAscending;
    public bool IsShoryukenHorizontalLocked => isShoryukenHorizontalLocked;
    public bool IsMiniComboActive { get; private set; }

    // コンポーネント参照の取得と初期化
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        defaultGravityScale = rb.gravityScale;
    }

    // 装備ギアのパラメータを反映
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

    // 各種タイマーの減算更新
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
            isShoryukenHorizontalLocked = false;
        }
    }

    // ホバー用の無重力浮遊開始
    public void StartHoverPhysics()
    {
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

    // 攻撃硬直などの中断解除（被弾ノックバック時間は消さない）
    public void CancelRecovery()
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        isShoryukenAscending = false;
        isShoryukenHorizontalLocked = false;
        IsDivingAttack = false;
        if (IsActionFreezeActive) StopActionFreeze();
        if (IsDashKickActive) EndDashKick(IsGrounded);
        if (IsMiniComboActive) EndMiniCombo(false);
    }

    // 被弾ノックバック初速の付与
    public void ApplyKnockback(Vector2 force, float duration = 0.2f)
    {
        knockbackTimer = duration;
        isShoryukenAscending = false;
        isShoryukenHorizontalLocked = false;
        IsDivingAttack = false;
        if (IsActionFreezeActive) StopActionFreeze();
        if (IsDashKickActive) EndDashKick(false);
        if (IsMiniComboActive) EndMiniCombo(false);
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
        isShoryukenAscending = true;
        isShoryukenHorizontalLocked = lockHorizontal;

        if (lockHorizontal)
        {
            rb.linearVelocity = new Vector2(FacingDirection * forwardForce, upwardForce);
        }
        else
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, upwardForce);
        }
    }

    // ジャンプボタン離し時の上昇速度カット（ノックバック中・昇竜中・急降下中・飛び蹴り中・ミニコンボ中は保護）
    public void CutJump()
    {
        if (isShoryukenAscending || IsInRecovery || IsDivingAttack || IsDashKickActive || IsMiniComboActive) return;
    }

    // 接地および壁接触の衝突判定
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
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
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
        rb.linearVelocity = new Vector2(kickDir * force.x, force.y);

        wallKickTimer = wallKickLockTime;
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

    // セミチャ用：ちょんとホップ上昇を開始
    public void StartDiveHop(float hopForce)
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        IsDivingAttack = true;
        rb.linearVelocity = new Vector2(0f, hopForce);
    }

    // セミチャ用：真下への急降下速度を適用
    public void SetDiveFall(float fallSpeed)
    {
        rb.linearVelocity = new Vector2(0f, -Mathf.Abs(fallSpeed));
    }

    // セミチャ用：急降下状態の終了
    public void EndDiveAttack()
    {
        IsDivingAttack = false;
    }

    // 必殺技用の空中・地上完全停止開始
    public void StartActionFreeze()
    {
        IsActionFreezeActive = true;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
    }

    // 必殺技中の重力ゼロ・静止維持
    public void MaintainActionFreeze()
    {
        if (!IsActionFreezeActive) return;
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
    }

    // 必殺技終了による重力復帰
    public void StopActionFreeze()
    {
        IsActionFreezeActive = false;
        rb.gravityScale = defaultGravityScale;
    }

    // 飛び蹴りダッシュ攻撃：ちょいジャンプ（ホップ）開始
    public void StartDashKickHop(float hopSpeedX, float hopForceY)
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        IsDashKickActive = true;
        rb.gravityScale = defaultGravityScale;
        rb.linearVelocity = new Vector2(FacingDirection * hopSpeedX, hopForceY);
    }

    // 飛び蹴りホップ中の水平速度維持
    public void MaintainDashKickHop(float hopSpeedX)
    {
        if (!IsDashKickActive) return;
        rb.linearVelocity = new Vector2(FacingDirection * hopSpeedX, rb.linearVelocity.y);
    }

    // 飛び蹴り突進：重力ゼロで斜め下前方への超スピードを適用
    public void SetDashKickVelocity(float speedX, float fallSpeedY)
    {
        if (!IsDashKickActive) return;
        rb.gravityScale = 0f;
        rb.linearVelocity = new Vector2(FacingDirection * speedX, -Mathf.Abs(fallSpeedY));
    }

    // 飛び蹴り終了：重力復帰および着地時の滑り停止
    public void EndDashKick(bool resetHorizontalOnGround)
    {
        if (!IsDashKickActive) return;
        IsDashKickActive = false;
        rb.gravityScale = defaultGravityScale;
        if (resetHorizontalOnGround)
        {
            rb.linearVelocity = Vector2.zero;
        }
        else
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.4f, Mathf.Min(rb.linearVelocity.y, 0f));
        }
    }

    // ファイター×ファイター3段目：ミニ昇竜アッパー開始
    public void StartMiniShoryu(float upForce, float forwardSpeed)
    {
        recoveryTimer = 0f;
        dashStepTimer = 0f;
        IsMiniComboActive = true;
        rb.gravityScale = defaultGravityScale;
        rb.linearVelocity = new Vector2(FacingDirection * forwardSpeed, upForce);
    }

    // ミニ昇竜上昇中の前進速度維持
    public void MaintainMiniShoryu(float forwardSpeed)
    {
        if (!IsMiniComboActive) return;
        rb.linearVelocity = new Vector2(FacingDirection * forwardSpeed, rb.linearVelocity.y);
    }

    // 頂点到達後：真下への落下パンチ速度適用
    public void SetMiniComboFall(float fallSpeed)
    {
        if (!IsMiniComboActive) return;
        rb.linearVelocity = new Vector2(0f, -Mathf.Abs(fallSpeed));
    }

    // 着地後：前を向いたまま後ろへちょいジャンプして元位置へ戻る
    public void StartMiniBackHop(float backSpeedX, float hopForceY)
    {
        if (!IsMiniComboActive) return;
        rb.gravityScale = defaultGravityScale;
        rb.linearVelocity = new Vector2(-FacingDirection * backSpeedX, hopForceY);
    }

    // バックホップ中の後退速度維持
    public void MaintainMiniBackHop(float backSpeedX)
    {
        if (!IsMiniComboActive) return;
        rb.linearVelocity = new Vector2(-FacingDirection * backSpeedX, rb.linearVelocity.y);
    }

    // ファイター×ファイター3段目終了
    public void EndMiniCombo(bool resetVelocityOnGround)
    {
        if (!IsMiniComboActive) return;
        IsMiniComboActive = false;
        rb.gravityScale = defaultGravityScale;
        if (resetVelocityOnGround)
        {
            rb.linearVelocity = Vector2.zero;
        }
    }
}