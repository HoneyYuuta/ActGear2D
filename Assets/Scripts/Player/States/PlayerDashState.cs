using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 地上ダッシュ状態を管理するステートクラス。
/// 
/// 主な担当機能：
/// 1. 通常ダッシュの持続時間管理とボタン離しでの即ブレーキ
/// 2. 各ギアのダッシュ攻撃分岐（バランス：ミラージュスラッシュ、ファイター：ダッシュブロー）
/// 3. アーマー×ファイター専用ロケットシールドタックルの制御
///    ・ダッシュ前タメを消滅させて即座にステップ発進
///    ・攻撃ボタン入力で一瞬の沈み込みタメ(0.08秒)からスーパーアーマー突進(22f)へ移行
///    ・突進中の敵弾消滅と敵のカチ上げ吹き飛ばし
/// =========================================================================================
/// </summary>
public class PlayerDashState : PlayerState
{
    [Header("ジャスト回避の受付時間（秒）")]
    [SerializeField] private float justEvadeWindow = 0.18f;

    [Header("アーマー×ファイター：シールドタックル調整")]
    [SerializeField] private float tackleStartupDelay = 0.08f;
    [SerializeField] private float tackleDuration = 0.22f;
    [SerializeField] private float tackleSpeed = 22f;
    [SerializeField] private int tackleDamage = 5;

    private float dashTimer;
    private float dashDir;
    private bool isLaunched;
    private GearManager gearManager;
    private PlayerHealth playerHealth;
    private SwordCombat swordCombat;
    private FighterCombat fighterCombat;
    private FighterCounter fighterCounter;
    private ArmorCombat armorCombat;

    private bool hasExecutedDashAttack = false;
    private bool isTackling = false;
    private bool isTackleStartup = false;
    private float tackleTimer = 0f;

    private int ramDamage = 4;
    private float ramHitCooldown = 0.25f;
    private float hitTimer = 0f;
    private System.Collections.Generic.HashSet<Collider2D> tackleHitEnemies = new System.Collections.Generic.HashSet<Collider2D>();

    // コンストラクタによる依存コンポーネントの初期化
    public PlayerDashState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
        : base(player, stateMachine, mover, input)
    {
        gearManager = player.GetComponent<GearManager>();
        playerHealth = player.GetComponent<PlayerHealth>();
    }

    // ダッシュ開始時のパラメータ初期化と発進判定
    public override void Enter()
    {
        base.Enter();
        dashTimer = mover.DashDuration;
        dashDir = mover.FacingDirection;
        isLaunched = false;
        hitTimer = 0f;
        hasExecutedDashAttack = false;
        isTackling = false;
        isTackleStartup = false;

        if (swordCombat == null) swordCombat = player.GetComponentInChildren<SwordCombat>();
        if (fighterCombat == null) fighterCombat = player.GetComponentInChildren<FighterCombat>();
        if (fighterCounter == null) fighterCounter = player.GetComponentInChildren<FighterCounter>(true);
        if (armorCombat == null) armorCombat = player.GetComponentInChildren<ArmorCombat>();

        // スロー待機中に新しくダッシュを開始した場合はスロー演出を解除してダッシュする
        if (fighterCounter != null && fighterCounter.IsInCounterWindow)
        {
            fighterCounter.CancelCounter();
        }
        else if (gearManager != null && gearManager.IsSynergy(GearType.Fighter, GearType.Fighter) && playerHealth != null)
        {
            playerHealth.TriggerJustEvadeWindow(justEvadeWindow);
        }

        if (gearManager != null && gearManager.IsSynergy(GearType.Armor, GearType.Balance))
        {
            mover.InitChargeDash();
            if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        }

        if (gearManager != null && gearManager.IsSynergy(GearType.Armor, GearType.Fighter))
        {
            isLaunched = true;
            mover.SetIsDashing(true);
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.Dash);
        }
        else
        {
            mover.PrepareDash(onDashLaunched: () =>
            {
                isLaunched = true;
                mover.SetIsDashing(true);
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.Dash);
            });
        }
    }

    // ダッシュ終了時のフラグ解除と後始末
    public override void Exit()
    {
        base.Exit();
        mover.SetIsDashing(false);
        EndTackle();

        if (hasExecutedDashAttack && mover.LockCustomHorizontal)
        {
            if (fighterCombat != null && fighterCombat.IsAttacking) fighterCombat.CancelAttack(resetCharge: false);
            else mover.EndCustomPhysics(mover.IsGrounded);
        }

        if (playerHealth != null)
        {
            playerHealth.IsContactDamageImmune = false;
            playerHealth.CancelJustEvadeWindow();
            playerHealth.IsSuperArmor = false;
        }

        if (swordCombat != null)
        {
            swordCombat.FinishMirageSlash();
        }
    }

    // ダッシュ中の入力検知、攻撃派生、時間管理を行う更新ループ
    public override void LogicUpdate()
    {
        base.LogicUpdate();

        if (!isLaunched) return;

        // 被弾ノックバック発生時はダッシュ・ダッシュ攻撃を中断して空中へ移行
        if (mover.IsKnockedBack)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        // ジャスト回避成立・カウンター中はダッシュ状態を即座に抜けてダッシュ攻撃誤爆を防ぐ
        if (fighterCounter != null && fighterCounter.IsInCounterOrExecuting)
        {
            stateMachine.ChangeState(mover.IsGrounded ? (PlayerState)player.GroundedState : player.AirborneState);
            return;
        }

        if (isTackling)
        {
            tackleTimer -= Time.deltaTime;

            if (isTackleStartup && tackleTimer <= 0f)
            {
                isTackleStartup = false;
                tackleTimer = tackleDuration;
                mover.transform.localScale = new Vector3(dashDir, 1f, 1f);
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ShieldTackle);
            }
            else if (!isTackleStartup && tackleTimer <= 0f)
            {
                EndTackle();
                stateMachine.ChangeState(player.GroundedState);
                return;
            }

            return;
        }

        if (hitTimer > 0f) hitTimer -= Time.deltaTime;

        bool isExecutingDashAttack = hasExecutedDashAttack &&
                                     ((swordCombat != null && swordCombat.IsAttacking) ||
                                      (fighterCombat != null && fighterCombat.IsAttacking));

        // ダッシュ攻撃の持続中はボタン離し・ジャンプ・時間切れ・反転を無視して出し切る
        if (isExecutingDashAttack)
        {
            if (gearManager == null || !gearManager.IsSynergy(GearType.Armor, GearType.Balance)) dashTimer -= Time.deltaTime;
            return;
        }

        // ダッシュ中にチャージ技など通常攻撃が始まった場合は即座にダッシュを終了して技へ移行
        bool isMainAttackStarted = (swordCombat != null && swordCombat.IsAttacking) ||
                                   (fighterCombat != null && fighterCombat.IsAttacking);
        if (isMainAttackStarted)
        {
            stateMachine.ChangeState(mover.IsGrounded ? (PlayerState)player.GroundedState : player.AirborneState);
            return;
        }

        if (input.AttackPressed)
        {
            if (playerHealth != null)
            {
                playerHealth.CancelJustEvadeWindow();
            }

            bool isSubFighter = gearManager != null && gearManager.IsSubFighter;

            if (isSubFighter)
            {
                if (!hasExecutedDashAttack)
                {
                    hasExecutedDashAttack = true;

                    if (gearManager.CurrentMainGear.gearType == GearType.Balance)
                    {
                        if (swordCombat == null) swordCombat = player.GetComponentInChildren<SwordCombat>();
                        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;
                        if (swordCombat != null) swordCombat.PerformMirageSlash();
                        return;
                    }
                    else if (gearManager.CurrentMainGear.gearType == GearType.Fighter)
                    {
                        if (fighterCombat == null) fighterCombat = player.GetComponentInChildren<FighterCombat>();
                        if (fighterCombat != null) fighterCombat.PerformFighterDashAttack();
                        return;
                    }
                    else if (gearManager.CurrentMainGear.gearType == GearType.Armor)
                    {
                        StartShieldTackle();
                        return;
                    }
                }
            }
            else
            {
                stateMachine.ChangeState(player.GroundedState);
                return;
            }
        }

        if (input.JumpPressed)
        {
            float jumpSpeed = gearManager != null && gearManager.IsSynergy(GearType.Armor, GearType.Balance) ? mover.CurrentChargeDashSpeed : mover.DashSpeed;

            mover.Jump(onJumpLaunched: () =>
            {
                player.AirborneState.CurrentAirDashSpeed = jumpSpeed;
                player.AirborneState.IsDashJumping = true;
                stateMachine.ChangeState(player.AirborneState);
            });
            return;
        }

        if (!mover.IsGrounded)
        {
            stateMachine.ChangeState(player.AirborneState);
            return;
        }

        if (!input.DashHeld)
        {
            stateMachine.ChangeState(player.GroundedState);
            return;
        }

        if (gearManager == null || !gearManager.IsSynergy(GearType.Armor, GearType.Balance))
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
            {
                stateMachine.ChangeState(player.GroundedState);
                return;
            }
        }

        if (input.MoveInput != 0 && Mathf.Sign(input.MoveInput) != dashDir)
        {
            dashDir = Mathf.Sign(input.MoveInput);
            mover.FaceDirection(dashDir);
        }
    }

    // ダッシュおよびタックル突進中の物理速度計算と衝突判定
    public override void PhysicsUpdate()
    {
        base.PhysicsUpdate();

        if (!isLaunched) return;

        if (isTackling)
        {
            if (isTackleStartup)
            {
                mover.SetVelocityX(0f);
            }
            else
            {
                mover.SetVelocityX(dashDir * tackleSpeed);
                CheckTackleCollisions(dashDir);
            }
            return;
        }

        if (mover.LockCustomHorizontal) return;

        if (gearManager != null && gearManager.IsSynergy(GearType.Armor, GearType.Balance))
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

    // シールドタックルの予備動作とスーパーアーマーを開始する
    private void StartShieldTackle()
    {
        isTackling = true;
        isTackleStartup = true;
        tackleTimer = tackleStartupDelay;
        tackleHitEnemies.Clear();

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ShieldTackleCharge);

        // ガトリングの射撃を確実に停止させる
        if (armorCombat != null)
        {
            armorCombat.PlayTackleAnimation();
        }

        if (playerHealth != null)
        {
            playerHealth.IsSuperArmor = true;
            playerHealth.IsContactDamageImmune = true;
        }

        Transform root = mover.transform;
        root.DOKill(complete: true);
        root.DOScale(new Vector3(1.25f * dashDir, 0.75f, 1f), tackleStartupDelay).SetEase(Ease.OutQuad);
    }

    // タックル突進判定（判定位置を目の前に適正化、多段ヒット・ゾンビ化防止、自然な物理カチ上げ）
    private void CheckTackleCollisions(float dir)
    {
        // 判定サークルをプレイヤー前面ジャスト（中心0.35m、半径0.45m）に適正化
        Vector3 checkPos = mover.transform.position + new Vector3(dir * 0.35f, 0f, 0f);
        Collider2D[] hits = Physics2D.OverlapCircleAll(checkPos, 0.45f);

        foreach (var col in hits)
        {
            var enemyBullet = col.GetComponent<EnemyBullet>();
            if (enemyBullet != null)
            {
                Object.Destroy(enemyBullet.gameObject);
                continue;
            }

            // 同一タックルでの多段ヒット防止
            if (tackleHitEnemies.Contains(col)) continue;

            // 敵キャラクターへのヒット（雑魚・ボス問わずEnemyBaseで共通処理）
            var enemy = col.GetComponent<EnemyBase>();
            if (enemy != null)
            {
                tackleHitEnemies.Add(col);
                Vector2 effectPos = col.ClosestPoint(checkPos);
                // シールドタックルは盾破壊属性で正面の盾を吹き飛ばす
                enemy.TakeDamage(tackleDamage, hitStop: 0.12f, ignoreInvincible: true, -1f, mover.transform.position, AttackProperty.GuardBreak, effectPos);
                // カチ上げ可能な雑魚敵（DummyEnemyや歩行敵など）なら物理初速で吹っ飛ばす
                if (enemy.CanBeLaunched && enemy.CurrentHp > 0)
                {
                    var enemyRb = enemy.GetComponent<Rigidbody2D>();
                    if (enemyRb != null)
                    {
                        enemyRb.linearVelocity = new Vector2(dir * 16f, 8f);
                    }
                }
                continue;
            }

        }
    }

    // タックル終了時のパラメータ初期化
    private void EndTackle()
    {
        bool wasTackling = isTackling;
        isTackling = false;
        isTackleStartup = false;
        tackleTimer = 0f;
        tackleHitEnemies.Clear();

        if (wasTackling && armorCombat != null)
        {
            armorCombat.CancelAttack();
        }

        if (wasTackling && playerHealth != null)
        {
            playerHealth.IsSuperArmor = false;
            playerHealth.IsContactDamageImmune = false;
        }

        mover.transform.localScale = new Vector3(dashDir, 1f, 1f);
    }

    // 最高速突進時の敵への体当たり衝突判定（すべてのEnemyBase継承に対応）
    private void CheckRamCollision(float dir)
    {
        if (hitTimer > 0f) return;

        Vector3 checkPos = mover.transform.position + new Vector3(dir * 0.6f, 0f, 0f);
        Collider2D[] hits = Physics2D.OverlapCircleAll(checkPos, 0.7f);

        foreach (var col in hits)
        {
            var enemy = col.GetComponent<EnemyBase>();
            if (enemy != null)
            {
                Vector2 effectPos = col.ClosestPoint(checkPos);
                // アーマー×バランスの最高速突進体当たりは盾破壊属性
                enemy.TakeDamage(ramDamage, hitStop: 0.08f, ignoreInvincible: true, -1f, mover.transform.position, AttackProperty.GuardBreak, effectPos); hitTimer = ramHitCooldown;
                return;
            }
        }
    }

}