using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 地上状態（待機・歩き）を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 左右の通常移動物理の適用
/// 2. 地面から離れた際の空中ステート(Airborne)への遷移
/// 3. ★サブファイター限定・後隙ダッシュキャンセル：
///    mover.CanDashCancelを直接監視し、振りの最中はガード、後隙に入った瞬間だけ確実にダッシュキャンセル！
/// =========================================================================================
/// </summary>
public class PlayerGroundedState : PlayerState
{
    private GearManager gearManager;

    public PlayerGroundedState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input)
    {
        gearManager = player.GetComponent<GearManager>();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (mover.IsPreparingAction) return;

        // --- 攻撃の後隙（硬直中）の判定 ---
        if (mover.IsInRecovery)
        {
            // ★超シンプル＆確実な判定：
            // 「振りが終わって後隙に入っている（mover.CanDashCancel）」かつ「サブがファイター」ならダッシュでキャンセル！
            if (mover.CanDashCancel && gearManager != null && gearManager.IsSubFighter && input.DashPressed)
            {
                CancelCurrentAttacks();
                stateMachine.ChangeState(player.DashState);
                return;
            }

            // 振りの最中や、サブがファイターでない時はキャンセルさせない
            return;
        }

        // 1. 地面から離れたら空中ステートへ
        if (!mover.IsGrounded)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // 2. 通常のダッシュ入力
        if (input.DashPressed)
        {
            stateMachine.ChangeState(player.DashState);
            return;
        }

        // 3. 通常のジャンプ入力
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

    private void CancelCurrentAttacks()
    {
        mover.CancelRecovery();

        var sword = player.GetComponentInChildren<SwordCombat>();
        if (sword != null) sword.CancelAttack();

        var fighter = player.GetComponentInChildren<FighterCombat>();
        if (fighter != null) fighter.CancelAttack();

        var armor = player.GetComponentInChildren<ArmorCombat>();
        if (armor != null) armor.CancelAttack();
    }
}