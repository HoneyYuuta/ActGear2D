using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 地上ダッシュ状態を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 通常ダッシュの持続時間管理とボタン離しでの即ブレーキ
/// 2. ★ファイター×ファイター同名特化『ジャストステップ』：
///    ステップ開始から【0.10秒間のみ】ジャスト回避受付フラグ(IsJustEvadeWindowActive)をONにする！
/// 3. ★ダッシュ攻撃時：ダッシュ攻撃を入力したまさにその瞬間に、ジャスト回避判定を即時消滅！
/// 4. 各ギアのダッシュ攻撃分岐（バランス：ミラージュスラッシュ、ファイター：ダッシュブロー）
/// =========================================================================================
/// </summary>
public class PlayerDashState : PlayerState
{
    private float dashTimer;
    private float dashDir;
    private bool isLaunched;
    private GearManager gearManager;
    private PlayerHealth playerHealth;
    private SwordCombat swordCombat;
    private FighterCombat fighterCombat;

    // ★ジャスト回避のシビアな受付時間（秒）
    private float justEvadeWindow = 0.10f;
    private float stepElapsedTime = 0f;

    private int ramDamage = 4;
    private float ramHitCooldown = 0.25f;
    private float hitTimer = 0f;
    private bool hasExecutedDashAttack = false;

    public PlayerDashState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input)
    {
        gearManager = player.GetComponent<GearManager>();
        playerHealth = player.GetComponent<PlayerHealth>();
        swordCombat = player.GetComponentInChildren<SwordCombat>();
        fighterCombat = player.GetComponentInChildren<FighterCombat>();
    }

    public override void Enter()
    {
        base.Enter();
        dashTimer = mover.DashDuration;
        dashDir = mover.FacingDirection;
        isLaunched = false;
        hitTimer = 0f;
        hasExecutedDashAttack = false;
        stepElapsedTime = 0f;

        if (swordCombat == null) swordCombat = player.GetComponentInChildren<SwordCombat>();
        if (fighterCombat == null) fighterCombat = player.GetComponentInChildren<FighterCombat>();

        // ★ファイター×ファイター同名特化なら、ステップ開始時に「ジャスト回避受付」をON！
        if (IsFighterFighter() && playerHealth != null)
        {
            playerHealth.IsJustEvadeWindowActive = true;
        }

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

        // ダッシュ終了時は確実に無敵とジャスト受付をOFF
        if (playerHealth != null)
        {
            playerHealth.IsContactDamageImmune = false;
            playerHealth.IsJustEvadeWindowActive = false;
        }

        if (swordCombat != null)
        {
            swordCombat.FinishMirageSlash();
        }
    }

    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (!isLaunched) return;

        // ★ステップ開始からの時間を計測し、0.10秒を過ぎたらジャスト回避受付を消去！
        stepElapsedTime += Time.deltaTime;
        if (stepElapsedTime >= justEvadeWindow && playerHealth != null)
        {
            playerHealth.IsJustEvadeWindowActive = false;
        }

        if (hitTimer > 0f) hitTimer -= Time.deltaTime;

        // =============================================================================
        // ★ダッシュ中の攻撃入力処理
        // =============================================================================
        if (input.AttackPressed)
        {
            // ★超重要仕様：ダッシュ攻撃を入力した瞬間、ジャスト回避判定は即座に消滅！！
            if (playerHealth != null)
            {
                playerHealth.IsJustEvadeWindowActive = false;
            }

            bool isSubFighter = gearManager != null && gearManager.IsSubFighter;

            if (isSubFighter)
            {
                if (!hasExecutedDashAttack)
                {
                    hasExecutedDashAttack = true;

                    // ① バランス×ファイター：すり抜け無敵ダッシュ斬り！
                    if (gearManager.CurrentMainGear.gearType == GearType.Balance)
                    {
                        if (swordCombat == null) swordCombat = player.GetComponentInChildren<SwordCombat>();
                        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;
                        if (swordCombat != null) swordCombat.PerformMirageSlash();
                    }
                    // ② ファイター×ファイター：ファイター専用ダッシュブロー！
                    else if (gearManager.CurrentMainGear.gearType == GearType.Fighter)
                    {
                        if (fighterCombat == null) fighterCombat = player.GetComponentInChildren<FighterCombat>();
                        if (fighterCombat != null) fighterCombat.PerformFighterDashAttack();
                    }
                }
            }
            else
            {
                stateMachine.ChangeState(player.GroundedState);
                return;
            }
        }

        // 1. ダッシュジャンプ
        if (input.JumpPressed)
        {
            float jumpSpeed = IsArmorBalance() ? mover.CurrentChargeDashSpeed : mover.DashSpeed;

            mover.Jump(onJumpLaunched: () =>
            {
                player.AirborneState.CurrentAirDashSpeed = jumpSpeed;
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

        // 3. 通常ダッシュの時間切れ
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
            if (playerHealth != null) playerHealth.IsContactDamageImmune = isTopSpeed;

            if (isTopSpeed) CheckRamCollision(dashDir);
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

    private bool IsFighterFighter()
    {
        if (gearManager == null || gearManager.CurrentMainGear == null || gearManager.CurrentSubGear == null) return false;
        return gearManager.CurrentMainGear.gearType == GearType.Fighter && gearManager.CurrentSubGear.gearType == GearType.Fighter;
    }
}