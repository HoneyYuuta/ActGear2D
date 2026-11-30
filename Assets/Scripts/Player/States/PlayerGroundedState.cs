using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 地上状態（待機・歩行）を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 左右の通常移動物理の適用
/// 2. 地面から離れた際の空中ステートへの遷移
/// 3. サブファイター特権「完全自由ダッシュキャンセル」（チャージ状態を保持したまま即ステップ移行）
/// 4. ダッシュ移行時のチャージ保持処理（チャージ消去の防止）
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

    // 地上ステート進入時（着地時）：攻撃中や後隙中なら滑らず即座にピタッと静止
    public override void Enter()
    {
        base.Enter();

        var sword = player.GetComponentInChildren<SwordCombat>();
        var fighter = player.GetComponentInChildren<FighterCombat>();
        var armor = player.GetComponentInChildren<ArmorCombat>();
        bool isAttacking = (sword != null && sword.IsAttacking) ||
                           (fighter != null && fighter.IsAttacking) ||
                           (armor != null && armor.IsFiring);

        if (isAttacking || mover.IsInRecovery)
        {
            mover.SetVelocityX(0f);
        }
    }

    // 地上での入力検知とステート遷移
    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 被弾ノックバック時は攻撃中や硬直中でも即座に中断して斜め上へ吹っ飛ぶ
        if (mover.IsKnockedBack)
        {
            CancelCurrentAttacks(resetCharge: false);
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        if (mover.IsPreparingAction) return;

        // サブファイター時は攻撃硬直をキャンセルして即座にダッシュ（チャージは保持）
        if (gearManager != null && gearManager.IsSubFighter && input.DashPressed)
        {
            CancelCurrentAttacks(resetCharge: false);
            stateMachine.ChangeState(player.DashState);
            return;
        }

        // 攻撃中判定を取得し、ジャンプや通常ダッシュを確実にブロック
        var sword = player.GetComponentInChildren<SwordCombat>();
        var fighter = player.GetComponentInChildren<FighterCombat>();
        var armor = player.GetComponentInChildren<ArmorCombat>();
        bool isAttacking = (sword != null && sword.IsAttacking) ||
                           (fighter != null && fighter.IsAttacking) ||
                           (armor != null && armor.IsFiring);

        // サブファイター以外の通常ダッシュ、およびジャンプは攻撃中・硬直中は不可
        if (isAttacking || mover.IsInRecovery) return;

        // 地面から離れたら空中ステートへ移行
        if (!mover.IsGrounded)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // 通常ダッシュ入力（チャージは消さずに保持）
        if (input.DashPressed)
        {
            CancelCurrentAttacks(resetCharge: false);
            stateMachine.ChangeState(player.DashState);
            return;
        }

        // 通常のジャンプ入力（ダッシュボタン長押し中ならその場から即ダッシュジャンプ！）
        if (input.JumpPressed)
        {
            bool isDashJump = input.DashHeld;

            mover.Jump(onJumpLaunched: () =>
            {
                if (isDashJump)
                {
                    player.AirborneState.IsDashJumping = true;
                    player.AirborneState.CurrentAirDashSpeed = mover.DashSpeed;

                    // 左右キーが入っていればその方向へ最高速、ニュートラルなら垂直ダッシュジャンプ
                    if (input.MoveInput != 0)
                    {
                        mover.SetVelocityX(Mathf.Sign(input.MoveInput) * mover.DashSpeed);
                        mover.FaceDirection(input.MoveInput);
                    }
                    else
                    {
                        mover.SetVelocityX(0f);
                    }
                }

                stateMachine.ChangeState(player.AirborneState);
            });
            return;
        }
    }

    // 地上移動物理の更新（ガトリング含む全攻撃中・硬直中は地上で絶対に足を止める）
    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        // 被弾ノックバック中・昇竜拳の上昇中・一閃や必殺技静止中・ミニコンボ中は横速度の上書きをスキップ
        if (mover.IsKnockedBack || mover.IsShoryukenAscending || mover.IsActionFreezeActive || mover.IsMiniComboActive) return;

        var sword = player.GetComponentInChildren<SwordCombat>();
        var fighter = player.GetComponentInChildren<FighterCombat>();
        var armor = player.GetComponentInChildren<ArmorCombat>();
        bool isAttacking = (sword != null && sword.IsAttacking) ||
                           (fighter != null && fighter.IsAttacking) ||
                           (armor != null && armor.IsFiring);

        // ガトリング射撃中、近接攻撃中、硬直中は地上移動を完全にブロック
        if (isAttacking || mover.IsInRecovery)
        {
            mover.SetVelocityX(0f);
            return;
        }

        mover.Move(input.MoveInput);
    }

    // 攻撃モーションのみを中断し、チャージ保持を選択可能にする
    private void CancelCurrentAttacks(bool resetCharge = true)
    {
        mover.CancelRecovery();

        var sword = player.GetComponentInChildren<SwordCombat>();
        if (sword != null) sword.CancelAttack(resetCharge);

        var fighter = player.GetComponentInChildren<FighterCombat>();
        if (fighter != null) fighter.CancelAttack(resetCharge);

        var armor = player.GetComponentInChildren<ArmorCombat>();
        if (armor != null) armor.CancelAttack();
    }
}