using UnityEngine;
using DG.Tweening;

/// <summary>
/// ギア切り替えに連動して、浮遊武器や装飾の表示/非表示・サイズ・レイヤー順を完全制御するクラス
/// （未保存トラブルや設定巻き戻りを100%防ぐ完全防御設計）
/// </summary>
public class PlayerVisualController : MonoBehaviour
{
    [Header("バランス用パーツ")]
    [SerializeField] private GameObject weaponsBalance;

    [Header("ファイター用パーツ")]
    [SerializeField] private GameObject weaponsFighter;
    [SerializeField] private GameObject decoHeadband;
    [SerializeField] private Vector3 headbandScale = new Vector3(1f, 0.1f, 1f); // ★ハチマキのサイズをコード側で固定保証！

    [Header("アーマー用パーツ")]
    [SerializeField] private GameObject weaponsArmor;
    [SerializeField] private GameObject decoBackpack;
    [SerializeField] private Vector3 backpackScale = new Vector3(0.8f, 1f, 1f); // ★バックパックのサイズを固定保証！
    [SerializeField] private int backpackSortingOrder = -2;                     // ★顔の後ろ（-2）に配置することを保証！

    private GearManager gearManager;

    void Awake()
    {
        gearManager = GetComponent<GearManager>();
        gearManager.OnGearChanged += UpdateVisuals;
    }

    void OnDestroy()
    {
        if (gearManager != null)
        {
            gearManager.OnGearChanged -= UpdateVisuals;
        }
    }

    private void UpdateVisuals(GearType gearType)
    {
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

    private void SetAllInactive()
    {
        if (weaponsBalance) weaponsBalance.SetActive(false);
        if (weaponsFighter) weaponsFighter.SetActive(false);
        if (decoHeadband) decoHeadband.SetActive(false);
        if (weaponsArmor) weaponsArmor.SetActive(false);
        if (decoBackpack) decoBackpack.SetActive(false);
    }

    private void ActivatePart(GameObject part)
    {
        if (part == null) return;
        part.SetActive(true);
        part.transform.DOKill(complete: true);
        part.transform.DOPunchScale(part.transform.localScale * 0.25f, 0.15f, vibrato: 1, elasticity: 0.5f);
    }

    private void ActivateHeadband()
    {
        if (decoHeadband == null) return;
        decoHeadband.SetActive(true);
        decoHeadband.transform.DOKill(complete: true);

        // ★強制的に本来の細長いサイズ（Y: 0.1）を適用！
        decoHeadband.transform.localScale = headbandScale;
        decoHeadband.transform.DOPunchScale(headbandScale * 0.25f, 0.15f, vibrato: 1, elasticity: 0.5f);
    }

    private void ActivateBackpack()
    {
        if (decoBackpack == null) return;
        decoBackpack.SetActive(true);
        decoBackpack.transform.DOKill(complete: true);

        // ★強制的に本来のサイズ（X: 0.8）と、顔の裏側（レイヤー順: -2）を適用！
        decoBackpack.transform.localScale = backpackScale;
        var sr = decoBackpack.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sr.sortingOrder = backpackSortingOrder;
        }

        decoBackpack.transform.DOPunchScale(backpackScale * 0.25f, 0.15f, vibrato: 1, elasticity: 0.5f);
    }
}