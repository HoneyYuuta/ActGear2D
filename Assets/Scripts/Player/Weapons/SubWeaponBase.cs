using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 全サブ武器（水鉄砲バスター、気功・掌打、換装重火器）の共通基底クラス。
/// 
/// 主な担当機能：
/// 1. 共通コンポーネント（入力、Mover、GearManager）の自動取得
/// 2. サブ攻撃ボタンのチャージ計測とサブバランスパッシブ（チャージ速度倍率）の統合適用
/// 3. チャージ段階（Lv0〜Lv3）判定およびサブアーマー時のLv3封印解除判定
/// 4. チャージ段階アップ時の共通ポップアニメーション演出
/// 5. 子クラス用の各フェーズ拡張フック（PreUpdate, ExecuteSubWeapon, Glow, Reset等）の提供
/// =========================================================================================
/// </summary>
public abstract class SubWeaponBase : MonoBehaviour
{
    [Header("チャージ時間設定（秒）")]
    [SerializeField] protected float semiChargeTime = 0.4f;
    [SerializeField] protected float fullChargeTime = 0.9f;
    [SerializeField] protected float strongChargeTime = 1.5f;

    [Header("先行入力設定")]
    [SerializeField] protected float inputBufferWindow = 0.2f;

    protected IPlayerInput playerInput;
    protected PlayerMover mover;
    protected GearManager gearManager;
    protected PlayerController playerController;

    protected float chargeTimer = 0f;
    protected int currentChargeLevel = 0;
    protected bool isCharging = false;
    private float pendingExecutionTimer = 0f;
    private int pendingChargeLevel = 0;

    // 子クラスで上書き可能なチャージ受付可否および演出対象
    protected virtual bool CanCharge => true;
    protected virtual Transform ChargeFeedbackTarget => transform;

    // 共通参照の取得と子クラス固有初期化
    protected virtual void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        mover = GetComponentInParent<PlayerMover>();
        gearManager = GetComponentInParent<GearManager>();
        playerController = GetComponentInParent<PlayerController>();

        OnInit();
    }

    // オブジェクト無効化時の安全なチャージリセット
    protected virtual void OnDisable()
    {
        pendingExecutionTimer = 0f;
        pendingChargeLevel = 0;
        ResetCharge();
    }

    // 毎フレームの入力監視と期限付き先行入力・チャージ計測ループ
    protected virtual void Update()
    {
        if (PauseManager.IsPaused || GearManager.IsQuickSwapOpen) return;
        PreUpdate();

        if (playerInput == null) return;

        if (pendingExecutionTimer > 0f)
        {
            pendingExecutionTimer -= Time.deltaTime;
            if (pendingExecutionTimer <= 0f)
            {
                pendingChargeLevel = 0;
            }
        }

        // 自身の硬直中はチャージ不可だが、終了間際の押下は先行入力として記録
        if (!CanCharge)
        {
            if (playerInput.SubAttackPressed)
            {
                pendingExecutionTimer = inputBufferWindow;
                pendingChargeLevel = 0;
            }
            return;
        }

        bool isMainBusy = (playerController != null && playerController.IsMainAttacking);

        // 有効期限内の先行入力があり、かつメイン硬直が明けていれば即発動
        if (pendingExecutionTimer > 0f && !isMainBusy)
        {
            currentChargeLevel = pendingChargeLevel;
            pendingExecutionTimer = 0f;
            pendingChargeLevel = 0;
            ExecuteSubWeapon();
            ResetCharge();
            return;
        }

        if (playerInput.SubAttackHeld)
        {
            pendingExecutionTimer = 0f;
            isCharging = true;
            float chargeMultiplier = (gearManager != null) ? gearManager.ChargeSpeedMultiplier : 1.0f;
            chargeTimer += Time.deltaTime * chargeMultiplier;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                if (isMainBusy)
                {
                    pendingExecutionTimer = inputBufferWindow;
                    pendingChargeLevel = currentChargeLevel;
                    isCharging = false;
                    chargeTimer = 0f;
                    currentChargeLevel = 0;
                    OnResetCharge();
                }
                else
                {
                    ExecuteSubWeapon();
                    ResetCharge();
                }
            }
        }
    }

    // チャージ段階の判定とランクアップ演出
    protected virtual void UpdateChargeLevel()
    {
        bool canUseStrongCharge = (gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Armor);
        int prevLevel = currentChargeLevel;

        if (canUseStrongCharge && chargeTimer >= strongChargeTime) currentChargeLevel = 3;
        else if (chargeTimer >= fullChargeTime) currentChargeLevel = 2;
        else if (chargeTimer >= semiChargeTime) currentChargeLevel = 1;
        else currentChargeLevel = 0;

        if (currentChargeLevel > prevLevel)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ChargeLevelUp);
            Transform target = ChargeFeedbackTarget;
            if (target != null && target.gameObject.activeInHierarchy)
            {
                target.DOKill(complete: true);
                target.DOPunchScale(target.localScale * 0.2f, 0.12f, vibrato: 1);
            }
        }

        OnUpdateGlowColor();
    }

    // チャージ状態のリセット
    protected void ResetCharge()
    {
        isCharging = false;
        pendingExecutionTimer = 0f;
        pendingChargeLevel = 0;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        OnResetCharge();
    }

    // 子クラスが実装・上書きするフックメソッド群
    protected virtual void OnInit() { }
    protected virtual void PreUpdate() { }
    protected virtual void OnUpdateGlowColor() { }
    protected virtual void OnResetCharge() { }
    protected abstract void ExecuteSubWeapon();
}