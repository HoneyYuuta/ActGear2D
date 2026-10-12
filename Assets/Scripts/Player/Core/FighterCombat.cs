using UnityEngine;
using DG.Tweening;

public enum PunchHand
{
    Left,
    Right,
    Both
}

/// <summary>
/// 拳の各段ごとのパラメータ設定
/// </summary>
[System.Serializable]
public class FighterStepData
{
    public PunchHand hand = PunchHand.Right;
    public int damage = 1;
    [Tooltip("攻撃後の硬直時間（秒）。0なら隙ゼロで即座に動けます")]
    public float recoveryTime = 0f;
}

/// <summary>
/// ファイターギアの「5段コンボ」
/// （各段の手・ダメージ・後隙をインスペクターで個別調整可能）
/// </summary>
[RequireComponent(typeof(Animator))]
public class FighterCombat : MonoBehaviour
{
    [Header("当たり判定")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private AttackHitbox hitboxR;

    [Header("各段のパラメータ調整（手 ＆ ダメージ ＆ 後隙）")]
    [SerializeField]
    private FighterStepData[] punchSteps = new FighterStepData[5]
    {
        new FighterStepData { hand = PunchHand.Right, damage = 1, recoveryTime = 0f },     // 1段目
        new FighterStepData { hand = PunchHand.Left,  damage = 1, recoveryTime = 0f },     // 2段目
        new FighterStepData { hand = PunchHand.Right, damage = 1, recoveryTime = 0f },     // 3段目
        new FighterStepData { hand = PunchHand.Left,  damage = 1, recoveryTime = 0f },     // 4段目
        new FighterStepData { hand = PunchHand.Left,  damage = 2, recoveryTime = 0.4f }    // 5段目（アッパー）
    };

    [Header("コンボ設定")]
    [SerializeField] private float comboResetTime = 0.45f;
    [SerializeField] private float stepForwardForce = 0.12f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private int comboStep = 0;
    private float comboTimer = 0f;
    private float attackCooldown = 0f;

    private Transform fistLTransform;
    private Transform fistRTransform;
    private Vector3 defaultPosL, defaultPosR;
    private Quaternion defaultRotL, defaultRotR;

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
        }
        if (hitboxR != null)
        {
            fistRTransform = hitboxR.transform;
            defaultPosR = fistRTransform.localPosition;
            defaultRotR = fistRTransform.localRotation;
        }

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void OnEnable()
    {
        ForceResetToIdle();
    }

    void Update()
    {
        if (attackCooldown > 0f) attackCooldown -= Time.deltaTime;

        if (comboStep > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                ResetCombo();
            }
        }

        if (playerInput != null && playerInput.AttackPressed && attackCooldown <= 0f)
        {
            PerformComboAttack();
        }
    }

    private void PerformComboAttack()
    {
        comboStep++;
        if (comboStep > 5) comboStep = 1;

        comboTimer = comboResetTime;
        anim.Play($"Fighter_Punch{comboStep}", 0, 0f);

        // インスペクターで設定した現在の段のデータを取得
        int index = comboStep - 1;
        FighterStepData stepData = (index >= 0 && index < punchSteps.Length) ? punchSteps[index] : new FighterStepData();

        DeactivateHitboxes();

        // 手の当たり判定とダメージを適用
        if ((stepData.hand == PunchHand.Left || stepData.hand == PunchHand.Both) && hitboxL != null)
        {
            hitboxL.SetDamage(stepData.damage);
            hitboxL.Activate();
        }
        if ((stepData.hand == PunchHand.Right || stepData.hand == PunchHand.Both) && hitboxR != null)
        {
            hitboxR.SetDamage(stepData.damage);
            hitboxR.Activate();
        }

        // 後隙（硬直）の適用
        if (stepData.recoveryTime > 0f)
        {
            attackCooldown = stepData.recoveryTime;
            if (mover != null) mover.ApplyRecovery(stepData.recoveryTime);
        }

        // 踏み込み
        if (mover != null)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    public void ResetCombo()
    {
        comboStep = 0;
        DeactivateHitboxes();
        ForceResetToIdle();
    }

    public void CancelAttack()
    {
        comboStep = 0;
        comboTimer = 0f;
        attackCooldown = 0f;
        if (mover != null) mover.CancelRecovery();
        DeactivateHitboxes();
        ForceResetToIdle();
    }

    private void ForceResetToIdle()
    {
        // ★gameObject.activeInHierarchy をチェックして警告を防止！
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

    private void DeactivateHitboxes()
    {
        if (hitboxL != null) hitboxL.Deactivate();
        if (hitboxR != null) hitboxR.Deactivate();
    }
}