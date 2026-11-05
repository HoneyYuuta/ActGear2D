using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランス×バランス同名特化アビリティ「空中ホバー状態」を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 重力をゼロにして、W/A/S/Dやスティックによる8方向滑空飛行を可能にする
/// 2. 敵との接触ダメージを完全無効化し、体当たりオーラ（HoverAura）を展開
/// 3. ★トグル解除：空中で再度ジャンプボタンを押すか、時間切れでホバー終了
/// 4. ★ギア切り替え解除：メインやサブが切り替わったら即座にホバー解除
/// =========================================================================================
/// </summary>
public class PlayerHoverState : PlayerState
{
    private float maxHoverDuration = 2.5f; // 最大ホバー時間（秒）
    private float hoverTimer = 0f;

    private PlayerHealth playerHealth;
    private HoverAura hoverAura;
    private GearManager gearManager;

    public PlayerHoverState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input)
    {
        playerHealth = player.GetComponent<PlayerHealth>();
        hoverAura = player.GetComponentInChildren<HoverAura>();
        gearManager = player.GetComponent<GearManager>();
    }

    public override void Enter()
    {
        base.Enter();
        hoverTimer = maxHoverDuration;

        // 重力をゼロにして空中で滞空
        mover.StartHoverPhysics();

        // 接触ダメージを完全無効化
        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;

        // 体当たりオーラを展開
        if (hoverAura != null) hoverAura.ActivateAura();
    }

    public override void Exit()
    {
        base.Exit();

        mover.StopHoverPhysics();

        if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        if (hoverAura != null) hoverAura.DeactivateAura();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        hoverTimer -= Time.deltaTime;

        // 1. 着地したら地上ステートへ
        if (mover.IsGrounded)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 2. 壁ずり落ちに入ったら壁ずりステートへ
        if (mover.IsWallSliding)
        {
            stateMachine.ChangeState(player.WallSlideState);
            return;
        }

        // 3. ★ギアが切り替わったら（バランス×バランスでなくなったら）即時解除！
        if (!IsBalanceDoubleEquipped())
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // 4. ★トグル解除：もう一度ジャンプボタンを押す、または時間切れで解除！
        if (input.JumpPressed || hoverTimer <= 0f)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }
    }

    private bool IsBalanceDoubleEquipped()
    {
        if (gearManager == null || gearManager.CurrentMainGear == null || gearManager.CurrentSubGear == null) return false;
        return gearManager.CurrentMainGear.gearType == GearType.Balance && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        // 8方向移動
        Vector2 dir = new Vector2(input.MoveInput, input.VerticalInput);
        mover.HoverMove(dir);
    }
}