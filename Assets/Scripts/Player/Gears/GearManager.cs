using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// メインギアとサブギアの独立管理・短押しローテーション切替・長押し時間停止クイックスロット・
/// パッシブ能力の提供を統括するクラス。
/// 
/// 主な担当機能：
/// 1. メインギア・サブギアの短押し切り替え（離した瞬間に1段階送り）
/// 2. ギア切替ボタン長押しによる時止めクイックスロット展開・上下リール選択・離して確定
/// 3. 見た目・HUD・物理パラメータ(Mover)へのギア情報伝達
/// 4. サブギア・バランス（チャージ時間短縮）＆ファイター（ダッシュキャンセル）の判定提供
/// 5. シナジー判定ヘルパー（IsSynergy）
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(PlayerController))]
[RequireComponent(typeof(PlayerMover))]
public class GearManager : MonoBehaviour
{
    private enum PendingSwapButton { None, MainNext, MainPrev, SubNext, SubPrev }

    [Header("ギアリスト（バランス、ファイター、アーマーを登録）")]
    [SerializeField] private List<GearData> gearList = new List<GearData>();

    [Header("サブギア・バランスのパッシブ設定")]
    [Tooltip("サブギアがバランスの時のチャージ速度倍率（1.25 = 20%短縮）")]
    [SerializeField] private float balanceSubChargeSpeed = 1.25f;

    [Header("長押しクイックスロット設定")]
    [SerializeField] private float quickSwapHoldThreshold = 0.18f;
    [SerializeField] private QuickGearSwapUI quickSwapUI;

    public static bool IsQuickSwapOpen { get; private set; }

    private int mainGearIndex = 0;
    private int subGearIndex = 0;

    private PendingSwapButton pendingButton = PendingSwapButton.None;
    private float holdTimer = 0f;
    private float savedTimeScale = 1f;
    private int slotMainIndex = 0;
    private int slotSubIndex = 0;

    private PlayerMover mover;
    private GhostTrail ghostTrail;
    private IPlayerInput playerInput;
    private PlayerHealth playerHealth;

    public GearData CurrentMainGear => (gearList.Count > 0) ? gearList[mainGearIndex] : null;
    public GearData CurrentSubGear => (gearList.Count > 0) ? gearList[subGearIndex] : null;
    public GearData CurrentGear => CurrentMainGear;

    public event Action<GearType> OnGearChanged;
    public event Action<GearType> OnSubGearChanged;

    // 全武器共通：サブギアがバランスならチャージ速度を倍率アップ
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

    // サブギアがファイターかどうかを判定するプロパティ（ダッシュ硬直キャンセル用）
    public bool IsSubFighter => CurrentSubGear != null && CurrentSubGear.gearType == GearType.Fighter;

    // 特定のメイン×サブの組み合わせ（シナジー）になっているかを判定する関数
    public bool IsSynergy(GearType main, GearType sub)
    {
        if (CurrentMainGear == null || CurrentSubGear == null) return false;
        return CurrentMainGear.gearType == main && CurrentSubGear.gearType == sub;
    }

    // 初期化およびQuickGearSwapUI自動検索
    void Awake()
    {
        IsQuickSwapOpen = false;
        mover = GetComponent<PlayerMover>();
        ghostTrail = GetComponent<GhostTrail>();
        playerInput = GetComponent<UnityPlayerInput>();
        playerHealth = GetComponent<PlayerHealth>();
        if (quickSwapUI == null) quickSwapUI = FindAnyObjectByType<QuickGearSwapUI>(FindObjectsInactive.Include);
    }

    // 初期ギア適用
    void Start()
    {
        if (gearList.Count > 0)
        {
            ApplyMainGear(playEffect: false);
            ApplySubGear(playEffect: false);
        }
    }

    // 破棄時のクイックスロットフラグと時間の安全復帰
    void OnDestroy()
    {
        if (IsQuickSwapOpen)
        {
            IsQuickSwapOpen = false;
            PauseManager.RestoreTimeScaleSafely(savedTimeScale > 0f ? savedTimeScale : 1f);
        }
    }

    // 短押し・長押し判定およびクイックスロット状態監視
    void Update()
    {
        if (PauseManager.IsPaused) return;
        if (playerInput == null || gearList.Count <= 1) return;
        if (playerHealth != null && playerHealth.CurrentHp <= 0) return;

        // クイックスロット展開中の監視
        if (IsQuickSwapOpen)
        {
            if (!IsPendingButtonStillHeld())
            {
                CloseQuickSwapAndApply();
            }
            return;
        }

        // 短押し／長押し判定の待機中
        if (pendingButton != PendingSwapButton.None)
        {
            if (IsPendingButtonStillHeld())
            {
                holdTimer += Time.unscaledDeltaTime;
                if (holdTimer >= quickSwapHoldThreshold && CanOpenQuickSwapNow())
                {
                    bool startMain = (pendingButton == PendingSwapButton.MainNext || pendingButton == PendingSwapButton.MainPrev);
                    OpenQuickSwap(startMain);
                }
            }
            else
            {
                ExecuteShortTapRotation(pendingButton);
                pendingButton = PendingSwapButton.None;
                holdTimer = 0f;
            }
            return;
        }

        // いずれかのギア切替ボタンが押された瞬間に待機開始
        if (playerInput.SwapGearPressed) StartPendingSwap(PendingSwapButton.MainNext);
        else if (playerInput.SwapMainPrevPressed) StartPendingSwap(PendingSwapButton.MainPrev);
        else if (playerInput.SwapSubGearPressed) StartPendingSwap(PendingSwapButton.SubNext);
        else if (playerInput.SwapSubPrevPressed) StartPendingSwap(PendingSwapButton.SubPrev);
    }

    // 押されたボタンの記憶と長押し計測開始
    private void StartPendingSwap(PendingSwapButton btn)
    {
        pendingButton = btn;
        holdTimer = 0f;
    }

    // 待機中のボタンが今も押し続けられているか判定
    private bool IsPendingButtonStillHeld()
    {
        return pendingButton switch
        {
            PendingSwapButton.MainNext => playerInput.SwapMainNextHeld,
            PendingSwapButton.MainPrev => playerInput.SwapMainPrevHeld,
            PendingSwapButton.SubNext => playerInput.SwapSubNextHeld,
            PendingSwapButton.SubPrev => playerInput.SwapSubPrevHeld,
            _ => false
        };
    }

    // スロー中やヒットストップ中でない安全な状態か判定
    private bool CanOpenQuickSwapNow()
    {
        return Time.timeScale >= 0.99f && !PauseManager.IsPaused;
    }

    // 短押し確定時の1段階ギア切り替え
    private void ExecuteShortTapRotation(PendingSwapButton btn)
    {
        switch (btn)
        {
            case PendingSwapButton.MainNext:
                RotateMainGear(1);
                break;
            case PendingSwapButton.MainPrev:
                RotateMainGear(-1);
                break;
            case PendingSwapButton.SubNext:
                RotateSubGear(1);
                break;
            case PendingSwapButton.SubPrev:
                RotateSubGear(-1);
                break;
        }
    }

    // 時を止めて左上HUDクイックスロットを展開
    private void OpenQuickSwap(bool startWithMain)
    {
        savedTimeScale = (Time.timeScale > 0f) ? Time.timeScale : 1f;
        IsQuickSwapOpen = true;
        Time.timeScale = 0f;

        slotMainIndex = mainGearIndex;
        slotSubIndex = subGearIndex;

        if (quickSwapUI == null) quickSwapUI = FindAnyObjectByType<QuickGearSwapUI>(FindObjectsInactive.Include);
        if (quickSwapUI != null)
        {
            quickSwapUI.Open(this, startWithMain, slotMainIndex, slotSubIndex);
        }
    }

    // クイックスロットUI側での上下選択結果を受け取る
    public void UpdateQuickSwapSelection(int mainIdx, int subIdx)
    {
        slotMainIndex = (mainIdx % gearList.Count + gearList.Count) % gearList.Count;
        slotSubIndex = (subIdx % gearList.Count + gearList.Count) % gearList.Count;
    }

    // ボタンを離した時に変更があればギアを確定適用し、時間を再開
    private void CloseQuickSwapAndApply()
    {
        bool mainChanged = (slotMainIndex != mainGearIndex);
        bool subChanged = (slotSubIndex != subGearIndex);

        IsQuickSwapOpen = false;
        pendingButton = PendingSwapButton.None;
        holdTimer = 0f;

        Time.timeScale = savedTimeScale > 0f ? savedTimeScale : 1f;

        if (quickSwapUI != null)
        {
            quickSwapUI.Close();
        }

        if (mainChanged)
        {
            mainGearIndex = slotMainIndex;
            ApplyMainGear(playEffect: true);
        }
        if (subChanged)
        {
            subGearIndex = slotSubIndex;
            ApplySubGear(playEffect: !mainChanged);
        }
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

    // メインギア順・逆ローテーション
    public void RotateMainGear(int dir)
    {
        mainGearIndex = (mainGearIndex + dir + gearList.Count) % gearList.Count;
        ApplyMainGear(playEffect: true);
    }

    // サブギア順・逆ローテーション
    public void RotateSubGear(int dir)
    {
        subGearIndex = (subGearIndex + dir + gearList.Count) % gearList.Count;
        ApplySubGear(playEffect: true);
    }

    // メインギアの能力・残像・演出反映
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

    // サブギアの反映と通知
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