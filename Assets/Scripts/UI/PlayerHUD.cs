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

    private void UpdateMainGearDisplay(GearType gearType)
    {
        SetGearText(mainGearText, "MAIN", gearType);
    }

    private void UpdateSubGearDisplay(GearType gearType)
    {
        SetGearText(subGearText, "SUB", gearType);
    }

    private void SetGearText(TextMeshProUGUI label, string prefix, GearType gearType)
    {
        if (label == null) return;

        label.transform.DOKill(complete: true);
        label.transform.DOPunchScale(Vector3.one * 0.15f, 0.12f, vibrato: 1);

        string nameStr = gearType switch
        {
            GearType.Balance => "BALANCE",
            GearType.Fighter => "FIGHTER",
            GearType.Armor => "ARMOR",
            _ => "NONE"
        };

        Color color = gearType switch
        {
            GearType.Balance => new Color(0.2f, 0.8f, 1f),
            GearType.Fighter => new Color(1f, 0.3f, 0.2f),
            GearType.Armor => new Color(1f, 0.85f, 0.2f),
            _ => Color.white
        };

        label.text = $"{prefix}: {nameStr}";
        label.color = color;
    }
}