using UnityEngine;
using DG.Tweening;

[System.Serializable]
public class AttackActionData
{
    [Tooltip("敵に与えるダメージ")]
    public int damage = 1;
    [Tooltip("★後隙時間（秒）。技全体の拘束時間です")]
    public float actionDuration = 0.25f;
    [Tooltip("足を止める硬直にするか")]
    public bool lockMovement = false;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのメイン武器「セイバー（剣）」のコンボ・チャージ技・ダッシュ攻撃を統括。
/// 
/// 主な担当機能：
/// 1. 通常3段コンボの先行入力＆後隙制御（まどろっこしいタイマーを全廃しシンプル化）
/// 2. チャージ攻撃（Lv1弾消し斬り上げ、Lv2巨大一閃、Lv3地走り衝撃波）
/// 3. バランス×ファイター専用ダッシュ攻撃『ミラージュ・スラッシュ』
/// 4. ダッシュ中の通常攻撃誤爆防止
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

    [Header("【バランス×ファイター】ミラージュ・スラッシュ（ダッシュ斬り）設定")]
    [SerializeField] private int mirageSlashDamage = 3;
    [SerializeField] private float mirageSlashDuration = 0.25f;

    [Header("チャージ所要時間（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;
    [SerializeField] private GameObject groundWavePrefab;

    [Header("演出設定")]
    [SerializeField] private float stepForwardForce = 0.15f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private SpriteRenderer swordSr;
    private Color originalSwordColor = Color.white;

    private int comboStep = 0;
    private float actionTimer = 0f;
    private float currentActionDuration = 0f;
    private bool isAttacking = false;
    private bool hasBufferedNextAttack = false;

    private bool isMirageSlashing = false;
    private float mirageSlashTimer = 0f;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;
    private Vector3 originalHitboxScale = Vector3.one;

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();

        if (hitbox == null) hitbox = GetComponentInChildren<AttackHitbox>();
        if (hitbox != null) originalHitboxScale = hitbox.transform.localScale;

        swordSr = GetComponent<SpriteRenderer>();
        if (swordSr != null) originalSwordColor = swordSr.color;

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void OnDisable()
    {
        ResetCharge();
    }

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

            // 先行入力があれば次の段へ派生
            if (actionTimer >= 0.1f && hasBufferedNextAttack && comboStep < 3)
            {
                hasBufferedNextAttack = false;
                PerformNextComboStep();
                return;
            }

            // 指定時間が経過したら待機姿勢へ戻す
            if (actionTimer >= currentActionDuration)
            {
                ReturnToIdle();
            }
        }

        if (playerInput == null) return;

        // ダッシュ中は通常攻撃入力を無視
        if (mover != null && mover.IsDashing) return;

        // チャージ入力処理
        if (playerInput.AttackHeld)
        {
            isCharging = true;
            float chargeMultiplier = (gearManager != null) ? gearManager.ChargeSpeedMultiplier : 1.0f;
            chargeTimer += Time.deltaTime * chargeMultiplier;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                if (currentChargeLevel > 0)
                {
                    ReleaseChargeAttack();
                }
                else
                {
                    HandleNormalAttackInput();
                }

                ResetCharge();
            }
        }
    }

    // バランス×ファイター専用ダッシュ斬りを発動する
    public void PerformMirageSlash()
    {
        CancelAttack();

        isMirageSlashing = true;
        mirageSlashTimer = mirageSlashDuration;

        if (anim != null) anim.Play("Sword_Slash1", 0, 0f);

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale * 1.3f;
            hitbox.SetDamage(mirageSlashDamage);
            hitbox.SetCanCutBullets(true);
        }
    }

    // ダッシュ斬りを終了して待機姿勢へ戻す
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

    // 通常攻撃の入力判定と先行入力の予約
    private void HandleNormalAttackInput()
    {
        if (!isAttacking)
        {
            comboStep = 0;
            PerformNextComboStep();
        }
        else
        {
            if (comboStep < 3)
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

    // 次の段数の剣攻撃を実行する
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

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale;
            hitbox.SetCanCutBullets(false);
            hitbox.SetDamage(data.damage);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        if (mover != null)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.1f, vibrato: 1);
        }
    }

    // チャージ段階に応じた必殺斬撃を放つ
    private void ReleaseChargeAttack()
    {
        comboStep = 0;
        hasBufferedNextAttack = false;
        float dir = mover != null ? mover.FacingDirection : 1f;

        AttackActionData data = currentChargeLevel switch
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

        switch (currentChargeLevel)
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
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        if (mover != null)
        {
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * (stepForwardForce * 1.5f), 0f, 0f), 0.12f, vibrato: 1);
        }
    }

    // 攻撃を終了して待機姿勢へ戻す
    private void ReturnToIdle()
    {
        isAttacking = false;
        comboStep = 0;
        actionTimer = 0f;
        hasBufferedNextAttack = false;

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale;
            hitbox.SetCanCutBullets(false);
            hitbox.Deactivate();
        }

        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }

    // 攻撃を即座に強制中断して初期状態へ戻す
    public void CancelAttack()
    {
        FinishMirageSlash();
        ReturnToIdle();
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

    // チャージタイマーから現在のチャージ段階を判定する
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

    // 刀身のチャージパルス発光色を更新する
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

    // チャージタイマーと刀身の発光色をリセットする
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