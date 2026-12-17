using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 近接メイン武器（SwordCombat・FighterCombat）の共通基盤クラス。
/// 
/// 主な担当機能：
/// 1. 共通コンポーネント参照の取得およびギア変更時のキャンセル登録
/// 2. 攻撃ボタン長押しによるチャージ計測（Lv0〜Lv3）・サブバランス速度倍率・発光制御
/// 3. 期限付き先行入力（inputBufferWindow）およびサブ武器硬直との相互干渉防止
/// 4. コンボ途中段の先行入力繋ぎ・空中専用攻撃分岐・壁ずり反転の共通制御
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Animator))]
public abstract class MeleeCombatBase : MonoBehaviour
{
    [Header("チャージ所要時間（秒）")]
    [SerializeField] protected float semiChargeTime = 0.4f;
    [SerializeField] protected float fullChargeTime = 0.9f;
    [SerializeField] protected float strongChargeTime = 1.5f;

    [Header("共通演出・先行入力設定")]
    [SerializeField] protected float stepForwardForce = 0.15f;
    [SerializeField] protected float inputBufferWindow = 0.2f;
    [Tooltip("攻撃モーション終了後、待機状態からでも次のコンボ段へ繋がる猶予時間（秒）")]
    [SerializeField] protected float comboGraceWindow = 0.3f;

    protected Animator anim;
    protected IPlayerInput playerInput;
    protected GearManager gearManager;
    protected PlayerMover mover;
    protected PlayerHealth playerHealth;
    protected PlayerController playerController;

    protected int comboStep = 0;
    protected float actionTimer = 0f;
    protected float currentActionDuration = 0f;
    protected bool isAttacking = false;
    protected bool hasBufferedNextAttack = false;

    protected float chargeTimer = 0f;
    protected int currentChargeLevel = 0;
    protected bool isCharging = false;
    protected float pendingReleaseTimer = 0f;
    protected int pendingChargeLevel = 0;
    protected int savedComboStep = 0;
    protected float comboGraceTimer = 0f;
    protected int airComboStep = 0;
    protected bool isAirComboGrace = false;

    public virtual bool IsAttacking => isAttacking;
    protected virtual int MaxComboStep => 3;
    protected virtual int MaxAirComboStep => 1;
    protected virtual float ComboChainDelay => 0.1f;
    protected virtual bool IsInSpecialPhase => false;
    protected virtual bool IsSelfBusy => IsAttacking;

    // 共通コンポーネント取得とギア変更イベント登録
    protected virtual void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();
        playerHealth = GetComponentInParent<PlayerHealth>();
        playerController = GetComponentInParent<PlayerController>();

        OnAwake();

        if (gearManager != null)
        {
            gearManager.OnGearChanged += HandleMainGearChanged;
        }
    }

    // オブジェクト無効化時にチャージ・先行入力・コンボ猶予を安全リセット
    protected virtual void OnDisable()
    {
        OnCustomDisable();
        pendingReleaseTimer = 0f;
        ResetComboGrace();
        ResetCharge();
    }

    // 破棄時のイベント解除
    protected virtual void OnDestroy()
    {
        if (gearManager != null)
        {
            gearManager.OnGearChanged -= HandleMainGearChanged;
        }
        OnCustomDestroy();
    }

    // メインギア変更時の攻撃強制キャンセル
    private void HandleMainGearChanged(GearType gear)
    {
        CancelAttack(resetCharge: true);
    }

    // 毎フレームのコンボ時間管理・ディレイ猶予監視・チャージ計測・期限付き先行入力制御
    protected virtual void Update()
    {
        if (PauseManager.IsPaused || GearManager.IsQuickSwapOpen) return;
        OnPreUpdate();

        if (ShouldPauseCombatUpdate()) return;

        // 待機中のコンボ猶予タイマー監視（地上コンボは空中で解除、空中コンボは着地で解除）
        if (comboGraceTimer > 0f)
        {
            comboGraceTimer -= Time.deltaTime;
            bool invalidState = isAirComboGrace
                ? (mover != null && (mover.IsGrounded || mover.IsDashing || mover.IsKnockedBack))
                : (mover != null && (!mover.IsGrounded || mover.IsDashing || mover.IsKnockedBack));
            bool subBusy = (playerController != null && playerController.IsSubAttacking);

            if (comboGraceTimer <= 0f || invalidState || subBusy)
            {
                ResetComboGrace();
            }
        }

        if (OnUpdateActiveAttack()) return;

        if (isAttacking)
        {
            actionTimer += Time.deltaTime;

            bool isAirSpecial = mover != null && !mover.IsGrounded && IsSubBalance();

            // 現在の技のActionDurationが終わってから、先行入力があれば次段へ、無ければ猶予を残して待機へ戻す
            if (actionTimer >= currentActionDuration)
            {
                if (hasBufferedNextAttack)
                {
                    hasBufferedNextAttack = false;
                    if (isAirSpecial && airComboStep >= 1 && airComboStep < MaxAirComboStep)
                    {
                        PerformAirSpecial();
                        return;
                    }
                    if (!isAirSpecial && comboStep >= 1 && comboStep < MaxComboStep)
                    {
                        PerformNextComboStep();
                        return;
                    }
                }

                int finishedStep = isAirSpecial ? airComboStep : comboStep;
                int maxStep = isAirSpecial ? MaxAirComboStep : MaxComboStep;
                ReturnToIdle();

                if (finishedStep >= 1 && finishedStep < maxStep && mover != null)
                {
                    if (isAirSpecial && !mover.IsGrounded)
                    {
                        savedComboStep = finishedStep;
                        comboGraceTimer = comboGraceWindow;
                        isAirComboGrace = true;
                    }
                    else if (!isAirSpecial && mover.IsGrounded)
                    {
                        savedComboStep = finishedStep;
                        comboGraceTimer = comboGraceWindow;
                        isAirComboGrace = false;
                    }
                }
            }
        }

        if (playerInput == null) return;

        if (pendingReleaseTimer > 0f)
        {
            pendingReleaseTimer -= Time.deltaTime;
            if (pendingReleaseTimer <= 0f)
            {
                pendingChargeLevel = 0;
            }
        }

        bool isSubBusy = (playerController != null && playerController.IsSubAttacking);
        bool isSelfBusy = IsSelfBusy;

        // 有効期限内の先行入力を硬直明けに実行
        if (pendingReleaseTimer > 0f && !isSelfBusy && !isSubBusy)
        {
            int levelToRun = pendingChargeLevel;
            pendingReleaseTimer = 0f;
            pendingChargeLevel = 0;

            if (levelToRun > 0)
            {
                ResetComboGrace();
                ReleaseChargeAttack(levelToRun);
            }
            else if (mover == null || !mover.IsDashing)
            {
                HandleNormalAttackInput();
            }
            ResetCharge();
            return;
        }

        // チャージ入力処理（硬直中・ダッシュ中もチャージ加算は継続）
        if (playerInput.AttackHeld)
        {
            pendingReleaseTimer = 0f;
            isCharging = true;
            float chargeMultiplier = (gearManager != null) ? gearManager.ChargeSpeedMultiplier : 1.0f;
            chargeTimer += Time.deltaTime * chargeMultiplier;
            UpdateChargeLevel();
        }
        else if (isCharging)
        {
            bool isAirSpecialActive = isAttacking && mover != null && !mover.IsGrounded && IsSubBalance();
            bool canChainNormal = (currentChargeLevel == 0) && !isSubBusy && !IsInSpecialPhase &&
                                  ((isAirSpecialActive && airComboStep >= 1 && airComboStep < MaxAirComboStep) ||
                                   (!isAirSpecialActive && isAttacking && comboStep >= 1 && comboStep < MaxComboStep));

            if (canChainNormal)
            {
                if (mover == null || !mover.IsDashing) HandleNormalAttackInput();
                ResetCharge();
            }
            else if (isSelfBusy || isSubBusy)
            {
                pendingReleaseTimer = inputBufferWindow;
                pendingChargeLevel = currentChargeLevel;
                isCharging = false;
                chargeTimer = 0f;
                currentChargeLevel = 0;
                UpdateGlowColor();
            }
            else
            {
                if (currentChargeLevel > 0)
                {
                    ResetComboGrace();
                    ReleaseChargeAttack();
                }
                else if (mover == null || !mover.IsDashing)
                {
                    HandleNormalAttackInput();
                }
                ResetCharge();
            }
        }
    }

    // 通常攻撃入力の分岐（空中サブバランス専用コンボ、または猶予時間を引き継いだ地上コンボ発動）
    protected void HandleNormalAttackInput()
    {
        if (mover != null && !mover.IsGrounded && IsSubBalance())
        {
            if (!isAttacking)
            {
                if (comboGraceTimer > 0f && isAirComboGrace && savedComboStep >= 1 && savedComboStep < MaxAirComboStep)
                {
                    airComboStep = savedComboStep;
                }
                else
                {
                    airComboStep = 0;
                }
                ResetComboGrace();
                PerformAirSpecial();
            }
            else if (airComboStep >= 1 && airComboStep < MaxAirComboStep)
            {
                hasBufferedNextAttack = true;
            }
            return;
        }

        if (!isAttacking)
        {
            if (comboGraceTimer > 0f && !isAirComboGrace && savedComboStep >= 1 && savedComboStep < MaxComboStep)
            {
                comboStep = savedComboStep;
            }
            else
            {
                comboStep = 0;
            }
            ResetComboGrace();
            PerformNextComboStep();
        }
        else if (comboStep >= 1 && comboStep < MaxComboStep)
        {
            hasBufferedNextAttack = true;
        }
    }

    // チャージ段階判定およびランクアップ演出
    protected void UpdateChargeLevel()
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
            transform.DOKill(complete: true);
            transform.DOPunchScale(Vector3.one * 0.2f, 0.12f, vibrato: 1);
        }

        UpdateGlowColor();
    }

    // チャージ状態のリセット
    protected void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        OnResetChargeVisual();
    }

    // 待機姿勢への復帰とコンボ猶予のクリア
    protected void ReturnToIdle()
    {
        isAttacking = false;
        comboStep = 0;
        airComboStep = 0;
        actionTimer = 0f;
        hasBufferedNextAttack = false;
        ResetComboGrace();
        OnReturnToIdle();
    }

    // コンボ受付猶予状態をリセット
    protected void ResetComboGrace()
    {
        savedComboStep = 0;
        comboGraceTimer = 0f;
        isAirComboGrace = false;
    }

    // 攻撃の中断（チャージ保持を選択可能）
    public void CancelAttack(bool resetCharge = true)
    {
        pendingReleaseTimer = 0f;
        OnCancelAttack();
        ReturnToIdle();
        if (resetCharge) ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

    public void CancelAttack() => CancelAttack(true);

    // サブギアがバランスかどうかの判定
    protected bool IsSubBalance()
    {
        return gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }

    // 壁ずり中なら壁と反対（部屋の内側）を向かせる共通ヘルパー
    protected void FaceAwayFromWallIfSliding()
    {
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }
    }

    // 接地中のみ踏み込みのDOPunchPositionを実行する共通ヘルパー
    protected void PlayGroundedStepPunch(float multiplier = 1f, float duration = 0.08f)
    {
        if (mover != null && mover.IsGrounded)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * (stepForwardForce * multiplier), 0f, 0f), duration, vibrato: 1);
        }
    }

    // 指定アニメステートの存在確認付き再生（未作成時はフォールバックを再生）
    protected void PlayAnimOrFallback(string targetState, string fallbackState)
    {
        if (anim == null) return;
        string playName = anim.HasState(0, Animator.StringToHash(targetState)) ? targetState : fallbackState;
        anim.Play(playName, 0, 0f);
    }

    // 武器スプライトのチャージ段階発光色の共通適用
    protected void ApplyStandardGlowColor(SpriteRenderer targetSr, Color originalColor)
    {
        if (targetSr == null) return;

        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => originalColor
        };

        if (currentChargeLevel > 0)
        {
            float blink = Mathf.PingPong(Time.time * 12f, 1f);
            targetSr.color = Color.Lerp(originalColor, targetColor, blink);
        }
        else
        {
            targetSr.color = originalColor;
        }
    }

    // 子クラス用拡張フック
    protected virtual void OnAwake() { }
    protected virtual void OnCustomDisable() { }
    protected virtual void OnCustomDestroy() { }
    protected virtual void OnPreUpdate() { }
    protected virtual bool ShouldPauseCombatUpdate() => false;
    protected virtual bool OnUpdateActiveAttack() => false;
    protected virtual void OnResetChargeVisual() { }
    protected virtual void OnReturnToIdle() { }
    protected virtual void OnCancelAttack() { }

    protected abstract void PerformAirSpecial();
    protected abstract void PerformNextComboStep();
    protected abstract void ReleaseChargeAttack(int levelOverride = -1);
    protected abstract void UpdateGlowColor();
}