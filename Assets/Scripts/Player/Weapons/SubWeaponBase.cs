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

    protected IPlayerInput playerInput;
    protected PlayerMover mover;
    protected GearManager gearManager;

    protected float chargeTimer = 0f;
    protected int currentChargeLevel = 0;
    protected bool isCharging = false;

    // 子クラスで上書き可能なチャージ受付可否フラグ
    protected virtual bool CanCharge => true;
    protected virtual Transform ChargeFeedbackTarget => transform;

    // 共通参照の取得と子クラス固有初期化
    protected virtual void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        mover = GetComponentInParent<PlayerMover>();
        gearManager = GetComponentInParent<GearManager>();

        OnInit();
    }

    // オブジェクト無効化時の安全なチャージリセット
    protected virtual void OnDisable()
    {
        ResetCharge();
    }

    // 毎フレームの入力監視とチャージ計測ループ
    protected virtual void Update()
    {
        PreUpdate();

        if (playerInput == null || !CanCharge) return;

        if (playerInput.SubAttackHeld)
        {
            isCharging = true;
            float chargeMultiplier = (gearManager != null) ? gearManager.ChargeSpeedMultiplier : 1.0f;
            chargeTimer += Time.deltaTime * chargeMultiplier;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                ExecuteSubWeapon();
                ResetCharge();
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