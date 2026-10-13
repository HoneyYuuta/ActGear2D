using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// プレイヤーのHPゲージとギア表示を管理するUIクラス
/// （DOTweenによる滑らかなHP減少アニメーション付き）
/// </summary>
public class PlayerHUD : MonoBehaviour
{
    [Header("プレイヤー参照")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private GearManager gearManager;

    [Header("HPバーUI")]
    [SerializeField] private Image hpFillImage;
    [SerializeField] private float hpAnimationDuration = 0.25f; // バーがスーッと減る時間

    [Header("ギア表示UI")]
    [SerializeField] private TextMeshProUGUI gearText;

    void Start()
    {
        // プレイヤーの参照を自動取得（未設定の場合）
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (gearManager == null) gearManager = FindFirstObjectByType<GearManager>();

        // イベント購読（通知が来たらUIを更新！）
        if (playerHealth != null)
        {
            playerHealth.OnHpChanged += UpdateHpBar;
            // 初期HPを反映
            UpdateHpBar(playerHealth.CurrentHp, playerHealth.MaxHp);
        }

        if (gearManager != null)
        {
            gearManager.OnGearChanged += UpdateGearDisplay;
            // 初期ギアを反映
            if (gearManager.CurrentGear != null)
            {
                UpdateGearDisplay(gearManager.CurrentGear.gearType);
            }
        }
    }

    void OnDestroy()
    {
        // イベント解除
        if (playerHealth != null) playerHealth.OnHpChanged -= UpdateHpBar;
        if (gearManager != null) gearManager.OnGearChanged -= UpdateGearDisplay;
    }

    /// <summary>
    /// HPバーをDOTweenで滑らかにアニメーション更新
    /// </summary>
    private void UpdateHpBar(int currentHp, int maxHp)
    {
        if (hpFillImage == null || maxHp <= 0) return;

        float targetFill = (float)currentHp / maxHp;

        // ★DOTweenでスーッと滑らかにゲージを減らす！
        hpFillImage.DOKill();
        hpFillImage.DOFillAmount(targetFill, hpAnimationDuration)
                   .SetEase(Ease.OutQuad)
                   .SetUpdate(true); // ヒットストップ中も動くように
    }

    /// <summary>
    /// ギア名とテキストカラーを更新
    /// </summary>
    private void UpdateGearDisplay(GearType gearType)
    {
        if (gearText == null) return;

        gearText.transform.DOKill(complete: true);
        gearText.transform.DOPunchScale(Vector3.one * 0.2f, 0.15f, vibrato: 1);

        switch (gearType)
        {
            case GearType.Balance:
                gearText.text = "GEAR: BALANCE";
                gearText.color = new Color(0.2f, 0.8f, 1f); // シアン
                break;

            case GearType.Fighter:
                gearText.text = "GEAR: FIGHTER";
                gearText.color = new Color(1f, 0.3f, 0.2f); // 赤/オレンジ
                break;

            case GearType.Armor:
                gearText.text = "GEAR: ARMOR";
                gearText.color = new Color(1f, 0.85f, 0.2f); // ゴールド/黄色
                break;
        }
    }
}