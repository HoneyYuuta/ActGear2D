using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 空中状態における通常滞空・ダッシュジャンプ慣性・各種サブギア空中アビリティ遷移を統括。
/// 
/// 主な担当機能：
/// 1. 着地または壁ずりで空中行動回数を全回復する
/// 2. ★超速度引き継ぎ（CurrentAirDashSpeed）：
///    アーマーの地上突進から跳んだ場合、その猛烈な突進速度（最大26f！）を空中でそのまま維持！
/// 3. ダッシュジャンプ中はホバー・2段行動・ブーストを安全に禁止
/// 4. バランス×バランスのホバー、ファイターの空中2段、アーマーの空中ブーストへの遷移
/// =========================================================================================
/// </summary>
public class PlayerAirborneState : PlayerState
{
    public bool IsDashJumping { get; set; }
    public bool HasUsedAirAction { get; set; } = false;

    // ★空中で維持するダッシュジャンプ速度（地上突進の超スピードを引き継ぐ変数！）
    public float CurrentAirDashSpeed { get; set; }

    private GearManager gearManager;

    public PlayerAirborneState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input)
    {
        gearManager = player.GetComponent<GearManager>();
    }

    public override void Exit()
    {
        base.Exit();
        if (mover.IsGrounded)
        {
            IsDashJumping = false;
        }
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 1. 着地判定（着地したら回数回復 ＆ ダッシュジャンプ終了）
        if (mover.CurrentVelocityY <= 0.01f && mover.IsGrounded)
        {
            IsDashJumping = false;
            HasUsedAirAction = false;
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 2. 空中壁蹴り
        if (mover.CanWallJump && input.JumpPressed)
        {
            bool isDashKick = input.DashHeld;
            mover.WallJump(isDashKick);
            IsDashJumping = isDashKick;
            CurrentAirDashSpeed = mover.DashSpeed; // 壁蹴り時は通常ダッシュ速度
            HasUsedAirAction = false;
            return;
        }

        // 3. 壁ずり落ち
        if (mover.IsWallSliding)
        {
            HasUsedAirAction = false;
            stateMachine.ChangeState(player.WallSlideState);
            return;
        }

        // =============================================================================
        // サブギア・空中特殊アクション判定（ダッシュジャンプ中は不可）
        // =============================================================================
        if (!IsDashJumping && !HasUsedAirAction && mover.WallDirection == 0)
        {
            // ① バランス × バランス：空中ホバー
            if (IsSynergy(GearType.Balance, GearType.Balance) && input.JumpPressed)
            {
                HasUsedAirAction = true;
                stateMachine.ChangeState(player.HoverState);
                return;
            }

            // ② ファイター × バランス：空中2段ジャンプ または 空中ダッシュ
            if (IsSynergy(GearType.Fighter, GearType.Balance))
            {
                if (input.JumpPressed)
                {
                    HasUsedAirAction = true;
                    mover.Jump();
                    return;
                }
                if (input.DashPressed)
                {
                    HasUsedAirAction = true;
                    stateMachine.ChangeState(player.AirDashState);
                    return;
                }
            }

            // ③ アーマー × バランス：空中8方向ブースト
            if (IsSynergy(GearType.Armor, GearType.Balance))
            {
                if (input.DashPressed || input.JumpPressed)
                {
                    HasUsedAirAction = true;
                    stateMachine.ChangeState(player.AirBoostState);
                    return;
                }
            }
        }

        // 可変ジャンプ
        if (!input.JumpHeld)
        {
            mover.CutJump();
        }
    }

    private bool IsSynergy(GearType main, GearType sub)
    {
        if (gearManager == null || gearManager.CurrentMainGear == null || gearManager.CurrentSubGear == null) return false;
        return gearManager.CurrentMainGear.gearType == main && gearManager.CurrentSubGear.gearType == sub;
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        if (mover.IsWallKickLocked) return;

        // ★ダッシュジャンプ中の空中制御
        if (IsDashJumping)
        {
            if (input.MoveInput != 0)
            {
                // 固定のDashSpeedではなく、引き継いだ超突進スピードを適用！
                float speedToUse = CurrentAirDashSpeed > 0f ? CurrentAirDashSpeed : mover.DashSpeed;
                mover.SetVelocityX(input.MoveInput * speedToUse);
                mover.FaceDirection(input.MoveInput);
            }
            else
            {
                mover.SetVelocityX(0f);
            }
        }
        else
        {
            mover.Move(input.MoveInput);
        }
    }
}