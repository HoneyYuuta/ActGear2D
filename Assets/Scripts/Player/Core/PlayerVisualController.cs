using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// メインギアの切り替えに連動して、自機本体のスプライト（通常・被弾差分）、
/// 浮遊武器、および装飾パーツの表示・非表示・サイズ・レイヤー順を制御するクラス。
/// =========================================================================================
/// </summary>
public class PlayerVisualController : MonoBehaviour
{
    [Header("本体スプライト参照（未設定時は元の画像を維持）")]
    [SerializeField] private SpriteRenderer bodyRenderer;
    [SerializeField] private Sprite balanceBodySprite;
    [SerializeField] private Sprite balanceDamagedSprite;
    [SerializeField] private Sprite fighterBodySprite;
    [SerializeField] private Sprite fighterDamagedSprite;
    [SerializeField] private Sprite armorBodySprite;
    [SerializeField] private Sprite armorDamagedSprite;

    [Header("バランス用パーツ")]
    [SerializeField] private GameObject weaponsBalance;

    [Header("ファイター用パーツ")]
    [SerializeField] private GameObject weaponsFighter;
    [SerializeField] private GameObject decoHeadband;
    [SerializeField] private Vector3 headbandScale = new Vector3(1f, 0.1f, 1f);

    [Header("アーマー用パーツ")]
    [SerializeField] private GameObject weaponsArmor;
    [SerializeField] private GameObject decoBackpack;
    [SerializeField] private Vector3 backpackScale = new Vector3(0.8f, 1f, 1f);
    [SerializeField] private int backpackSortingOrder = -2;

    private GearManager gearManager;
    private PlayerHealth playerHealth;
    private Sprite defaultBodySprite;
    private GearType currentGearType = GearType.Balance;

    // 現在のギアに応じた通常時の本体スプライトを返す
    public Sprite CurrentNormalSprite => GetNormalSpriteForGear(currentGearType);

    // 参照初期化とギア変更イベント購読
    void Awake()
    {
        gearManager = GetComponent<GearManager>();
        playerHealth = GetComponent<PlayerHealth>();
        if (bodyRenderer == null) bodyRenderer = GetComponent<SpriteRenderer>();
        if (bodyRenderer != null) defaultBodySprite = bodyRenderer.sprite;

        if (gearManager != null)
        {
            gearManager.OnGearChanged += UpdateVisuals;
        }
    }

    // 破棄時のイベント解除
    void OnDestroy()
    {
        if (gearManager != null)
        {
            gearManager.OnGearChanged -= UpdateVisuals;
        }
    }

    // 現在のギアに応じた被弾時スプライトを返す（未設定時は共通のフォールバックを返す）
    public Sprite GetDamagedSprite(Sprite fallbackDamagedSprite)
    {
        Sprite gearDamaged = currentGearType switch
        {
            GearType.Balance => balanceDamagedSprite,
            GearType.Fighter => fighterDamagedSprite,
            GearType.Armor => armorDamagedSprite,
            _ => null
        };
        return (gearDamaged != null) ? gearDamaged : fallbackDamagedSprite;
    }

    // 指定ギアの通常本体スプライトを取得
    private Sprite GetNormalSpriteForGear(GearType gearType)
    {
        Sprite s = gearType switch
        {
            GearType.Balance => balanceBodySprite,
            GearType.Fighter => fighterBodySprite,
            GearType.Armor => armorBodySprite,
            _ => null
        };
        return (s != null) ? s : defaultBodySprite;
    }

    // ギア切り替え時の本体画像・武器・装飾一括更新
    private void UpdateVisuals(GearType gearType)
    {
        currentGearType = gearType;
        UpdateBodySprite();
        SetAllInactive();

        switch (gearType)
        {
            case GearType.Balance:
                ActivatePart(weaponsBalance);
                break;

            case GearType.Fighter:
                ActivatePart(weaponsFighter);
                ActivateHeadband();
                break;

            case GearType.Armor:
                ActivatePart(weaponsArmor);
                ActivateBackpack();
                break;
        }
    }

    // 本体スプライトを現在のギア（および被弾状態）に合わせて反映
    private void UpdateBodySprite()
    {
        if (bodyRenderer == null) return;

        if (playerHealth != null && playerHealth.IsShowingDamagedSprite)
        {
            Sprite dmg = GetDamagedSprite(playerHealth.DefaultDamagedSprite);
            if (dmg != null)
            {
                bodyRenderer.sprite = dmg;
                return;
            }
        }

        Sprite normal = CurrentNormalSprite;
        if (normal != null)
        {
            bodyRenderer.sprite = normal;
        }
    }

    // 武器・装飾の事前一括非表示
    private void SetAllInactive()
    {
        if (weaponsBalance) weaponsBalance.SetActive(false);
        if (weaponsFighter) weaponsFighter.SetActive(false);
        if (decoHeadband) decoHeadband.SetActive(false);
        if (weaponsArmor) weaponsArmor.SetActive(false);
        if (decoBackpack) decoBackpack.SetActive(false);
    }

    // 武器パーツの有効化とポップ演出
    private void ActivatePart(GameObject part)
    {
        if (part == null) return;
        part.SetActive(true);
        part.transform.DOKill(complete: true);
        part.transform.DOPunchScale(part.transform.localScale * 0.25f, 0.15f, vibrato: 1, elasticity: 0.5f);
    }

    // ファイター用ハチマキ装飾の有効化
    private void ActivateHeadband()
    {
        if (decoHeadband == null) return;
        decoHeadband.SetActive(true);
        decoHeadband.transform.DOKill(complete: true);

        decoHeadband.transform.localScale = headbandScale;
        decoHeadband.transform.DOPunchScale(headbandScale * 0.25f, 0.15f, vibrato: 1, elasticity: 0.5f);
    }

    // アーマー用バックパックの有効化とサイズ・描画順保証
    private void ActivateBackpack()
    {
        if (decoBackpack == null) return;
        decoBackpack.SetActive(true);
        decoBackpack.transform.DOKill(complete: true);

        decoBackpack.transform.localScale = backpackScale;
        var sr = decoBackpack.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.sortingOrder = backpackSortingOrder;
        }

        decoBackpack.transform.DOPunchScale(backpackScale * 0.25f, 0.15f, vibrato: 1, elasticity: 0.5f);
    }
}