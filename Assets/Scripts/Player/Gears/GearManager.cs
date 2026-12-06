using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// メインギアとサブギアの独立管理・スワップ・パッシブ能力の提供を統括するクラス。
/// 
/// 主な担当機能：
/// 1. メインギア(L2/Q/Z)とサブギア(R2/E/C)の独立ローテーション切り替え
/// 2. 見た目・HUD・物理パラメータ(Mover)へのギア情報伝達
/// 3. サブギア・バランスのパッシブ（チャージ時間短縮）
/// 4. ★サブギア・ファイターの判定提供（IsSubFighter）：ダッシュ硬直キャンセルの判定に使用
/// 5. シナジー判定ヘルパー（IsSynergy）
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerMover))]
public class GearManager : MonoBehaviour
{
    [Header("ギアリスト（バランス、ファイター、アーマーを登録）")]
    [SerializeField] private List<GearData> gearList = new List<GearData>();

    [Header("サブギア・バランスのパッシブ設定")]
    [Tooltip("サブギアがバランスの時のチャージ速度倍率（1.25 = 20%短縮）")]
    [SerializeField] private float balanceSubChargeSpeed = 1.25f;

    private int mainGearIndex = 0;
    private int subGearIndex = 0;

    private PlayerMover mover;
    private GhostTrail ghostTrail;
    private IPlayerInput playerInput;

    public GearData CurrentMainGear => (gearList.Count > 0) ? gearList[mainGearIndex] : null;
    public GearData CurrentSubGear => (gearList.Count > 0) ? gearList[subGearIndex] : null;
    public GearData CurrentGear => CurrentMainGear;

    public event Action<GearType> OnGearChanged;
    public event Action<GearType> OnSubGearChanged;

    /// <summary>
    /// 全武器共通：サブギアがバランスならチャージ速度を倍率アップ
    /// </summary>
    public float ChargeSpeedMultiplier
    {
        get
        {
            if (CurrentSubGear != null && CurrentSubGear.gearType == GearType.Balance)
            {
                return balanceSubChargeSpeed;
            }
            return 1.0f;
        }
    }

    /// <summary>
    /// ★サブギアがファイターかどうかを判定するプロパティ（ダッシュ硬直キャンセル用）
    /// </summary>
    public bool IsSubFighter => CurrentSubGear != null && CurrentSubGear.gearType == GearType.Fighter;

    /// <summary>
    /// 特定のメイン×サブの組み合わせ（シナジー）になっているかを判定する関数
    /// </summary>
    public bool IsSynergy(GearType main, GearType sub)
    {
        if (CurrentMainGear == null || CurrentSubGear == null) return false;
        return CurrentMainGear.gearType == main && CurrentSubGear.gearType == sub;
    }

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
            ApplyMainGear(playEffect: false);
            ApplySubGear(playEffect: false);
        }
    }

    void Update()
    {
        if (PauseManager.IsPaused) return;
        if (playerInput == null || gearList.Count <= 1) return;

        // メインギア切り替え
        if (playerInput.SwapGearPressed) RotateMainGear(1);
        else if (playerInput.SwapMainPrevPressed) RotateMainGear(-1);

        // サブギア切り替え
        if (playerInput.SwapSubGearPressed) RotateSubGear(1);
        else if (playerInput.SwapSubPrevPressed) RotateSubGear(-1);
    }

    // ポーズメニュー等からインデックス指定でメインギアを変更
    public void SetMainGear(int index)
    {
        if (gearList.Count == 0) return;
        mainGearIndex = (index % gearList.Count + gearList.Count) % gearList.Count;
        ApplyMainGear(playEffect: true);
    }

    // ポーズメニュー等からインデックス指定でサブギアを変更
    public void SetSubGear(int index)
    {
        if (gearList.Count == 0) return;
        subGearIndex = (index % gearList.Count + gearList.Count) % gearList.Count;
        ApplySubGear(playEffect: true);
    }

    public void RotateMainGear(int dir)
    {
        mainGearIndex = (mainGearIndex + dir + gearList.Count) % gearList.Count;
        Debug.Log($"【メインギア！】{CurrentMainGear.gearName}");
        ApplyMainGear(playEffect: true);
    }

    public void RotateSubGear(int dir)
    {
        subGearIndex = (subGearIndex + dir + gearList.Count) % gearList.Count;
        Debug.Log($"【サブギア！】{CurrentSubGear.gearName}");
        ApplySubGear(playEffect: true);
    }

    private void ApplyMainGear(bool playEffect)
    {
        GearData gear = CurrentMainGear;
        if (gear == null) return;

        mover.ApplyGearStats(gear);

        if (ghostTrail != null)
        {
            ghostTrail.CurrentTrailColor = gear.trailColor;
        }

        if (playEffect)
        {
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlaySE(SoundType.GearSwap);
            }

            transform.DOKill(complete: true);
            transform.localScale = new Vector3(mover.FacingDirection, 1f, 1f);
            transform.DOPunchScale(new Vector3(0.25f, 0.25f, 0f), 0.15f, vibrato: 1, elasticity: 0.5f);
        }

        OnGearChanged?.Invoke(gear.gearType);
    }

    private void ApplySubGear(bool playEffect)
    {
        GearData sub = CurrentSubGear;
        if (sub == null) return;

        if (playEffect && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.GearSwap);
        }

        OnSubGearChanged?.Invoke(sub.gearType);
    }
}