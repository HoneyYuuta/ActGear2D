using UnityEngine;

public class PlayerDashState : PlayerState
{
    private float dashTimer;
    private float dashDir;
    private bool isLaunched;

    public PlayerDashState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    public override void Enter()
    {
        base.Enter();
        dashTimer = mover.DashDuration;
        dashDir = mover.FacingDirection;
        isLaunched = false;

        // タメ演出を経てからダッシュ発進！
        mover.PrepareDash(onDashLaunched: () =>
        {
            isLaunched = true;
            mover.SetIsDashing(true);
        });
    }

    public override void Exit()
    {
        base.Exit();
        mover.SetIsDashing(false);
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // タメ中はジャンプや終了判定を待つ
        if (!isLaunched) return;

        // 1. ダッシュジャンプ
        if (input.JumpPressed)
        {
            mover.Jump(onJumpLaunched: () =>
            {
                player.AirborneState.IsDashJumping = true;
                stateMachine.ChangeState(player.AirborneState);
            });
            return;
        }

        // 2. ボタン離しで終了
        if (!input.DashHeld || !mover.IsGrounded)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 3. 時間切れ
        dashTimer -= Time.deltaTime;
        if (dashTimer <= 0f)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 向きの反転
        if (input.MoveInput != 0 && Mathf.Sign(input.MoveInput) != dashDir)
        {
            dashDir = Mathf.Sign(input.MoveInput);
            mover.FaceDirection(dashDir);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        if (isLaunched)
        {
            mover.SetVelocityX(dashDir * mover.DashSpeed);
        }
    }
}