using UnityEngine;
using DG.Tweening;

public enum PunchHand
{
    Left,
    Right,
    Both
}

[System.Serializable]
public class FighterActionData
{
    public PunchHand hand = PunchHand.Right;
    public int damage = 1;
    [Tooltip("次のパンチへ派生可能になるタイミング（秒）")]
    public float comboCancelWindow = 0.08f;
    [Tooltip("技全体の拘束時間（秒）")]
    public float actionDuration = 0.2f;
    public bool lockMovement = false;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのメイン格闘アクション全般を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 通常5連パンチコンボの先行入力＆後隙制御
/// 2. ★Lv1セミチャージ：前方にシュッと突進しながらストレート ＆ 【突進中完全無敵！】
/// 3. Lv2フルチャージ：自機が上空へ豪快に打ち上がる対空昇竜拳
/// 4. Lv3つよつよチャージ：完全その場での右正拳突き ＋ 前方の拳(Fist_R)に爆発アタッチ
/// 5. 闘気覚醒バフ連携 ＆ ギアチェンジ(L2)キャンセル対応
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Animator))]
public class FighterCombat : MonoBehaviour
{
    [Header("当たり判定パーツ（左右の拳）")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private AttackHitbox hitboxR;

    [Header("【通常5連撃調整】手 / ダメージ / 派生可能時間 / 全体拘束時間")]
    [SerializeField] private FighterActionData punch1 = new FighterActionData { hand = PunchHand.Right, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch2 = new FighterActionData { hand = PunchHand.Left, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch3 = new FighterActionData { hand = PunchHand.Right, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch4 = new FighterActionData { hand = PunchHand.Left, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch5 = new FighterActionData { hand = PunchHand.Left, damage = 2, comboCancelWindow = 0.99f, actionDuration = 0.45f, lockMovement = true };

    [Header("【チャージ技調整】")]
    [SerializeField] private FighterActionData semiCharge = new FighterActionData { hand = PunchHand.Right, damage = 2, comboCancelWindow = 0.99f, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private FighterActionData fullCharge = new FighterActionData { hand = PunchHand.Left, damage = 4, comboCancelWindow = 0.99f, actionDuration = 0.45f, lockMovement = false };
    [SerializeField] private FighterActionData strongCharge = new FighterActionData { hand = PunchHand.Right, damage = 6, comboCancelWindow = 0.99f, actionDuration = 0.5f, lockMovement = true };

    [Header("地上での移動・跳躍力")]
    [Tooltip("★地上セミチャージで前方に突進する速度（確実に前進！）")]
    [SerializeField] private float groundStepSpeed = 16f;
    [SerializeField] private float groundShoryuUp = 16f;
    [SerializeField] private float groundShoryuForward = 4f;

    [Header("空中での力加減")]
    [SerializeField] private float airStepSpeed = 10f;
    [SerializeField] private float airShoryuUp = 10f;
    [SerializeField] private float airShoryuForward = 3f;

    [Header("チャージ時間の閾値（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("爆発エフェクトプレハブ")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject miniExplosionPrefab;

    [Header("演出設定")]
    [SerializeField] private float stepForwardForce = 0.12f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private PlayerHealth playerHealth; // ★無敵付与用

    private int comboStep = 0;
    private float actionTimer = 0f;
    private float currentActionDuration = 0f;
    private float currentCancelWindow = 0f;
    private bool isAttacking = false;
    private bool hasBufferedNextAttack = false;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;

    private float buffTimer = 0f;
    public bool IsBuffActive => buffTimer > 0f;

    private Transform fistLTransform;
    private Transform fistRTransform;
    private Vector3 defaultPosL, defaultPosR;
    private Quaternion defaultRotL, defaultRotR;
    private SpriteRenderer fistRSr;
    private Color originalFistColor = Color.white;

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();
        playerHealth = GetComponentInParent<PlayerHealth>(); // 体力コンポーネント取得

        if (hitboxL != null)
        {
            fistLTransform = hitboxL.transform;
            defaultPosL = fistLTransform.localPosition;
            defaultRotL = fistLTransform.localRotation;
        }
        if (hitboxR != null)
        {
            fistRTransform = hitboxR.transform;
            defaultPosR = fistRTransform.localPosition;
            defaultRotR = fistRTransform.localRotation;
            fistRSr = hitboxR.GetComponent<SpriteRenderer>();
            if (fistRSr != null) originalFistColor = fistRSr.color;
        }

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void OnEnable()
    {
        ForceResetToIdle();
        ResetCharge();
    }

    public void ActivateAuraBuff(float duration)
    {
        buffTimer = duration;
    }

    void Update()
    {
        if (buffTimer > 0f) buffTimer -= Time.deltaTime;

        if (isAttacking)
        {
            actionTimer += Time.deltaTime;

            if (actionTimer >= currentCancelWindow && hasBufferedNextAttack && comboStep < 5)
            {
                hasBufferedNextAttack = false;
                PerformNextComboStep();
                return;
            }

            if (actionTimer >= currentActionDuration)
            {
                ReturnToIdle();
            }
        }

        if (playerInput == null) return;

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

    private void HandleNormalAttackInput()
    {
        if (!isAttacking)
        {
            comboStep = 0;
            PerformNextComboStep();
        }
        else
        {
            if (comboStep < 5)
            {
                hasBufferedNextAttack = true;

                if (actionTimer >= currentCancelWindow)
                {
                    hasBufferedNextAttack = false;
                    PerformNextComboStep();
                }
            }
        }
    }

    private void PerformNextComboStep()
    {
        comboStep++;
        if (comboStep > 5) comboStep = 1;

        FighterActionData data = comboStep switch
        {
            1 => punch1,
            2 => punch2,
            3 => punch3,
            4 => punch4,
            5 => punch5,
            _ => punch1
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        currentCancelWindow = data.comboCancelWindow;
        hasBufferedNextAttack = false;

        anim.Play($"Fighter_Punch{comboStep}", 0, 0f);

        int finalDamage = data.damage + (IsBuffActive ? 1 : 0);
        ApplyHitboxDamage(data.hand, finalDamage);

        if (IsBuffActive)
        {
            if (comboStep == 5)
            {
                if (explosionPrefab != null && fistLTransform != null)
                {
                    GameObject exp = Instantiate(explosionPrefab, fistLTransform.position, Quaternion.identity, fistLTransform);
                    exp.transform.localPosition = Vector3.zero;
                }
            }
            else
            {
                SpawnMiniExplosion(data.hand);
            }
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
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    /// <summary>
    /// チャージ解放攻撃（セミチャージは突進 ＆ 完全無敵！）
    /// </summary>
    private void ReleaseChargeAttack()
    {
        comboStep = 0;
        hasBufferedNextAttack = false;
        bool isGrounded = mover != null && mover.IsGrounded;

        FighterActionData data = currentChargeLevel switch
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

        int finalDamage = data.damage + (IsBuffActive ? 2 : 0);

        switch (currentChargeLevel)
        {
            case 1: // ★Lv1（セミ）：突進ダッシュストレート ＆ 【突進中完全無敵！】
                anim.Play("Fighter_Punch2", 0, 0f);
                ApplyHitboxDamage(data.hand, finalDamage);
                if (IsBuffActive) SpawnMiniExplosion(data.hand);

                // ★前方に確実にシュッと滑り込む（インスペクターで0になっていても16fで動くセーフティ付き）
                float speed = isGrounded ? (groundStepSpeed > 0 ? groundStepSpeed : 16f) : (airStepSpeed > 0 ? airStepSpeed : 10f);
                if (mover != null)
                {
                    mover.DashStep(speed, data.actionDuration);
                }

                // ★突進時間中、完全無敵にする！（敵の弾や体当たりをすり抜けて殴る！）
                if (playerHealth != null)
                {
                    playerHealth.TriggerInvincible(data.actionDuration);
                }
                break;

            case 2: // ★Lv2（フル）：豪快昇竜拳
                anim.Play("Fighter_Punch5", 0, 0f);
                ApplyHitboxDamage(data.hand, finalDamage);

                if (mover != null)
                {
                    float up = isGrounded ? groundShoryuUp : airShoryuUp;
                    float forward = isGrounded ? groundShoryuForward : airShoryuForward;
                    mover.LaunchShoryuken(up, forward);
                }

                if (IsBuffActive && explosionPrefab != null && fistLTransform != null)
                {
                    GameObject exp = Instantiate(explosionPrefab, fistLTransform.position, Quaternion.identity, fistLTransform);
                    exp.transform.localPosition = Vector3.zero;
                }
                break;

            case 3: // ★Lv3（つよつよ）：その場正拳突き ＆ Fist_Rに爆発アタッチ
                anim.Play("Fighter_Punch2", 0, 0f);
                ApplyHitboxDamage(data.hand, finalDamage);

                Transform punchFist = (data.hand == PunchHand.Right) ? fistRTransform : fistLTransform;
                if (punchFist == null) punchFist = fistRTransform != null ? fistRTransform : transform;

                if (explosionPrefab != null && punchFist != null)
                {
                    GameObject exp = Instantiate(explosionPrefab, punchFist.position, Quaternion.identity, punchFist);
                    exp.transform.localPosition = Vector3.zero;

                    if (IsBuffActive)
                    {
                        exp.transform.localScale *= 1.7f;
                    }
                }
                break;
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }
    }

    private void SpawnMiniExplosion(PunchHand hand)
    {
        GameObject prefabToSpawn = miniExplosionPrefab != null ? miniExplosionPrefab : explosionPrefab;
        if (prefabToSpawn == null) return;

        Transform fist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
        if (fist != null)
        {
            GameObject mini = Instantiate(prefabToSpawn, fist.position, Quaternion.identity);
            mini.transform.localScale = Vector3.one * 0.6f;
        }
    }

    private void ApplyHitboxDamage(PunchHand hand, int dmg)
    {
        if ((hand == PunchHand.Left || hand == PunchHand.Both) && hitboxL != null)
        {
            hitboxL.SetDamage(dmg);
        }
        if ((hand == PunchHand.Right || hand == PunchHand.Both) && hitboxR != null)
        {
            hitboxR.SetDamage(dmg);
        }
    }

    private void ReturnToIdle()
    {
        isAttacking = false;
        comboStep = 0;
        actionTimer = 0f;
        hasBufferedNextAttack = false;
        ForceResetToIdle();
    }

    public void CancelAttack()
    {
        ReturnToIdle();
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

    private void ForceResetToIdle()
    {
        if (anim != null && gameObject.activeInHierarchy)
        {
            anim.Play("Fighter_Idle", 0, 0f);
            anim.Update(0f);
        }

        if (fistLTransform != null)
        {
            fistLTransform.localPosition = defaultPosL;
            fistLTransform.localRotation = defaultRotL;
        }
        if (fistRTransform != null)
        {
            fistRTransform.localPosition = defaultPosR;
            fistRTransform.localRotation = defaultRotR;
        }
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
        if (fistRSr == null) return;

        if (IsBuffActive && currentChargeLevel == 0)
        {
            float auraBlink = Mathf.PingPong(Time.time * 8f, 1f);
            fistRSr.color = Color.Lerp(originalFistColor, new Color(0.3f, 0.7f, 1f), auraBlink);
            return;
        }

        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => originalFistColor
        };

        if (currentChargeLevel > 0)
        {
            float blink = Mathf.PingPong(Time.time * 12f, 1f);
            fistRSr.color = Color.Lerp(originalFistColor, targetColor, blink);
        }
        else
        {
            fistRSr.color = originalFistColor;
        }
    }

    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (fistRSr != null) fistRSr.color = originalFistColor;
    }
}