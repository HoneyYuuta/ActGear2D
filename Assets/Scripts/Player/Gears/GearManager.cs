using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// メインギアを3つローテーション（バランス→ファイター→アーマー）で切り替えるマネージャー
/// </summary>
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerMover))]
public class GearManager : MonoBehaviour
{
    [Header("ギアリスト（バランス、ファイター、アーマーを登録）")]
    [SerializeField] private List<GearData> gearList = new List<GearData>();

    private int currentGearIndex = 0;
    private PlayerMover mover;
    private GhostTrail ghostTrail;
    private IPlayerInput playerInput;

    public GearData CurrentGear => (gearList.Count > 0) ? gearList[currentGearIndex] : null;

    public event System.Action<GearType> OnGearChanged;

    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        ghostTrail = GetComponent<GhostTrail>();
        playerInput = GetComponent<UnityPlayerInput>();
    }

    void Start()
    {
        if (gearList.Count > 0)
        {
            ApplyCurrentGear(playEffect: false);
        }
    }

    void Update()
    {
        // ギア切り替え入力（Qキー または Lトリガー）
        if (playerInput.SwapGearPressed && gearList.Count > 1)
        {
            RotateGear();
        }
    }

    /// <summary>
    /// 次のギアへ順繰りに切り替える（ループ）
    /// </summary>
    public void RotateGear()
    {
        currentGearIndex = (currentGearIndex + 1) % gearList.Count;

        Debug.Log($"【ギアチェンジ！】現在のメインギア: {CurrentGear.gearName}");

        ApplyCurrentGear(playEffect: true);
    }

    private void ApplyCurrentGear(bool playEffect)
    {
        GearData gear = CurrentGear;
        if (gear == null) return;

        // 1. 移動物理パラメータを更新
        mover.ApplyGearStats(gear);

        // 2. 残像の色をメインギアの色に変更！
        if (ghostTrail != null)
        {
            ghostTrail.CurrentTrailColor = gear.trailColor;
        }

        // 3. DOTween演出：ギア切り替えポップ
        if (playEffect)
        {
            transform.DOKill(complete: true);
            transform.localScale = new Vector3(mover.FacingDirection, 1f, 1f);
            transform.DOPunchScale(new Vector3(0.25f, 0.25f, 0f), 0.15f, vibrato: 1, elasticity: 0.5f);

            // これを追加：見た目担当へ「このギアに変身したよ！」と通知
            OnGearChanged?.Invoke(gear.gearType);
        }
    }
}