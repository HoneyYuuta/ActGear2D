using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// メインギアとサブギアを独立して管理・切り替えするマネージャー
/// </summary>
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerMover))]
public class GearManager : MonoBehaviour
{
    [Header("ギアリスト（バランス、ファイター、アーマーを登録）")]
    [SerializeField] private List<GearData> gearList = new List<GearData>();

    private int mainGearIndex = 0;
    private int subGearIndex = 0; // ★サブギアのインデックス

    private PlayerMover mover;
    private GhostTrail ghostTrail;
    private IPlayerInput playerInput;

    // 現在のギア公開
    public GearData CurrentMainGear => (gearList.Count > 0) ? gearList[mainGearIndex] : null;
    public GearData CurrentSubGear => (gearList.Count > 0) ? gearList[subGearIndex] : null;

    // 後方互換性用
    public GearData CurrentGear => CurrentMainGear;

    // 切り替えイベント
    public event Action<GearType> OnGearChanged;       // メイン用（見た目連動）
    public event Action<GearType> OnSubGearChanged;    // ★サブ用（HUD連動）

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
        if (playerInput == null || gearList.Count <= 1) return;

        // メインギア切り替え (L2 / Q: 順送り, Z: 逆送り)
        if (playerInput.SwapGearPressed) RotateMainGear(1);
        else if (playerInput.SwapMainPrevPressed) RotateMainGear(-1);

        // ★サブギア切り替え (R2 / E: 順送り, C: 逆送り)
        if (playerInput.SwapSubGearPressed) RotateSubGear(1);
        else if (playerInput.SwapSubPrevPressed) RotateSubGear(-1);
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

        // サブギア切り替え通知（HUDへ）
        OnSubGearChanged?.Invoke(sub.gearType);
    }
}