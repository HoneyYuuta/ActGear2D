using UnityEngine;

/// <summary>
/// 空中状態（ジャンプ・落下・ゼロ式空中制御・空中壁蹴り）
/// </summary>
public class PlayerAirborneState : PlayerState
{
    public bool IsDashJumping { get; set; }

    public PlayerAirborneState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    public override void Exit()
    {
        base.Exit();
        // 地地に着地した時だけ慣性を切る（ステート切り替えで安易に切らない）
        if (mover.IsGrounded)
        {
            IsDashJumping = false;
        }
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 1. 着地判定（落下中のみ）
        if (mover.CurrentVelocityY <= 0.01f && mover.IsGrounded)
        {
            IsDashJumping = false;
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 2. ★超重要：空中で壁に触れている時、上昇中であってもジャンプ入力で即「壁蹴り」！
        // （これで同じ壁の連続蹴り登りや、向かいの壁への飛びつき壁蹴りが100%決まるようになります）
        if (mover.CanWallJump && input.JumpPressed)
        {
            bool isDashKick = input.DashHeld; // ダッシュキー押しっぱなしならダッシュ壁蹴り！
            mover.WallJump(isDashKick);
            IsDashJumping = isDashKick;
            return;
        }

        // 3. 壁ずり落ち条件を満たしたら壁ずりステートへ（落下中かつ壁入力中）
        if (mover.IsWallSliding)
        {
            stateMachine.ChangeState(player.WallSlideState);
            return;
        }

        // 4. 可変ジャンプ（ボタン離しで上昇カット）
        if (!input.JumpHeld)
        {
            mover.CutJump();
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        // 壁蹴り直後のロック中は何もしない（初速を保護）
        if (mover.IsWallKickLocked) return;

        // ダッシュジャンプ中の空中制御（ゼロ仕様）
        if (IsDashJumping)
        {
            if (input.MoveInput != 0)
            {
                mover.SetVelocityX(input.MoveInput * mover.DashSpeed);
                mover.FaceDirection(input.MoveInput);
            }
            else
            {
                mover.SetVelocityX(0f); // キー離しで垂直落下
            }
        }
        else
        {
            // 通常空中移動
            mover.Move(input.MoveInput);
        }
    }
}