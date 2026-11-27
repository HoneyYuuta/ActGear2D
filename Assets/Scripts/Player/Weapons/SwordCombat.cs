using UnityEngine;
using DG.Tweening;

[System.Serializable]
public class AttackActionData
{
    [Tooltip("敵に与えるダメージ")]
    public int damage = 1;
    [Tooltip("技全体の拘束時間（秒）")]
    public float actionDuration = 0.25f;
    [Tooltip("足を止める硬直にするか")]
    public bool lockMovement = false;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのメイン武器「セイバー（剣）」のコンボ・チャージ技・ダッシュ攻撃を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 通常3段コンボの先行入力および後隙制御
/// 2. チャージ攻撃（Lv1弾消し斬り上げ、Lv2巨大一閃、Lv3地走り衝撃波）
/// 3. ダッシュ中チャージ維持およびダッシュチャージ攻撃解放
/// 4. 空中攻撃時の落下カクつき解消（接地時のみDOPunchPositionを実行）
/// 5. バランス×ファイター専用ダッシュ攻撃『ミラージュ・スラッシュ』
/// =========================================================================================
/// </summary>
public class SwordCombat : MonoBehaviour
{
    [Header("当たり判定パーツ")]
    [SerializeField] private AttackHitbox hitbox;

    [Header("【通常3段コンボ調整】ダメージ / 後隙時間")]
    [SerializeField] private AttackActionData slash1 = new AttackActionData { damage = 1, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private AttackActionData slash2 = new AttackActionData { damage = 1, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private AttackActionData slash3 = new AttackActionData { damage = 2, actionDuration = 0.45f, lockMovement = true };

    [Header("【チャージ技調整】")]
    [SerializeField] private AttackActionData semiCharge = new AttackActionData { damage = 2, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private AttackActionData fullCharge = new AttackActionData { damage = 4, actionDuration = 0.45f, lockMovement = true };
    [SerializeField] private AttackActionData strongCharge = new AttackActionData { damage = 6, actionDuration = 0.55f, lockMovement = true };

    [Header("ミラージュ・スラッシュ設定")]
    [SerializeField] private string mirageSlashAnimName = "Sword_MirageSlash";
    [SerializeField] private int mirageSlashDamage = 3;
    [SerializeField] private float mirageSlashDuration = 0.25f;

    [Header("チャージ所要時間（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;
    [SerializeField] private GameObject groundWavePrefab;

    [Header("演出設定")]
    [SerializeField] private float stepForwardForce = 0.15f;
    [SerializeField] private float inputBufferWindow = 0.2f;

    [Header("サブバランス専用：空中回転斬り設定")]
    [SerializeField] private string airSpinAnimName = "Sword_AirSpin";
    [SerializeField] private int airSpinDamage = 2;
    [SerializeField] private float airSpinDuration = 0.28f;
    [SerializeField] private float airSpinScaleMultiplier = 1.9f;

    private Vector3 originalHitboxPos;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private PlayerController playerController;
    private SpriteRenderer swordSr;
    private Color originalSwordColor = Color.white;

    private int comboStep = 0;
    private float actionTimer = 0f;
    private float currentActionDuration = 0f;
    private bool isAttacking = false;
    private bool hasBufferedNextAttack = false;
    public bool IsAttacking => isAttacking || isMirageSlashing;

    private bool isMirageSlashing = false;
    private float mirageSlashTimer = 0f;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;
    private float pendingReleaseTimer = 0f;
    private int pendingChargeLevel = 0;
    private bool hasPendingRelease = false;
    private Vector3 originalHitboxScale = Vector3.one;

    // コンポーネント参照の取得と初期化
    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();
        playerController = GetComponentInParent<PlayerController>();

        if (hitbox == null) hitbox = GetComponentInChildren<AttackHitbox>();
        if (hitbox != null)
        {
            originalHitboxScale = hitbox.transform.localScale;
            originalHitboxPos = hitbox.transform.localPosition; // ← この1行を追加
        }

        swordSr = GetComponent<SpriteRenderer>();
        if (swordSr != null) originalSwordColor = swordSr.color;

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack(resetCharge: true);
        }
    }

    // オブジェクト無効化時にチャージと予約タイマーをリセット
    void OnDisable()
    {
        pendingReleaseTimer = 0f;
        ResetCharge();
    }
    // 更新ループ（ダッシュ中のチャージ維持および硬直明け発動待ち対応）
    void Update()
    {
        // ミラージュスラッシュの持続タイマー処理
        if (isMirageSlashing)
        {
            mirageSlashTimer -= Time.deltaTime;
            if (mirageSlashTimer <= 0f)
            {
                FinishMirageSlash();
            }
        }

        // 通常攻撃のタイマー処理
        if (isAttacking)
        {
            actionTimer += Time.deltaTime;

            bool isAirSpecial = mover != null && !mover.IsGrounded && IsSubBalance();

            // 地上通常コンボ（1〜2段目のみ）の先行入力派生
            if (!isAirSpecial && actionTimer >= 0.1f && hasBufferedNextAttack && comboStep >= 1 && comboStep < 3)
            {
                hasBufferedNextAttack = false;
                PerformNextComboStep();
                return;
            }

            // 技の拘束時間が終了した瞬間
            if (actionTimer >= currentActionDuration)
            {
                // 空中で先行入力があれば、技を出し切った瞬間に次の回転斬りのみを発動
                if (hasBufferedNextAttack && isAirSpecial)
                {
                    hasBufferedNextAttack = false;
                    PerformAirSpinSlash();
                    return;
                }

                ReturnToIdle();
            }
        }

        if (playerInput == null) return;

        if (pendingReleaseTimer > 0f)
        {
            pendingReleaseTimer -= Time.deltaTime;
            if (pendingReleaseTimer <= 0f)
            {
                pendingChargeLevel = 0;
            }
        }

        bool isSubBusy = (playerController != null && playerController.IsSubAttacking);
        bool isSelfBusy = IsAttacking;

        // 有効期限内の先行入力を硬直明けに実行
        if (pendingReleaseTimer > 0f && !isSelfBusy && !isSubBusy)
        {
            int levelToRun = pendingChargeLevel;
            pendingReleaseTimer = 0f;
            pendingChargeLevel = 0;

            if (levelToRun > 0)
            {
                ReleaseChargeAttack(levelToRun);
            }
            else if (mover == null || !mover.IsDashing)
            {
                HandleNormalAttackInput();
            }
            ResetCharge();
            return;
        }

        // チャージ入力処理（硬直中もチャージ加算は継続）
        if (playerInput.AttackHeld)
        {
            pendingReleaseTimer = 0f;
            isCharging = true;
            float chargeMultiplier = (gearManager != null) ? gearManager.ChargeSpeedMultiplier : 1.0f;
            chargeTimer += Time.deltaTime * chargeMultiplier;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                bool isAirSpinActive = isAttacking && mover != null && !mover.IsGrounded && IsSubBalance();
                bool canChainNormal = (currentChargeLevel == 0) && !isSubBusy && !isMirageSlashing &&
                                      (isAirSpinActive || (isAttacking && comboStep >= 1 && comboStep < 3));

                if (canChainNormal)
                {
                    if (mover == null || !mover.IsDashing) HandleNormalAttackInput();
                    ResetCharge();
                }
                else if (isSelfBusy || isSubBusy)
                {
                    pendingReleaseTimer = inputBufferWindow;
                    pendingChargeLevel = currentChargeLevel;
                    isCharging = false;
                    chargeTimer = 0f;
                    currentChargeLevel = 0;
                    UpdateGlowColor();
                }
                else
                {
                    if (currentChargeLevel > 0)
                    {
                        ReleaseChargeAttack();
                    }
                    else if (mover == null || !mover.IsDashing)
                    {
                        HandleNormalAttackInput();
                    }
                    ResetCharge();
                }
            }
        }
    }

    // ミラージュ・スラッシュの発動
    public void PerformMirageSlash()
    {
        CancelAttack(resetCharge: false);

        isMirageSlashing = true;
        mirageSlashTimer = mirageSlashDuration;

        if (anim != null)
        {
            if (anim.HasState(0, Animator.StringToHash(mirageSlashAnimName)))
            {
                anim.Play(mirageSlashAnimName, 0, 0f);
            }
            else
            {
                anim.Play("Sword_Slash1", 0, 0f);
            }
        }

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale * 1.3f;
            hitbox.SetDamage(mirageSlashDamage);
            hitbox.SetCanCutBullets(true);
            hitbox.SetAttackProperty(AttackProperty.Normal);
            hitbox.SetHitEffect(EffectType.SwordSlash, 0f, 12f);
        }
    }

    // ミラージュ・スラッシュの終了
    public void FinishMirageSlash()
    {
        isMirageSlashing = false;
        mirageSlashTimer = 0f;

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale;
            hitbox.SetCanCutBullets(false);
            hitbox.Deactivate();
        }

        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }

    // 通常攻撃の入力判定（空中で攻撃中なら連打キャンセルせず先行入力として予約）
    private void HandleNormalAttackInput()
    {
        // 空中でサブがバランスの場合
        if (mover != null && !mover.IsGrounded && IsSubBalance())
        {
            if (!isAttacking)
            {
                // 待機中なら即座に回転斬りを発動
                PerformAirSpinSlash();
            }
            else
            {
                // 攻撃中ならキャンセルせず、先行入力として予約
                hasBufferedNextAttack = true;
            }
            return;
        }

        if (!isAttacking)
        {
            comboStep = 0;
            PerformNextComboStep();
        }
        else
        {
            if (comboStep >= 1 && comboStep < 3)
            {
                hasBufferedNextAttack = true;

                if (actionTimer >= 0.1f)
                {
                    hasBufferedNextAttack = false;
                    PerformNextComboStep();
                }
            }
        }
    }

    // サブバランス専用：360°空中回転斬り
    private void PerformAirSpinSlash()
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = airSpinDuration;
        hasBufferedNextAttack = false;

        // 壁ずり中なら壁と逆方向を向いて回転斬り
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        if (anim != null && anim.HasState(0, Animator.StringToHash(airSpinAnimName)))
        {
            anim.Play(airSpinAnimName, 0, 0f);
        }
        else if (anim != null)
        {
            anim.Play("Sword_Slash2", 0, 0f);
        }

        // ダメージ設定と弾消し付与（斜め斬撃エフェクト）
        if (hitbox != null)
        {
            float diagAngle = (mover != null && mover.FacingDirection < 0) ? 135f : 45f;
            hitbox.SetDamage(airSpinDamage);
            hitbox.SetCanCutBullets(true);
            hitbox.SetAttackProperty(AttackProperty.Normal);
            hitbox.SetHitEffect(EffectType.SwordSlash, diagAngle, 12f);
            hitbox.Activate();
        }
    }

    // サブギアがバランスかどうかの判定
    private bool IsSubBalance()
    {
        return gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }

    // コンボの次の段を実行（接地時のみDOPunchPositionを実行）
    private void PerformNextComboStep()
    {
        comboStep++;
        if (comboStep > 3) comboStep = 1;

        AttackActionData data = comboStep switch
        {
            1 => slash1,
            2 => slash2,
            3 => slash3,
            _ => slash1
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        anim.Play($"Sword_Slash{comboStep}", 0, 0f);

        // （壁ずり中なら壁と逆方向を向いて攻撃）
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        if (hitbox != null)
        {
            hitbox.SetCanCutBullets(false);
            hitbox.SetDamage(data.damage);
            hitbox.SetIgnoreInvincible(comboStep == 3);
            hitbox.SetCustomInvincibleTime(comboStep == 3 ? -1f : 0.05f);
            hitbox.SetAttackProperty(comboStep == 3 ? AttackProperty.GuardBreak : AttackProperty.Normal);
            // 1段目は横斬り、2〜3段目は縦斬りエフェクトを設定
            float slashAngle = (comboStep == 1) ? 0f : 90f;
            hitbox.SetHitEffect(EffectType.SwordSlash, slashAngle, 12f);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        // 接地している時のみ踏み込み演出を行い、空中での落下カクつきを防止
        if (mover != null && mover.IsGrounded)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.1f, vibrato: 1);
        }
    }

    // チャージ攻撃の解放
    private void ReleaseChargeAttack(int levelOverride = -1)
    {
        int useLevel = (levelOverride >= 0) ? levelOverride : currentChargeLevel;
        comboStep = 0;
        hasBufferedNextAttack = false;
        float dir = mover != null ? mover.FacingDirection : 1f;

        AttackActionData data = useLevel switch
        {
            1 => semiCharge,
            2 => fullCharge,
            3 => strongCharge,
            _ => semiCharge
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;

        Vector3 scale = originalHitboxScale;

        switch (useLevel)
        {
            case 1:
                anim.Play("Sword_Slash2", 0, 0f);
                scale = originalHitboxScale;
                break;

            case 2:
                anim.Play("Sword_Slash3", 0, 0f);
                scale = originalHitboxScale * 1.8f;
                break;

            case 3:
                anim.Play("Sword_Slash3", 0, 0f);
                scale = originalHitboxScale * 2.2f;

                if (groundWavePrefab != null)
                {
                    Vector3 spawnPos = transform.position + new Vector3(dir * 0.5f, -0.3f, 0f);
                    GameObject waveObj = Instantiate(groundWavePrefab, spawnPos, Quaternion.identity);
                    var wave = waveObj.GetComponent<GroundWave>();
                    if (wave != null) wave.Launch(dir);
                }
                break;
        }

        if (hitbox != null)
        {
            hitbox.transform.localScale = scale;
            hitbox.SetDamage(data.damage);
            hitbox.SetCanCutBullets(true);
            hitbox.SetIgnoreInvincible(true);
            hitbox.SetCustomInvincibleTime(-1f);
            hitbox.SetAttackProperty(AttackProperty.GuardBreak);
            hitbox.SetHitEffect(EffectType.SwordSlash, 90f, 12f);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        // 接地時のみ演出を適用
        if (mover != null && mover.IsGrounded)
        {
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * (stepForwardForce * 1.5f), 0f, 0f), 0.12f, vibrato: 1);
        }
    }

    // 待機姿勢への復帰
    private void ReturnToIdle()
    {
        isAttacking = false;
        comboStep = 0;
        actionTimer = 0f;
        hasBufferedNextAttack = false;

        if (hitbox != null)
        {
            hitbox.transform.localPosition = originalHitboxPos;   // 位置を初期位置へ戻す
            hitbox.transform.localScale = originalHitboxScale;     // サイズ（スケール）を正常に戻す！
            hitbox.SetCanCutBullets(false);
            hitbox.SetIgnoreInvincible(false);
            hitbox.SetCustomInvincibleTime(-1f);
            hitbox.SetAttackProperty(AttackProperty.Normal);
            hitbox.Deactivate();
        }

        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }

    // 攻撃の中断（チャージ保持を指定可能）
    public void CancelAttack(bool resetCharge = true)
    {
        pendingReleaseTimer = 0f;
        FinishMirageSlash();
        ReturnToIdle();
        if (resetCharge) ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

    public void CancelAttack() => CancelAttack(true);

    // チャージレベルの判定
    private void UpdateChargeLevel()
    {
        bool canUseStrongCharge = (gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Armor);
        int prevLevel = currentChargeLevel;

        if (canUseStrongCharge && chargeTimer >= strongChargeTime) currentChargeLevel = 3;
        else if (chargeTimer >= fullChargeTime) currentChargeLevel = 2;
        else if (chargeTimer >= semiChargeTime) currentChargeLevel = 1;
        else currentChargeLevel = 0;

        if (currentChargeLevel > prevLevel)
        {
            transform.DOKill(complete: true);
            transform.DOPunchScale(Vector3.one * 0.2f, 0.12f, vibrato: 1);
        }

        UpdateGlowColor();
    }

    // 刀身のチャージ発光色更新
    private void UpdateGlowColor()
    {
        if (swordSr == null) return;
        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => originalSwordColor
        };

        if (currentChargeLevel > 0)
        {
            float blink = Mathf.PingPong(Time.time * 12f, 1f);
            swordSr.color = Color.Lerp(originalSwordColor, targetColor, blink);
        }
        else
        {
            swordSr.color = originalSwordColor;
        }
    }

    // チャージタイマーのリセット
    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (swordSr != null)
        {
            swordSr.DOKill();
            swordSr.color = originalSwordColor;
        }
    }
}