using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 空中状態における通常滞空・ダッシュジャンプ慣性・各種サブギア空中アビリティ遷移を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 着地または壁ずりによる空中行動回数の全回復
/// 2. ダッシュジャンプ速度の維持および被弾時のダッシュ慣性完全消去
/// 3. ノックバック硬直中の空中操作ガード（吹っ飛び慣性の保護）
/// 4. 可変ジャンプ入力検知
/// 5. シナジーに応じたホバー・空中2段・空中ブーストへの遷移
/// =========================================================================================
/// </summary>
public class PlayerAirborneState : PlayerState
{
    public bool IsDashJumping { get; set; }
    public bool HasUsedAirAction { get; set; } = false;

    // 空中で維持するダッシュジャンプ速度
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

    // 空中での状態遷移およびアクション入力検知
    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 被弾ノックバック中はダッシュ慣性を即座にリセット
        if (mover.IsKnockedBack)
        {
            IsDashJumping = false;
            CurrentAirDashSpeed = 0f;
        }

        // 1. 着地判定（着地時にダッシュ慣性および突進速度を完全リセット）
        if (mover.CurrentVelocityY <= 0.01f && mover.IsGrounded)
        {
            IsDashJumping = false;
            CurrentAirDashSpeed = 0f; // 突進速度をリセット
            HasUsedAirAction = false;
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 急降下スマッシュ中・必殺技静止中・ミニコンボ中は壁ずりや他の空中行動への遷移をロック
        if (mover.IsDivingAttack || mover.IsActionFreezeActive || mover.IsMiniComboActive) return;

        // 2. 空中壁蹴り
        if (mover.CanWallJump && input.JumpPressed)
        {
            bool isDashKick = input.DashHeld;
            mover.WallJump(isDashKick);
            IsDashJumping = isDashKick;
            CurrentAirDashSpeed = mover.DashSpeed;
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

        // サブギア特殊空中アクション判定
        if (!HasUsedAirAction && mover.WallDirection == 0)
        {
            // ① バランス × バランス：空中ホバー（※ダッシュジャンプ中は不可）
            if (!IsDashJumping && IsSynergy(GearType.Balance, GearType.Balance) && input.JumpPressed)
            {
                HasUsedAirAction = true;
                stateMachine.ChangeState(player.HoverState);
                return;
            }

            // ② ファイター × バランス：空中2段ジャンプ または 空中ダッシュ（★ダッシュジャンプ中も2段ダッシュジャンプ可能！）
            if (IsSynergy(GearType.Fighter, GearType.Balance))
            {
                if (input.JumpPressed)
                {
                    HasUsedAirAction = true;
                    mover.Jump();

                    // ダッシュジャンプ中、またはダッシュキー長押し中なら2段目もダッシュ慣性を維持！
                    if (IsDashJumping || input.DashHeld)
                    {
                        IsDashJumping = true;
                        if (CurrentAirDashSpeed <= 0f) CurrentAirDashSpeed = mover.DashSpeed;
                    }

                    return;
                }
                if (input.DashPressed)
                {
                    HasUsedAirAction = true;
                    stateMachine.ChangeState(player.AirDashState);
                    return;
                }
            }

            // ③ アーマー × バランス：空中8方向ブースト（※ダッシュジャンプ中は不可）
            if (!IsDashJumping && IsSynergy(GearType.Armor, GearType.Balance))
            {
                if (input.DashPressed || input.JumpPressed)
                {
                    HasUsedAirAction = true;
                    stateMachine.ChangeState(player.AirBoostState);
                    return;
                }
            }
        }

        // 可変ジャンプ制御
        if (!input.JumpHeld)
        {
            mover.CutJump();
        }
    }

    // 特定のギア組み合わせ判定
    private bool IsSynergy(GearType main, GearType sub)
    {
        if (gearManager == null || gearManager.CurrentMainGear == null || gearManager.CurrentSubGear == null) return false;
        return gearManager.CurrentMainGear.gearType == main && gearManager.CurrentSubGear.gearType == sub;
    }

    // 空中での移動物理制御（攻撃中・後隙中でも自由に移動＆左右振り向き可能）
    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        // 壁蹴り直後・被弾ノックバック中・急降下中・必殺技静止中・地上昇竜上昇中・ミニコンボ中は横速度上書きを防止
        if (mover.IsWallKickLocked || mover.IsKnockedBack || mover.IsDivingAttack || mover.IsActionFreezeActive || mover.IsShoryukenHorizontalLocked || mover.IsMiniComboActive) return;

        // ダッシュジャンプ中の空中制御
        if (IsDashJumping)
        {
            if (input.MoveInput != 0)
            {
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
            // 通常ジャンプ中の空中制御（攻撃中・後隙中問わず自由に振り向き＆移動）
            mover.SetVelocityX(input.MoveInput * mover.MoveSpeed);
            if (input.MoveInput != 0)
            {
                mover.FaceDirection(input.MoveInput);
            }
        }
    }
}