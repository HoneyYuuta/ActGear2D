using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマー×バランス装備時の「空中8方向ブースト状態」を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 発動時の一瞬の空中静止タメ動作
/// 2. 入力された8方向への急激な加速突進
/// 3. 被弾時の即時中断・ブースト慣性消去・通常空中への強制復帰
/// 4. 正常終了後のダッシュジャンプ慣性への移行
/// =========================================================================================
/// </summary>
public class PlayerAirBoostState : PlayerState
{
    private float timer = 0f;
    private bool isBoosting = false;
    private Vector2 boostDirection = Vector2.right;

    public PlayerAirBoostState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    // ブースト開始と方向決定
    public override void Enter()
    {
        base.Enter();
        timer = mover.AirBoostFreezeDuration;
        isBoosting = false;

        float h = input.MoveInput;
        float v = input.VerticalInput;
        if (Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f)
        {
            boostDirection = new Vector2(h != 0 ? Mathf.Sign(h) : 0, v != 0 ? Mathf.Sign(v) : 0).normalized;
        }
        else
        {
            boostDirection = new Vector2(mover.FacingDirection, 0f);
        }

        mover.StartHoverPhysics();
    }

    // ブースト終了による重力復帰
    public override void Exit()
    {
        base.Exit();
        mover.StopHoverPhysics();
    }

    // 更新ループと被弾中断制御
    public override void LogicUpdate()
    {
        base.LogicUpdate();

        // 被弾時はブースト慣性を完全に消去して即座に通常空中へ戻る
        if (mover.IsInRecovery)
        {
            player.AirborneState.IsDashJumping = false;
            player.AirborneState.CurrentAirDashSpeed = 0f;
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        if (input.AttackPressed || input.AttackHeld)
        {
            if (Mathf.Abs(boostDirection.x) > 0.1f)
            {
                player.AirborneState.IsDashJumping = true;
                player.AirborneState.CurrentAirDashSpeed = mover.AirBoostSpeed;
            }
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        timer -= Time.deltaTime;

        // タメ終了後のブースト加速開始
        if (!isBoosting && timer <= 0f)
        {
            isBoosting = true;
            timer = mover.AirBoostDuration;
            if (boostDirection.x != 0) mover.FaceDirection(boostDirection.x);
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.AirBoost);
        }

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

        // ブースト時間終了後の空中制御復帰
        if (isBoosting && timer <= 0f)
        {
            if (Mathf.Abs(boostDirection.x) > 0.1f)
            {
                player.AirborneState.IsDashJumping = true;
                player.AirborneState.CurrentAirDashSpeed = mover.DashSpeed;
            }
            stateMachine.ChangeState(player.AirborneState);
            return;
        }
    }

    // ブースト速度の物理適用
    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        if (mover.IsInRecovery) return;

        if (isBoosting)
        {
            mover.ApplyBoostVelocity(boostDirection * mover.AirBoostSpeed);
        }
    }
}