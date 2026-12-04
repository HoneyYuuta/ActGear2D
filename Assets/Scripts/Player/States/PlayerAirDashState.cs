using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイター×バランス装備時の「空中ダッシュ状態」を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 重力ゼロでの真横高速ダッシュ移動
/// 2. 正常終了時のダッシュジャンプ慣性への引き継ぎ移行
/// 3. 被弾時の即時中断・ダッシュ慣性消去・通常空中への強制復帰
/// 4. 着地および壁接触によるステート脱出
/// =========================================================================================
/// </summary>
public class PlayerAirDashState : PlayerState
{
    private float dashDuration = 0.22f;
    private float dashTimer = 0f;
    private float dashDirection = 1f;

    public PlayerAirDashState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    // 空中ダッシュ開始と初期化
    public override void Enter()
    {
        base.Enter();
        dashTimer = dashDuration;
        dashDirection = mover.FacingDirection;

        mover.StartAirDashPhysics(dashDirection);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.Dash);
    }

    // 空中ダッシュ終了による重力復帰
    public override void Exit()
    {
        base.Exit();
        mover.StopHoverPhysics();
    }

    // 毎フレームの状態遷移および時間管理
    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 被弾時はダッシュ慣性を完全に消去して即座に通常空中へ戻る
        if (mover.IsInRecovery)
        {
            player.AirborneState.IsDashJumping = false;
            player.AirborneState.CurrentAirDashSpeed = 0f;
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        dashTimer -= Time.deltaTime;

        // 接地判定
        if (mover.IsGrounded)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 壁接触判定
        if (mover.IsWallSliding)
        {
            stateMachine.ChangeState(player.WallSlideState);
            return;
        }

        // ダッシュ完走時にダッシュジャンプ慣性へ移行
        if (dashTimer <= 0f)
        {
            player.AirborneState.IsDashJumping = true;
            stateMachine.ChangeState(player.AirborneState);
            return;
        }
    }

    // 水平速度の維持
    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        if (mover.IsInRecovery) return;
        mover.MaintainAirDash(dashDirection);
    }
}