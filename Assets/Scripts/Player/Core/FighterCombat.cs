using UnityEngine;
using DG.Tweening;

public enum PunchHand
{
    Left,   // 左手
    Right,  // 右手
    Both    // 両手（ダブルパンチ用）
}

/// <summary>
/// ファイターギアの「アニメーター制御版・5段コンボ」
/// （各段の攻撃する手をインスペクターで自由に設定可能！）
/// </summary>
[RequireComponent(typeof(Animator))]
public class FighterCombat : MonoBehaviour
{
    [Header("当たり判定")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private AttackHitbox hitboxR;

    [Header("各段の拳設定（アニメーションの振りに合わせて選んでください）")]
    [SerializeField] private PunchHand punch1Hand = PunchHand.Right; // 1段目（デフォルトを右に設定）
    [SerializeField] private PunchHand punch2Hand = PunchHand.Left;  // 2段目
    [SerializeField] private PunchHand punch3Hand = PunchHand.Right; // 3段目
    [SerializeField] private PunchHand punch4Hand = PunchHand.Left;  // 4段目
    [SerializeField] private PunchHand punch5Hand = PunchHand.Left;  // 5段目（アッパー＝左に設定）

    [Header("コンボ設定")]
    [SerializeField] private float comboResetTime = 0.45f;
    [SerializeField] private float stepForwardForce = 0.12f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private int comboStep = 0;
    private float comboTimer = 0f;

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void Update()
    {
        if (comboStep > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                ResetCombo();
            }
        }

        if (playerInput != null && playerInput.AttackPressed)
        {
            PerformComboAttack();
        }
    }

    private void PerformComboAttack()
    {
        comboStep++;
        if (comboStep > 5) comboStep = 1;

        comboTimer = comboResetTime;

        // アニメーション再生
        anim.Play($"Fighter_Punch{comboStep}", 0, 0f);

        // 現在の段数の「手」を取得
        PunchHand hand = GetHandForStep(comboStep);
        int damage = (comboStep == 5) ? 2 : 1; // 5段目は威力2！

        // 前回の判定を一旦クリア
        DeactivateHitboxes();

        // 設定された手の当たり判定をON！
        if ((hand == PunchHand.Left || hand == PunchHand.Both) && hitboxL != null)
        {
            hitboxL.SetDamage(damage);
            hitboxL.Activate();
        }
        if ((hand == PunchHand.Right || hand == PunchHand.Both) && hitboxR != null)
        {
            hitboxR.SetDamage(damage);
            hitboxR.Activate();
        }

        // 踏み込み反動
        if (mover != null)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    private PunchHand GetHandForStep(int step)
    {
        return step switch
        {
            1 => punch1Hand,
            2 => punch2Hand,
            3 => punch3Hand,
            4 => punch4Hand,
            5 => punch5Hand,
            _ => PunchHand.Right
        };
    }

    public void ResetCombo()
    {
        comboStep = 0;
        DeactivateHitboxes();
        anim.Play("Fighter_Idle", 0, 0f);
    }

    public void CancelAttack()
    {
        comboStep = 0;
        comboTimer = 0f;
        DeactivateHitboxes();
        if (anim != null) anim.Play("Fighter_Idle", 0, 0f);
    }

    private void DeactivateHitboxes()
    {
        if (hitboxL != null) hitboxL.Deactivate();
        if (hitboxR != null) hitboxR.Deactivate();
    }
}