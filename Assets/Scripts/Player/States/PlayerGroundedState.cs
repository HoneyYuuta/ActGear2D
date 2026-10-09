using UnityEngine;

/// <summary>
/// 地上状態（待機・歩き）
/// </summary>
public class PlayerGroundedState : PlayerState
{
    public PlayerGroundedState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // ★最重要修正：タメ中、または攻撃の後隙（硬直）中はダッシュもジャンプも受け付けない！
        if (mover.IsPreparingAction || mover.IsInRecovery) return;

        // 1. 地面から離れたら空中ステートへ
        if (!mover.IsGrounded)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // 2. ダッシュ入力
        if (input.DashPressed)
        {
            stateMachine.ChangeState(player.DashState);
            return;
        }

        // 3. ジャンプ入力
        if (input.JumpPressed)
        {
            mover.Jump(onJumpLaunched: () =>
            {
                stateMachine.ChangeState(player.AirborneState);
            });
            return;
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        mover.Move(input.MoveInput);
    }
}