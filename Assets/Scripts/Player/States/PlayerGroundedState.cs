using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 地上状態（待機・歩き）を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 左右の通常移動物理の適用
/// 2. 地面から離れた際の空中ステート(Airborne)への遷移
/// 3. ★サブファイター特権「完全自由ダッシュキャンセル」：
///    攻撃モーション中・後隙中を問わず、サブがファイターならダッシュボタンで即座に攻撃を中断してステップへ突入！
/// 4. サブが他ギアの場合は、硬直が解けるまでダッシュをガードする
/// =========================================================================================
/// </summary>
public class PlayerGroundedState : PlayerState
{
    private GearManager gearManager;

    // 依存コンポーネントの参照を取得するコンストラクタ
    public PlayerGroundedState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input)
    {
        gearManager = player.GetComponent<GearManager>();
    }

    // 毎フレームの入力検知とステート遷移判定
    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (mover.IsPreparingAction) return;

        // サブがファイターなら、攻撃中・後隙中問わず「完全自由ダッシュキャンセル」が可能
        if (gearManager != null && gearManager.IsSubFighter && input.DashPressed)
        {
            CancelCurrentAttacks();
            stateMachine.ChangeState(player.DashState);
            return;
        }

        // サブがファイター以外の場合、硬直中はダッシュもジャンプも不可
        if (mover.IsInRecovery) return;

        // 地面から離れたら空中ステートへ移行
        if (!mover.IsGrounded)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // 通常のダッシュ入力
        if (input.DashPressed)
        {
            CancelCurrentAttacks();
            stateMachine.ChangeState(player.DashState);
            return;
        }

        // 通常のジャンプ入力
        if (input.JumpPressed)
        {
            mover.Jump(onJumpLaunched: () =>
            {
                stateMachine.ChangeState(player.AirborneState);
            });
            return;
        }
    }

    // 地上での移動物理更新
    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();
        mover.Move(input.MoveInput);
    }

    // 攻撃状態を即座にリセットして硬直を解除する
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