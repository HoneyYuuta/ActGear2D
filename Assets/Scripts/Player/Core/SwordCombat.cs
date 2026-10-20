using UnityEngine;
using DG.Tweening;

/// <summary>
/// 剣の各段ごとのパラメータ設定
/// </summary>
[System.Serializable]
public class AttackActionData
{
    [Tooltip("敵に与えるダメージ")]
    public int damage = 1;

    [Tooltip("★次の段へ派生可能になるタイミング（秒）。振りが終わる瞬間に合わせます（例: 0.1秒）")]
    public float comboCancelWindow = 0.1f;

    [Tooltip("★技全体の拘束時間（秒）。次の入力がないままこの時間を過ぎるとIdleに戻ります")]
    public float actionDuration = 0.25f;

    [Tooltip("足を止める硬直にするか（3段目フィニッシュ等）")]
    public bool lockMovement = false;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのメイン武器「セイバー（剣）」のコンボおよびチャージ技を統括するクラス。
/// 
/// 主な担当機能：
/// 1. ★先行入力＆後隙コンボチェイン：
///    連打しても振りを中断させず、振りが終わった最速タイミング（後隙）で滑らかに次段へ派生！
/// 2. 通常3段コンボ（1段目 ➔ 2段目 ➔ 3段目大振りフィニッシュ）
/// 3. チャージ攻撃（Lv1弾消し斬り上げ、Lv2巨大一閃、Lv3地走り衝撃波）
/// 4. ギアチェンジ(L2)による後隙の即時強制キャンセル
/// =========================================================================================
/// </summary>
public class SwordCombat : MonoBehaviour
{
    [Header("当たり判定パーツ")]
    [SerializeField] private AttackHitbox hitbox;

    [Header("【通常3段コンボ調整】ダメージ / 派生可能時間 / 全体拘束時間")]
    [SerializeField] private AttackActionData slash1 = new AttackActionData { damage = 1, comboCancelWindow = 0.1f, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private AttackActionData slash2 = new AttackActionData { damage = 1, comboCancelWindow = 0.1f, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private AttackActionData slash3 = new AttackActionData { damage = 2, comboCancelWindow = 0.99f, actionDuration = 0.5f, lockMovement = true }; // 3段目は次がないので長め

    [Header("【チャージ技調整】")]
    [SerializeField] private AttackActionData semiCharge = new AttackActionData { damage = 2, comboCancelWindow = 0.99f, actionDuration = 0.3f, lockMovement = false };
    [SerializeField] private AttackActionData fullCharge = new AttackActionData { damage = 4, comboCancelWindow = 0.99f, actionDuration = 0.5f, lockMovement = true };
    [SerializeField] private AttackActionData strongCharge = new AttackActionData { damage = 6, comboCancelWindow = 0.99f, actionDuration = 0.6f, lockMovement = true };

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

    private int comboStep = 0;              // 現在のコンボ段数 (0:待機, 1〜3:攻撃中)
    private float actionTimer = 0f;         // 攻撃開始からの経過時間タイマー
    private float currentActionDuration = 0f; // 現在の技の全体拘束時間
    private float currentCancelWindow = 0f;   // 次の段へ派生できるタイミング
    private bool isAttacking = false;       // 攻撃動作中か
    private bool hasBufferedNextAttack = false; // ★先行入力が予約されているか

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
        // 攻撃中のタイマー進行とコンボ派生チェック
        if (isAttacking)
        {
            actionTimer += Time.deltaTime;

            // ★振りが終わり、派生受付ウィンドウに入った瞬間：先行入力があれば即座に次の段へ！
            if (actionTimer >= currentCancelWindow && hasBufferedNextAttack && comboStep < 3)
            {
                hasBufferedNextAttack = false;
                PerformNextComboStep();
                return;
            }

            // 技全体の拘束時間を過ぎたら、次の入力がないので待機(Idle)へ戻す
            if (actionTimer >= currentActionDuration)
            {
                ReturnToIdle();
            }
        }

        if (playerInput == null) return;

        // --- チャージ入力処理 ---
        if (playerInput.AttackHeld)
        {
            isCharging = true;
            chargeTimer += Time.deltaTime;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                if (currentChargeLevel > 0)
                {
                    // チャージ必殺技を発動！
                    ReleaseChargeAttack();
                }
                else
                {
                    // 短押しの場合のコンボ処理
                    HandleNormalAttackInput();
                }

                ResetCharge();
            }
        }
    }

    /// <summary>
    /// 短押し攻撃ボタンが押された時のスマートな先行入力・派生判定
    /// </summary>
    private void HandleNormalAttackInput()
    {
        if (!isAttacking)
        {
            // 待機中なら、1段目を即座に開始！
            comboStep = 0;
            PerformNextComboStep();
        }
        else
        {
            // 攻撃中なら、先行入力を予約する！（連打してもモーションは中断しない）
            if (comboStep < 3)
            {
                hasBufferedNextAttack = true;

                // もしすでに振りが終わって派生可能ウィンドウに入っていれば、その場で即次へ！
                if (actionTimer >= currentCancelWindow)
                {
                    hasBufferedNextAttack = false;
                    PerformNextComboStep();
                }
            }
        }
    }

    /// <summary>
    /// 次の段数の剣攻撃を繰り出す関数
    /// </summary>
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
        currentCancelWindow = data.comboCancelWindow;
        hasBufferedNextAttack = false;

        anim.Play($"Sword_Slash{comboStep}", 0, 0f);

        // ダメージと当たり判定サイズ設定（判定のON/OFFはアニメーションが担当）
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
        currentCancelWindow = data.comboCancelWindow;

        Vector3 scale = originalHitboxScale;

        switch (currentChargeLevel)
        {
            case 1: // セミ：弾消し斬り上げ
                anim.Play("Sword_Slash2", 0, 0f);
                scale = originalHitboxScale;
                break;

            case 2: // フル：巨大一閃
                anim.Play("Sword_Slash3", 0, 0f);
                scale = originalHitboxScale * 1.8f;
                break;

            case 3: // つよつよ：地走り衝撃波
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

    public void CancelAttack()
    {
        ReturnToIdle();
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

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