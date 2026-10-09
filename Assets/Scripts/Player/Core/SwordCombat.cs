using UnityEngine;
using DG.Tweening;

/// <summary>
/// 剣の各段ごとのパラメータ設定
/// </summary>
[System.Serializable]
public class SwordStepData
{
    public int damage = 1;
    [Tooltip("攻撃後の硬直時間（秒）。0なら隙ゼロで即座に動けます")]
    public float recoveryTime = 0f;
}

/// <summary>
/// バランスギアの「剣3段斬り」
/// （各段のダメージ・後隙をインスペクターで個別調整可能）
/// </summary>
public class SwordCombat : MonoBehaviour
{
    [Header("コンボ設定")]
    [SerializeField] private float comboResetTime = 0.5f;
    [SerializeField] private float stepForwardForce = 0.15f;
    [SerializeField] private AttackHitbox hitbox;

    [Header("各段のパラメータ調整（ダメージ ＆ 後隙）")]
    [SerializeField]
    private SwordStepData[] slashSteps = new SwordStepData[3]
    {
        new SwordStepData { damage = 1, recoveryTime = 0f },     // 1段目
        new SwordStepData { damage = 1, recoveryTime = 0f },     // 2段目
        new SwordStepData { damage = 2, recoveryTime = 0.35f }   // 3段目（フィニッシュ）
    };

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private int comboStep = 0;
    private float comboTimer = 0f;
    private float attackCooldown = 0f;

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();

        if (hitbox == null) hitbox = GetComponentInChildren<AttackHitbox>();

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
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
        if (comboStep > 3) comboStep = 1;

        comboTimer = comboResetTime;
        anim.Play($"Sword_Slash{comboStep}", 0, 0f);

        // インスペクターで設定した現在の段のデータを取得
        int index = comboStep - 1;
        SwordStepData stepData = (index >= 0 && index < slashSteps.Length) ? slashSteps[index] : new SwordStepData();

        // ダメージ適用 ＆ 判定ON
        if (hitbox != null)
        {
            hitbox.SetDamage(stepData.damage);
            hitbox.Activate();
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
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.1f, vibrato: 1);
        }
    }

    public void ResetCombo()
    {
        comboStep = 0;
        if (hitbox != null) hitbox.Deactivate();
        anim.Play("Sword_Idle", 0, 0f);
    }

    public void CancelAttack()
    {
        comboStep = 0;
        comboTimer = 0f;
        attackCooldown = 0f;
        if (mover != null) mover.CancelRecovery();
        if (hitbox != null) hitbox.Deactivate();
        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }
}