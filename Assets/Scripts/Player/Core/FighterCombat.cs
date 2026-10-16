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
    [Tooltip("技全体の拘束時間（秒）。この時間ポーズを維持して自動でIdleに戻ります")]
    public float actionDuration = 0.2f;
    [Tooltip("足を止める硬直にするか")]
    public bool lockMovement = false;
}

/// <summary>
/// ファイターギアの格闘アクション
/// （自然なジャンプ昇竜拳 ＆ 空中減衰 ＆ つよつよ正拳突き大爆発完全版）
/// </summary>
[RequireComponent(typeof(Animator))]
public class FighterCombat : MonoBehaviour
{
    [Header("当たり判定")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private AttackHitbox hitboxR;

    [Header("【通常5連撃調整】手 / ダメージ / アクション拘束時間")]
    [SerializeField] private FighterActionData punch1 = new FighterActionData { hand = PunchHand.Right, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch2 = new FighterActionData { hand = PunchHand.Left, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch3 = new FighterActionData { hand = PunchHand.Right, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch4 = new FighterActionData { hand = PunchHand.Left, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch5 = new FighterActionData { hand = PunchHand.Left, damage = 2, actionDuration = 0.45f, lockMovement = true };

    [Header("【チャージ技調整】")]
    [SerializeField] private FighterActionData semiCharge = new FighterActionData { hand = PunchHand.Right, damage = 2, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private FighterActionData fullCharge = new FighterActionData { hand = PunchHand.Left, damage = 4, actionDuration = 0.45f, lockMovement = false };
    [SerializeField] private FighterActionData strongCharge = new FighterActionData { hand = PunchHand.Right, damage = 6, actionDuration = 0.5f, lockMovement = true }; // つよつよは右手正拳突き！

    [Header("地上での力加減")]
    [SerializeField] private float groundStepSpeed = 15f;       // 地上セミチャージの踏み込み
    [SerializeField] private float groundShoryuUp = 16f;        // ★地上昇竜拳の打ち上げ（ジャンプと同等の自然な高さ！）
    [SerializeField] private float groundShoryuForward = 4f;

    [Header("空中での力加減（マイルドに調整）")]
    [SerializeField] private float airStepSpeed = 8f;           // 空中セミチャージの前進
    [SerializeField] private float airShoryuUp = 10f;          // ★空中昇竜拳のホップ（飛びすぎない！）
    [SerializeField] private float airShoryuForward = 3f;

    [Header("チャージ設定")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;
    [SerializeField] private GameObject explosionPrefab;

    [Header("コンボ設定")]
    [SerializeField] private float comboInputWindow = 0.45f;
    [SerializeField] private float stepForwardForce = 0.12f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private int comboStep = 0;
    private float comboTimer = 0f;
    private float holdTimer = 0f;
    private bool isHoldingPose = false;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;

    private Transform fistLTransform;
    private Transform fistRTransform;
    private Vector3 defaultPosL, defaultPosR;
    private Quaternion defaultRotL, defaultRotR;
    private SpriteRenderer fistLSr, fistRSr;
    private Color originalFistColor = Color.white;

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();

        if (hitboxL != null)
        {
            fistLTransform = hitboxL.transform;
            defaultPosL = fistLTransform.localPosition;
            defaultRotL = fistLTransform.localRotation;
            fistLSr = hitboxL.GetComponent<SpriteRenderer>();
            if (fistLSr != null) originalFistColor = fistLSr.color;
        }
        if (hitboxR != null)
        {
            fistRTransform = hitboxR.transform;
            defaultPosR = fistRTransform.localPosition;
            defaultRotR = fistRTransform.localRotation;
            fistRSr = hitboxR.GetComponent<SpriteRenderer>();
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

    void Update()
    {
        if (isHoldingPose)
        {
            holdTimer -= Time.deltaTime;
            if (holdTimer <= 0f)
            {
                ReturnToIdle();
            }
        }

        if (comboStep > 0 && !isHoldingPose)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                comboStep = 0;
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
                    if (!isHoldingPose || comboStep < 5)
                    {
                        PerformComboAttack();
                    }
                }

                ResetCharge();
            }
        }
    }

    private void PerformComboAttack()
    {
        comboStep++;
        if (comboStep > 5) comboStep = 1;

        comboTimer = comboInputWindow;

        FighterActionData data = comboStep switch
        {
            1 => punch1,
            2 => punch2,
            3 => punch3,
            4 => punch4,
            5 => punch5,
            _ => punch1
        };

        anim.Play($"Fighter_Punch{comboStep}", 0, 0f);
        ApplyHitboxDamage(data.hand, data.damage);
        StartHoldingPose(data.actionDuration, data.lockMovement);

        if (mover != null)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    private void ReleaseChargeAttack()
    {
        comboStep = 0;
        float dir = mover != null ? mover.FacingDirection : 1f;
        bool isGrounded = mover != null && mover.IsGrounded;

        FighterActionData data = currentChargeLevel switch
        {
            1 => semiCharge,
            2 => fullCharge,
            3 => strongCharge,
            _ => semiCharge
        };

        switch (currentChargeLevel)
        {
            case 1: // ★Lv1（セミ）：踏み込みストレート（地上/空中出し分け）
                anim.Play("Fighter_Punch2", 0, 0f);
                ApplyHitboxDamage(data.hand, data.damage);
                StartHoldingPose(data.actionDuration, data.lockMovement);

                if (mover != null)
                {
                    float speed = isGrounded ? groundStepSpeed : airStepSpeed;
                    mover.DashStep(speed, data.actionDuration);
                }
                break;

            case 2: // ★Lv2（フル）：豪快昇竜拳（自然なジャンプ打ち上げ！）
                anim.Play("Fighter_Punch5", 0, 0f);
                ApplyHitboxDamage(data.hand, data.damage);
                StartHoldingPose(data.actionDuration, data.lockMovement);

                if (mover != null)
                {
                    float up = isGrounded ? groundShoryuUp : airShoryuUp;
                    float forward = isGrounded ? groundShoryuForward : airShoryuForward;
                    mover.LaunchShoryuken(up, forward);
                }
                break;

            case 3: // ★Lv3（つよつよ）：【飛ばない！】正拳突き ＋ 目の前で大爆発！
                anim.Play("Fighter_Punch2", 0, 0f); // ★正拳突きモーション！
                ApplyHitboxDamage(data.hand, data.damage);
                StartHoldingPose(data.actionDuration, data.lockMovement);

                // 少しだけ重厚に前進
                if (mover != null)
                {
                    float speed = isGrounded ? (groundStepSpeed * 0.7f) : airStepSpeed;
                    mover.DashStep(speed, 0.15f);
                }

                // 目の前で大爆発！
                if (explosionPrefab != null)
                {
                    Vector3 spawnPos = transform.position + new Vector3(dir * 0.8f, 0f, 0f);
                    Instantiate(explosionPrefab, spawnPos, Quaternion.identity);
                }
                break;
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

    private void StartHoldingPose(float duration, bool lockMove)
    {
        isHoldingPose = true;
        holdTimer = duration;

        if (lockMove && mover != null)
        {
            mover.ApplyRecovery(duration);
        }
    }

    private void ReturnToIdle()
    {
        isHoldingPose = false;
        holdTimer = 0f;
        ForceResetToIdle();
    }

    public void CancelAttack()
    {
        comboStep = 0;
        comboTimer = 0f;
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
            Color glow = Color.Lerp(originalFistColor, targetColor, blink);
            if (fistLSr != null) fistLSr.color = glow;
            if (fistRSr != null) fistRSr.color = glow;
        }
        else
        {
            if (fistLSr != null) fistLSr.color = originalFistColor;
            if (fistRSr != null) fistRSr.color = originalFistColor;
        }
    }

    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (fistLSr != null) fistLSr.color = originalFistColor;
        if (fistRSr != null) fistRSr.color = originalFistColor;
    }
}