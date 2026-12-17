using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// プレイヤーのHPゲージとメイン/サブギア表示を管理するHUD
/// </summary>
public class PlayerHUD : MonoBehaviour
{
    [Header("プレイヤー参照")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private GearManager gearManager;

    private bool isQuickSwapPrefixOnly = false;

    [Header("HPバーUI")]
    [SerializeField] private Image hpFillImage;
    [SerializeField] private float hpAnimationDuration = 0.25f;

    [Header("ギア表示UI")]
    [SerializeField] private TextMeshProUGUI mainGearText; // メインギア表示
    [SerializeField] private TextMeshProUGUI subGearText;  // ★サブギア表示

    void Start()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayBGM(BGMType.Stage);
        }

        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (gearManager == null) gearManager = FindFirstObjectByType<GearManager>();

        if (playerHealth != null)
        {
            playerHealth.OnHpChanged += UpdateHpBar;
            UpdateHpBar(playerHealth.CurrentHp, playerHealth.MaxHp);
        }

        if (gearManager != null)
        {
            gearManager.OnGearChanged += UpdateMainGearDisplay;
            gearManager.OnSubGearChanged += UpdateSubGearDisplay;

            if (gearManager.CurrentMainGear != null) UpdateMainGearDisplay(gearManager.CurrentMainGear.gearType);
            if (gearManager.CurrentSubGear != null) UpdateSubGearDisplay(gearManager.CurrentSubGear.gearType);
        }
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnHpChanged -= UpdateHpBar;
        if (gearManager != null)
        {
            gearManager.OnGearChanged -= UpdateMainGearDisplay;
            gearManager.OnSubGearChanged -= UpdateSubGearDisplay;
        }
    }

    private void UpdateHpBar(int currentHp, int maxHp)
    {
        if (hpFillImage == null || maxHp <= 0) return;
        float targetFill = (float)currentHp / maxHp;

        hpFillImage.DOKill();
        hpFillImage.DOFillAmount(targetFill, hpAnimationDuration)
                   .SetEase(Ease.OutQuad)
                   .SetUpdate(true);
    }

    // クイックスロット展開中の「MAIN: / SUB:」のみ表示モードを切り替え
    public void SetQuickSwapPrefixOnly(bool prefixOnly)
    {
        isQuickSwapPrefixOnly = prefixOnly;

        if (prefixOnly)
        {
            if (mainGearText != null && gearManager != null && gearManager.CurrentMainGear != null)
            {
                mainGearText.text = "MAIN:";
                mainGearText.color = GetGearColor(gearManager.CurrentMainGear.gearType);
            }
            if (subGearText != null && gearManager != null && gearManager.CurrentSubGear != null)
            {
                subGearText.text = "SUB:";
                subGearText.color = GetGearColor(gearManager.CurrentSubGear.gearType);
            }
        }
        else
        {
            if (gearManager != null)
            {
                if (gearManager.CurrentMainGear != null) SetGearTextImmediate(mainGearText, "MAIN", gearManager.CurrentMainGear.gearType);
                if (gearManager.CurrentSubGear != null) SetGearTextImmediate(subGearText, "SUB", gearManager.CurrentSubGear.gearType);
            }
        }
    }

    // メインギア表示更新
    private void UpdateMainGearDisplay(GearType gearType)
    {
        if (isQuickSwapPrefixOnly) return;
        SetGearText(mainGearText, "MAIN", gearType);
    }

    // サブギア表示更新
    private void UpdateSubGearDisplay(GearType gearType)
    {
        if (isQuickSwapPrefixOnly) return;
        SetGearText(subGearText, "SUB", gearType);
    }

    // ポップ演出付きでギアテキスト更新
    private void SetGearText(TextMeshProUGUI label, string prefix, GearType gearType)
    {
        if (label == null) return;

        label.transform.DOKill(complete: true);
        label.transform.DOPunchScale(Vector3.one * 0.15f, 0.12f, vibrato: 1);
        SetGearTextImmediate(label, prefix, gearType);
    }

    // 演出なしで即座にギアテキストと色を反映
    private void SetGearTextImmediate(TextMeshProUGUI label, string prefix, GearType gearType)
    {
        if (label == null) return;

        string nameStr = gearType switch
        {
            GearType.Balance => "BALANCE",
            GearType.Fighter => "FIGHTER",
            GearType.Armor => "ARMOR",
            _ => "NONE"
        };

        label.text = $"{prefix}: {nameStr}";
        label.color = GetGearColor(gearType);
    }

    // ギア種別ごとのテーマカラー取得
    private Color GetGearColor(GearType gearType)
    {
        return gearType switch
        {
            GearType.Balance => new Color(0.2f, 0.8f, 1f),
            GearType.Fighter => new Color(1f, 0.3f, 0.2f),
            GearType.Armor => new Color(1f, 0.85f, 0.2f),
            _ => Color.white
        };
    }
}