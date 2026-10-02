using UnityEngine;

public class PlayerGroundedState : PlayerState
{
    public PlayerGroundedState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (mover.IsPreparingAction) return; // タメ中は入力を保留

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

        // 3. ジャンプ入力（タメ完了時に空中ステートへ遷移！）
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