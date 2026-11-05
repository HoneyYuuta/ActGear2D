using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマー×バランス装備時の「空中8方向ブースト状態」を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 発動時に空中で一瞬ピタッと静止（PlayerMoverのAirBoostFreezeDuration秒・インスペクター調整可能）
/// 2. 入力された8方向へ向けて、PlayerMoverのAirBoostSpeedで急激に加速！
/// 3. 終了後はダッシュジャンプ状態へ移行
/// =========================================================================================
/// </summary>
public class PlayerAirBoostState : PlayerState
{
    private float timer = 0f;
    private bool isBoosting = false;
    private Vector2 boostDirection = Vector2.right;

    public PlayerAirBoostState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input) { }

    public override void Enter()
    {
        base.Enter();
        // ★インスペクターで設定した静止タメ時間を反映！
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

        // フェーズ1：空中で一瞬ピタッと完全静止（無重力）
        mover.StartHoverPhysics();
    }

    public override void Exit()
    {
        base.Exit();
        mover.StopHoverPhysics();
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        timer -= Time.deltaTime;

        // フェーズ1終了：静止から急加速開始！
        if (!isBoosting && timer <= 0f)
        {
            isBoosting = true;
            // ★インスペクターで設定したブースト持続時間を反映！
            timer = mover.AirBoostDuration;
            if (boostDirection.x != 0) mover.FaceDirection(boostDirection.x);
        }

        if (mover.IsGrounded)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        if (mover.IsWallSliding)
        {
            stateMachine.ChangeState(player.WallSlideState);
            return;
        }

        if (isBoosting && timer <= 0f)
        {
            if (Mathf.Abs(boostDirection.x) > 0.1f)
            {
                player.AirborneState.IsDashJumping = true;
            }
            stateMachine.ChangeState(player.AirborneState);
            return;
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        if (isBoosting)
        {
            // ★インスペクターで設定したブースト速度を適用！
            mover.ApplyBoostVelocity(boostDirection * mover.AirBoostSpeed);
        }
    }
}