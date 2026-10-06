using UnityEngine;

/// <summary>
/// バランスギアの「剣3段斬り」を管理するクラス
/// （先行入力受付・コンボリセット・ギアチェンジキャンセル対応）
/// </summary>
public class SwordCombat : MonoBehaviour
{
    [Header("コンボ設定")]
    [SerializeField] private float comboResetTime = 0.6f; // 次の攻撃を押さずにいると1段目に戻る時間

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;

    private int comboStep = 0;          // 現在のコンボ段数 (0:待機, 1:1段目, 2:2段目, 3:3段目)
    private float comboTimer = 0f;      // コンボ受付タイマー

    void Awake()
    {
        anim = GetComponent<Animator>();
        // 親（Player）からコンポーネントを取得
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();

        if (gearManager != null)
        {
            // ★ギアチェンジされたら即座に攻撃をキャンセル！
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void Update()
    {
        // コンボタイマーの減算
        if (comboStep > 0)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                ResetCombo();
            }
        }

        // 攻撃入力があったら次の段へ派生！
        if (playerInput != null && playerInput.AttackPressed)
        {
            PerformComboAttack();
        }
    }

    private void PerformComboAttack()
    {
        // 1段目 ➔ 2段目 ➔ 3段目 ➔ 1段目... と進む
        comboStep++;
        if (comboStep > 3) comboStep = 1;

        comboTimer = comboResetTime;

        // Animatorの「Slash1」「Slash2」「Slash3」トリガーを叩く！
        anim.SetTrigger($"Slash{comboStep}");
    }

    /// <summary>
    /// コンボが時間切れで待機状態に戻る
    /// </summary>
    public void ResetCombo()
    {
        comboStep = 0;
        anim.Play("Sword_Idle"); // 待機モーションへ
    }

    /// <summary>
    /// ギアチェンジ時などに強制的に攻撃を中断する
    /// </summary>
    public void CancelAttack()
    {
        comboStep = 0;
        comboTimer = 0f;
        if (anim != null)
        {
            anim.Play("Sword_Idle");
        }
    }
}