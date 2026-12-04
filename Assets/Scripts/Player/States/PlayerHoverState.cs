using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランス×バランス同名特化アビリティ「空中ホバー状態」を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 重力ゼロでの8方向滑空飛行
/// 2. 敵との接触ダメージ完全無効化および体当たりオーラ展開
/// 3. 被弾時（敵弾等）の即時中断・通常空中への復帰
/// 4. トグル解除（ジャンプ再入力・時間切れ）およびギア切り替え解除
/// =========================================================================================
/// </summary>
public class PlayerHoverState : PlayerState
{
    private float maxHoverDuration = 2.5f;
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

    // ホバー開始処理
    public override void Enter()
    {
        base.Enter();
        hoverTimer = maxHoverDuration;

        mover.StartHoverPhysics();

        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;
        if (hoverAura != null) hoverAura.ActivateAura();
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.HoverStart);
    }

    // ホバー終了処理
    public override void Exit()
    {
        base.Exit();

        mover.StopHoverPhysics();

        if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        if (hoverAura != null) hoverAura.DeactivateAura();
    }

    // 毎フレームの状態遷移および入力検知
    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 敵の弾などに被弾した場合はホバーを中断して通常空中に戻る
        if (mover.IsInRecovery)
        {
            player.AirborneState.IsDashJumping = false;
            player.AirborneState.CurrentAirDashSpeed = 0f;
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        hoverTimer -= Time.deltaTime;

        // 接地判定
        if (mover.IsGrounded)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 壁ずり判定
        if (mover.IsWallSliding)
        {
            stateMachine.ChangeState(player.WallSlideState);
            return;
        }

        // ギア切り替えによる解除判定
        if (!IsBalanceDoubleEquipped())
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // ジャンプ再入力または時間切れによるトグル解除
        if (input.JumpPressed || hoverTimer <= 0f)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }
    }

    // バランス×バランス装備判定
    private bool IsBalanceDoubleEquipped()
    {
        if (gearManager == null || gearManager.CurrentMainGear == null || gearManager.CurrentSubGear == null) return false;
        return gearManager.CurrentMainGear.gearType == GearType.Balance && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }

    // 8方向移動物理更新
    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        if (mover.IsInRecovery) return;

        Vector2 dir = new Vector2(input.MoveInput, input.VerticalInput);
        mover.HoverMove(dir);
    }
}