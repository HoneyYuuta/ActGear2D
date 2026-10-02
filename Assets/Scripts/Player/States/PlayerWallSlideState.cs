using UnityEngine;

/// <summary>
/// 壁ずり落ち状態
/// </summary>
public class PlayerWallSlideState : PlayerState
{
    public PlayerWallSlideState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 1. 着地したら地上ステートへ
        if (mover.IsGrounded)
        {
            player.AirborneState.IsDashJumping = false;
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 2. 壁から離れたら空中ステートへ
        if (!mover.IsWallSliding)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // 3. 壁蹴り入力
        if (input.JumpPressed)
        {
            bool isDashKick = input.DashHeld;
            mover.WallJump(isDashKick);

            // 空中ステートにダッシュ慣性を確実に渡して遷移
            player.AirborneState.IsDashJumping = isDashKick;
            stateMachine.ChangeState(player.AirborneState);
            return;
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        mover.ApplyWallSlide();
    }
}