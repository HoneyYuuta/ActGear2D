using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 地上ダッシュ状態を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 通常ダッシュの持続時間管理とボタン離しでの即ブレーキ
/// 2. アーマー×バランス特殊突進：長押しで徐々に加速（最高26f）
/// 3. 最高速判定（85%以上）：【接触無敵ON】＆【触れた敵に大ダメージ激突！】
/// 4. ★超速度引き継ぎジャンプ：
///    ジャンプした瞬間の猛烈な突進スピードを、そのまま空中ステートへバトンタッチ！
/// =========================================================================================
/// </summary>
public class PlayerDashState : PlayerState
{
    private float dashTimer;
    private float dashDir;
    private bool isLaunched;
    private GearManager gearManager;
    private PlayerHealth playerHealth;

    private int ramDamage = 4;
    private float ramHitCooldown = 0.25f;
    private float hitTimer = 0f;

    public PlayerDashState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input)
    {
        gearManager = player.GetComponent<GearManager>();
        playerHealth = player.GetComponent<PlayerHealth>();
    }

    public override void Enter()
    {
        base.Enter();
        dashTimer = mover.DashDuration;
        dashDir = mover.FacingDirection;
        isLaunched = false;
        hitTimer = 0f;

        if (IsArmorBalance())
        {
            mover.InitChargeDash();
            if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        }

        mover.PrepareDash(onDashLaunched: () =>
        {
            isLaunched = true;
            mover.SetIsDashing(true);
        });
    }

    public override void Exit()
    {
        base.Exit();
        mover.SetIsDashing(false);

        if (playerHealth != null)
        {
            playerHealth.IsContactDamageImmune = false;
        }
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (!isLaunched) return;

        if (hitTimer > 0f) hitTimer -= Time.deltaTime;

        // 1. ダッシュジャンプ（突進の猛スピードをそのまま空中にバトンタッチ！）
        if (input.JumpPressed)
        {
            // アーマー×バランスなら、その瞬間の突進加速スピード（最大26f！）を引き継ぐ！
            float jumpSpeed = IsArmorBalance() ? mover.CurrentChargeDashSpeed : mover.DashSpeed;

            mover.Jump(onJumpLaunched: () =>
            {
                player.AirborneState.CurrentAirDashSpeed = jumpSpeed; // ★速度を渡す！
                player.AirborneState.IsDashJumping = true;
                stateMachine.ChangeState(player.AirborneState);
            });
            return;
        }

        // 2. ボタン離し、または地面から離れたら終了
        if (!input.DashHeld || !mover.IsGrounded)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        // 3. 通常ダッシュは時間切れで終了（アーマー×バランスは長押し中ずっと突進！）
        if (!IsArmorBalance())
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
            {
                stateMachine.ChangeState(player.GroundedState);
                return;
            }
        }

        // 向きの反転
        if (input.MoveInput != 0 && Mathf.Sign(input.MoveInput) != dashDir)
        {
            dashDir = Mathf.Sign(input.MoveInput);
            mover.FaceDirection(dashDir);
        }
    }

    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        if (!isLaunched) return;

        if (IsArmorBalance())
        {
            mover.AccelerateChargeDash(Time.fixedDeltaTime, dashDir);

            bool isTopSpeed = mover.CurrentChargeDashSpeed >= (mover.ChargeDashMaxSpeed * 0.85f);

            if (playerHealth != null)
            {
                playerHealth.IsContactDamageImmune = isTopSpeed;
            }

            if (isTopSpeed)
            {
                CheckRamCollision(dashDir);
            }
        }
        else
        {
            mover.SetVelocityX(dashDir * mover.DashSpeed);
        }
    }

    private void CheckRamCollision(float dir)
    {
        if (hitTimer > 0f) return;

        Vector3 checkPos = mover.transform.position + new Vector3(dir * 0.6f, 0f, 0f);
        Collider2D[] hits = Physics2D.OverlapCircleAll(checkPos, 0.7f);

        foreach (var col in hits)
        {
            var enemy = col.GetComponent<DummyEnemy>();
            if (enemy != null)
            {
                enemy.TakeDamage(ramDamage, hitStop: 0.08f);
                hitTimer = ramHitCooldown;
                return;
            }

            var boss = col.GetComponent<SimpleBoss>();
            if (boss != null)
            {
                boss.TakeDamage(ramDamage, hitStop: 0.08f);
                hitTimer = ramHitCooldown;
            }
        }
    }

    private bool IsArmorBalance()
    {
        if (gearManager == null || gearManager.CurrentMainGear == null || gearManager.CurrentSubGear == null) return false;
        return gearManager.CurrentMainGear.gearType == GearType.Armor && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }
}