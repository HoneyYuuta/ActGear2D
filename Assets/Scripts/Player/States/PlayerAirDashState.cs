using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイター×バランス装備時の「空中ダッシュ状態」を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 重力の影響を完全にゼロにして、真横へ高速ダッシュする
/// 2. ダッシュ終了後は、自動的に「ダッシュジャンプ状態（ゼロ式空中制御＆残像）」へ移行する
/// 3. 着地や壁接触での安全なステート脱出
/// =========================================================================================
/// </summary>
public class PlayerAirDashState : PlayerState
{
    private float dashDuration = 0.22f; // 空中ダッシュの持続時間
    private float dashTimer = 0f;
    private float dashDirection = 1f;

    public PlayerAirDashState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    public override void Enter()
    {
        base.Enter();
        dashTimer = dashDuration;
        dashDirection = mover.FacingDirection;

        // ★重力をゼロにして、真横へ一直線にダッシュ！
        mover.StartAirDashPhysics(dashDirection);
    }

    public override void Exit()
    {
        base.Exit();
        mover.StopHoverPhysics(); // 重力を通常に戻す
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        dashTimer -= Time.deltaTime;

        // 1. 着地したら地上ステートへ
        if (mover.IsGrounded)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 2. 壁に触れたら壁ずりステートへ
        if (mover.IsWallSliding)
        {
            stateMachine.ChangeState(player.WallSlideState);
            return;
        }

        // 3. ★ダッシュ終了：自動的に「ダッシュジャンプ慣性（残像＆ゼロ式制動）」へ移行！
        if (dashTimer <= 0f)
        {
            player.AirborneState.IsDashJumping = true; // 慣性を付与！
            stateMachine.ChangeState(player.AirborneState);
            return;
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        // 水平速度を維持
        mover.MaintainAirDash(dashDirection);
    }
}