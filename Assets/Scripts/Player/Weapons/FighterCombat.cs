using UnityEngine;
using DG.Tweening;

public enum PunchHand
{
    Left,
    Right,
    Both
}

[System.Serializable]
public class FighterActionData
{
    public PunchHand hand = PunchHand.Right;
    public int damage = 1;
    [Tooltip("技全体の拘束時間（秒）")]
    public float actionDuration = 0.2f;
    public bool lockMovement = false;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのメイン格闘アクション全般を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 通常5連パンチコンボの先行入力および後隙制御
/// 2. つよつよチャージのモーション指定（strongChargeAnimName）
/// 3. ダッシュ中チャージ維持およびダッシュチャージ攻撃解放
/// 4. 空中攻撃時の落下カクつき解消（接地時のみDOPunchPositionを実行）
/// 5. 瞬動カウンター（表裏選択および壁埋まり自動防止）
/// 6. 攻撃中判定プロパティ（IsAttacking）の外部公開
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Animator))]
public class FighterCombat : MonoBehaviour
{
    [Header("当たり判定パーツ（左右の拳）")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private AttackHitbox hitboxR;

    [Header("【通常5連撃調整】手 / ダメージ / 全体拘束時間")]
    [SerializeField] private FighterActionData punch1 = new FighterActionData { hand = PunchHand.Right, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch2 = new FighterActionData { hand = PunchHand.Left, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch3 = new FighterActionData { hand = PunchHand.Right, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch4 = new FighterActionData { hand = PunchHand.Left, damage = 1, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch5 = new FighterActionData { hand = PunchHand.Left, damage = 2, actionDuration = 0.45f, lockMovement = true };

    [Header("【チャージ技調整】")]
    [SerializeField] private FighterActionData semiCharge = new FighterActionData { hand = PunchHand.Right, damage = 2, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private FighterActionData fullCharge = new FighterActionData { hand = PunchHand.Left, damage = 4, actionDuration = 0.45f, lockMovement = false };
    [SerializeField] private FighterActionData strongCharge = new FighterActionData { hand = PunchHand.Right, damage = 6, actionDuration = 0.5f, lockMovement = true };

    [Header("セミチャ：ホップ＆急降下スマッシュ設定")]
    [SerializeField] private string semiDiveAnimName = "Fighter_Punch2";
    [SerializeField] private float semiHopForce = 7.5f;
    [SerializeField] private float semiHopDuration = 0.11f;
    [SerializeField] private float semiDiveSpeed = 24f;
    [SerializeField] private float semiPostLandDuration = 0.18f;
    [SerializeField] private GameObject shockwavePrefab;
    [SerializeField] private float shockwaveSpeed = 14f;
    [SerializeField] private float shockwaveLifeTime = 0.15f;
    [SerializeField] private float buffShockwaveLifeTime = 0.22f;
    [SerializeField] private Vector3 shockwaveScale = new Vector3(0.6f, 0.55f, 1f);

    [Header("フルチャ：昇竜拳設定")]
    [SerializeField] private string fullChargeAnimName = "Fighter_FullCharge";
    [SerializeField] private float groundShoryuUp = 16f;
    [SerializeField] private float groundShoryuForward = 4f;
    [SerializeField] private float groundShoryuForwardInputUp = 12f;
    [SerializeField] private float groundShoryuForwardInputSpeed = 8f;
    [SerializeField] private float airShoryuUp = 10f;
    [Tooltip("技の発生中に付与する無敵時間（秒）")]
    [SerializeField] private float shoryuInvincibleDuration = 0.25f;

    [Header("つよつよチャージ専用モーション設定")]
    [Tooltip("つよつよチャージ時に再生するアニメーションステート名")]
    [SerializeField] private string strongChargeAnimName = "Fighter_Punch2";
    [Tooltip("魔神拳で溜めてから爆発が発生するまでの遅延時間（秒）")]
    [SerializeField] private float majinkenExplosionDelay = 0.15f;

    [Header("瞬動カウンター設定")]
    [SerializeField] private int counterDamage = 7;
    [SerializeField] private float slowMotionDuration = 0.45f;
    [SerializeField] private float counterRushSpeed = 22f;
    [SerializeField] private float counterAttackDistance = 1.0f;
    [SerializeField] private LayerMask groundLayer;

    [Header("ダッシュ攻撃：飛び蹴り設定")]
    [SerializeField] private string dashAttackAnimName = "Fighter_DashAttack";
    [SerializeField] private int dashAttackDamage = 3;
    [SerializeField] private float dashKickHopSpeedX = 8f;
    [SerializeField] private float dashKickHopForceY = 7.5f;
    [SerializeField] private float dashKickHopDuration = 0.09f;
    [SerializeField] private float dashKickSpeedX = 22f;
    [SerializeField] private float dashKickFallSpeedY = 3.2f;
    [SerializeField] private float dashKickMaxDuration = 0.22f;

    [Header("地上での移動・跳躍力")]
    [SerializeField] private float groundStepSpeed = 16f;

    [Header("空中での力加減")]
    [SerializeField] private float airStepSpeed = 10f;

    [Header("チャージ時間の閾値（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("爆発エフェクトプレハブ")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject miniExplosionPrefab;
    [Tooltip("5段目アッパーの終わり際に爆発を遅らせる時間（秒）")]
    [SerializeField] private float finisherExplosionDelay = 0.18f;
    [Tooltip("バフ終了の何秒前から拳を高速点滅させるか")]
    [SerializeField] private float buffExpiringWarningTime = 2.0f;

    [Header("演出設定")]
    [SerializeField] private float stepForwardForce = 0.12f;
    [SerializeField] private float inputBufferWindow = 0.2f;

    [Header("闘気覚醒：手元の炎エフェクト")]
    [SerializeField] private ParticleSystem buffFlameL;
    [SerializeField] private ParticleSystem buffFlameR;

    [Header("サブバランス専用：空中ボディブロー設定")]
    [SerializeField] private string airBlowAnimName = "Fighter_AirBlow";
    [SerializeField] private int airBlowDamage = 2;
    [SerializeField] private float airBlowDuration = 0.16f;

    [Header("サブファイター専用：高速3段コンボ設定")]
    [SerializeField] private string fighterCombo1AnimName = "Fighter_FighterCombo1";
    [SerializeField] private FighterActionData fighterCombo1 = new FighterActionData { hand = PunchHand.Both, damage = 1, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private string fighterCombo2AnimName = "Fighter_FighterCombo2";
    [SerializeField] private FighterActionData fighterCombo2 = new FighterActionData { hand = PunchHand.Both, damage = 1, actionDuration = 0.32f, lockMovement = false };
    [SerializeField] private string fighterCombo3UpAnimName = "Fighter_FighterCombo3_Up";
    [SerializeField] private string fighterCombo3DownAnimName = "Fighter_FighterCombo3_Down";
    [SerializeField] private FighterActionData fighterCombo3 = new FighterActionData { hand = PunchHand.Both, damage = 2, actionDuration = 0.4f, lockMovement = true };
    [SerializeField] private float miniShoryuUpForce = 10f;
    [SerializeField] private float miniShoryuForwardSpeed = 4.5f;
    [SerializeField] private float miniDiveFallSpeed = 16f;
    [SerializeField] private float miniDiveMaxDuration = 0.30f;
    [SerializeField] private float miniBackHopSpeedX = 4.5f;
    [SerializeField] private float miniBackHopForceY = 6.5f;
    [SerializeField] private float miniBackHopDuration = 0.18f;
    [SerializeField] private float miniTossForwardX = 2.5f;
    [SerializeField] private float miniTossUpY = 10.5f;
    [SerializeField] private float miniSlamForwardX = 1.5f;
    [SerializeField] private float miniSlamDownY = 18f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private PlayerHealth playerHealth;
    private PlayerController playerController;

    private int comboStep = 0;
    private float actionTimer = 0f;
    private float currentActionDuration = 0f;
    private bool isAttacking = false;
    private bool hasBufferedNextAttack = false;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;
    private float pendingReleaseTimer = 0f;
    private int pendingChargeLevel = 0;

    private bool isInCounterWindow = false;
    private float counterTimer = 0f;
    private Transform counterTarget;
    private bool isExecutingCounter = false;

    private float buffTimer = 0f;
    public bool IsBuffActive => buffTimer > 0f;
    public bool IsBuffExpiring => buffTimer > 0f && buffTimer <= buffExpiringWarningTime;
    public bool IsInCounterOrExecuting => isInCounterWindow || isExecutingCounter;
    public bool IsAttacking => isAttacking || isInCounterWindow || isExecutingCounter;

    private enum SemiDivePhase { None, Hopping, Diving, Landing }
    private SemiDivePhase semiDivePhase = SemiDivePhase.None;
    private float semiDiveTimer = 0f;
    private int pendingSemiDamage = 2;
    private enum DashKickPhase { None, Hopping, Kicking }
    private DashKickPhase dashKickPhase = DashKickPhase.None;
    private float dashKickTimer = 0f;
    private bool isDashKickContactImmune = false;

    private enum MiniComboPhase { None, Rising, Falling, BackHopping }
    private MiniComboPhase miniComboPhase = MiniComboPhase.None;
    private float miniComboTimer = 0f;
    private bool isMiniComboInvincible = false;
    private bool isWaitingShoryuApexExplosion = false;
    private Tween finisherExplosionTween;
    private Tween majinkenExplosionTween;

    private Transform fistLTransform;
    private Transform fistRTransform;
    private Vector3 defaultPosL, defaultPosR;
    private Quaternion defaultRotL, defaultRotR;
    private SpriteRenderer fistRSr;
    private Color originalFistColor = Color.white;

    // コンポーネント参照の取得と初期化
    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();
        playerHealth = GetComponentInParent<PlayerHealth>();
        playerController = GetComponentInParent<PlayerController>();

        if (groundLayer == 0) groundLayer = LayerMask.GetMask("Ground");

        if (hitboxL != null)
        {
            fistLTransform = hitboxL.transform;
            defaultPosL = fistLTransform.localPosition;
            defaultRotL = fistLTransform.localRotation;
        }
        if (hitboxR != null)
        {
            fistRTransform = hitboxR.transform;
            defaultPosR = fistRTransform.localPosition;
            defaultRotR = fistRTransform.localRotation;
            fistRSr = hitboxR.GetComponent<SpriteRenderer>();
            if (fistRSr != null) originalFistColor = fistRSr.color;
        }

        SetBuffFlamesActive(false);

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack(resetCharge: true);
            gearManager.OnSubGearChanged += HandleSubGearChanged;
        }
    }

    // 破棄時のイベント解除と予約Tween停止
    void OnDestroy()
    {
        finisherExplosionTween?.Kill();
        majinkenExplosionTween?.Kill();
        if (gearManager != null)
        {
            gearManager.OnSubGearChanged -= HandleSubGearChanged;
        }
    }

    // 無効化時に予約された爆発・昇竜監視・先行解放タイマー・飛び蹴りを停止
    void OnDisable()
    {
        finisherExplosionTween?.Kill();
        majinkenExplosionTween?.Kill();
        isWaitingShoryuApexExplosion = false;
        pendingReleaseTimer = 0f;
        dashKickPhase = DashKickPhase.None;
        miniComboPhase = MiniComboPhase.None;
        isMiniComboInvincible = false;
        if (playerHealth != null) playerHealth.CancelActionInvincible();
    }

    // サブギアがアーマー以外へ切り替わったら闘気纏いバフを即座に強制終了
    private void HandleSubGearChanged(GearType subGear)
    {
        if (subGear != GearType.Armor && IsBuffActive)
        {
            EndAuraBuff();
        }
    }

    // 闘気纏いバフの強制終了および炎・発光の解除
    private void EndAuraBuff()
    {
        buffTimer = 0f;
        isWaitingShoryuApexExplosion = false;
        SetBuffFlamesActive(false);
        UpdateGlowColor();
    }

    // オブジェクト有効化時に状態をリセットし、バフ中なら手元の炎を再開
    void OnEnable()
    {
        isWaitingShoryuApexExplosion = false;
        ForceResetToIdle();
        ResetCharge();
        SetBuffFlamesActive(IsBuffActive);
    }

    // 闘気覚醒バフタイマーの開始と手元炎の点火
    public void ActivateAuraBuff(float duration)
    {
        buffTimer = duration;
        SetBuffFlamesActive(true);
    }

    // 更新ループ（チャージ維持・バフ炎終了・昇竜てっぺん爆発を監視）
    void Update()
    {
        if (buffTimer > 0f)
        {
            buffTimer -= Time.deltaTime;
            if (buffTimer <= 0f)
            {
                EndAuraBuff();
            }
        }

        if (!isCharging)
        {
            UpdateGlowColor();
        }

        // 昇竜拳が上昇頂点に達した瞬間に蒼い広範囲爆発を発生
        if (isWaitingShoryuApexExplosion && mover != null && mover.CurrentVelocityY <= 0f)
        {
            isWaitingShoryuApexExplosion = false;
            if (IsBuffActive)
            {
                SpawnBuffExplosion(PunchHand.Left, isFinisher: true, scaleMultiplier: 1.85f);
            }
        }

        if (isInCounterWindow)
        {
            counterTimer -= Time.unscaledDeltaTime;

            if (playerInput != null && playerInput.AttackPressed)
            {
                ExecuteShundoCounter();
                return;
            }

            if (counterTimer <= 0f)
            {
                EndCounterWindow();
            }
            return;
        }

        if (isAttacking)
        {
            if (semiDivePhase != SemiDivePhase.None)
            {
                UpdateSemiDivePhase();
                return;
            }

            if (dashKickPhase != DashKickPhase.None)
            {
                UpdateDashKickPhase();
                return;
            }

            if (miniComboPhase != MiniComboPhase.None)
            {
                UpdateMiniComboPhase();
                return;
            }

            actionTimer += Time.deltaTime;

            bool isAirSpecial = mover != null && !mover.IsGrounded && IsSubBalance();
            int maxCombo = (gearManager != null && gearManager.IsSubFighter) ? 3 : 5;

            // 地上（サブファイター時は空中含む）通常コンボの先行入力派生
            if (!isAirSpecial && actionTimer >= 0.08f && hasBufferedNextAttack && comboStep >= 1 && comboStep < maxCombo)
            {
                hasBufferedNextAttack = false;
                PerformNextComboStep();
                return;
            }

            // 技の拘束時間が終了した瞬間
            if (actionTimer >= currentActionDuration)
            {
                // 空中で先行入力があれば、技を出し切った瞬間に次のボディブローのみを発動
                if (hasBufferedNextAttack && isAirSpecial)
                {
                    hasBufferedNextAttack = false;
                    PerformAirBodyBlow();
                    return;
                }

                ReturnToIdle();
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
        bool isSelfBusy = isAttacking || semiDivePhase != SemiDivePhase.None || dashKickPhase != DashKickPhase.None || miniComboPhase != MiniComboPhase.None;

        // 有効期限内の先行入力を硬直明けに実行
        if (pendingReleaseTimer > 0f && !isSelfBusy && !isSubBusy)
        {
            int levelToRun = pendingChargeLevel;
            pendingReleaseTimer = 0f;
            pendingChargeLevel = 0;

            if (levelToRun > 0)
            {
                ReleaseChargeAttack(levelToRun);
            }
            else if (mover == null || !mover.IsDashing)
            {
                HandleNormalAttackInput();
            }
            ResetCharge();
            return;
        }

        // チャージ入力処理（硬直中・ダッシュ中もチャージ加算を継続）
        if (playerInput.AttackHeld)
        {
            pendingReleaseTimer = 0f;
            isCharging = true;
            float chargeMultiplier = (gearManager != null) ? gearManager.ChargeSpeedMultiplier : 1.0f;
            chargeTimer += Time.deltaTime * chargeMultiplier;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                bool isAirBlowActive = isAttacking && mover != null && !mover.IsGrounded && IsSubBalance();
                int maxCombo = (gearManager != null && gearManager.IsSubFighter) ? 3 : 5;
                bool canChainNormal = (currentChargeLevel == 0) && !isSubBusy &&
                                      semiDivePhase == SemiDivePhase.None && dashKickPhase == DashKickPhase.None && miniComboPhase == MiniComboPhase.None &&
                                      (isAirBlowActive || (isAttacking && comboStep >= 1 && comboStep < maxCombo));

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
    }

    // 見切り成功時のスロー演出開始
    public void TriggerJustEvadeSuccess(Transform target)
    {
        isInCounterWindow = true;
        counterTimer = slowMotionDuration;
        counterTarget = target;

        Time.timeScale = 0.15f;

        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.ShowJustEvadeOverlay();
        }
    }

    // スリットを開いて敵の間合いへ等速瞬動しカウンターアッパーを叩き込む
    private void ExecuteShundoCounter()
    {
        isInCounterWindow = false;
        isExecutingCounter = true;

        Transform playerRoot = mover.transform;
        Vector3 targetPos = (counterTarget != null) ? counterTarget.position : (playerRoot.position + Vector3.right * mover.FacingDirection * 2f);

        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.OpenSlitTowardsTarget(playerRoot.position, targetPos, 0.2f);
        }

        Time.timeScale = 1f;

        Vector3 chosenPos = CalculateSafeCounterPosition(playerRoot.position, targetPos, out float facingDirAfterWarp);

        float distance = Vector3.Distance(playerRoot.position, chosenPos);
        // 減速せず一瞬で肉薄する所要時間（最大でも0.09秒）
        float rushDuration = Mathf.Clamp(distance / counterRushSpeed, 0.05f, 0.09f);

        // カウンター突進〜アッパー後隙終了まで完全無敵を付与
        if (playerHealth != null)
        {
            playerHealth.TriggerInvincible(rushDuration + 0.6f);
            playerHealth.IsContactDamageImmune = true;
        }

        // 物理干渉をリセットし、減速しないLinearで瞬動
        mover.GetComponent<Rigidbody2D>().linearVelocity = Vector2.zero;
        playerRoot.DOKill();
        playerRoot.DOMove(chosenPos, rushDuration).SetEase(Ease.Linear).OnComplete(() =>
        {
            // 出現位置と敵の位置から、100%確実に敵の方向を向く向きを直接計算して強制反転
            float facingToEnemy = Mathf.Sign(targetPos.x - chosenPos.x);
            mover.transform.localScale = new Vector3(facingToEnemy, 1f, 1f);

            anim.Play("Fighter_Punch5", 0, 0f);
            ApplyHitboxDamage(PunchHand.Left, counterDamage);

            if (counterTarget != null)
            {
                var targetRb = counterTarget.GetComponent<Rigidbody2D>();
                if (targetRb != null) targetRb.linearVelocity = Vector2.zero;

                var enemy = counterTarget.GetComponent<EnemyBase>();
                if (enemy != null)
                {
                    Collider2D targetCol = counterTarget.GetComponent<Collider2D>();
                    Vector2 effectPos = (targetCol != null) ? targetCol.ClosestPoint(playerRoot.position) : (Vector2)counterTarget.position;
                    // カウンターアッパーは盾破壊属性・無敵貫通でダメージを与える
                    enemy.TakeDamage(counterDamage, hitStop: 0.2f, ignoreInvincible: true, -1f, playerRoot.position, AttackProperty.GuardBreak, effectPos);
                }

                if (explosionPrefab != null)
                {
                    Instantiate(explosionPrefab, counterTarget.position, Quaternion.identity);
                }
            }

            StartHoldingPose(0.4f, true);
        });
    }

    // 敵のコライダーサイズから絶対に重ならない理想の間合いを算出する
    private Vector3 CalculateSafeCounterPosition(Vector3 myPos, Vector3 targetPos, out float facingDir)
    {
        float inputX = playerInput != null ? playerInput.MoveInput : 0f;
        float desiredSide = 0f;

        if (Mathf.Abs(inputX) > 0.1f)
        {
            desiredSide = Mathf.Sign(inputX);
        }
        else
        {
            desiredSide = (myPos.x < targetPos.x) ? -1f : 1f;
        }

        // 敵のコライダー幅を自動取得（巨大ボスでも重ならないよう外側を計算）
        float enemyHalfWidth = 0.5f;
        if (counterTarget != null)
        {
            var targetCol = counterTarget.GetComponent<Collider2D>();
            if (targetCol != null)
            {
                enemyHalfWidth = targetCol.bounds.extents.x;
            }
        }

        // 敵のコライダー外側 + 拳がジャストミートする安全距離（0.65m）
        float actualOffset = enemyHalfWidth + 0.65f;

        // 壁埋まり防止チェック
        float checkDist = actualOffset + 0.3f;
        RaycastHit2D hitLeft = Physics2D.Raycast(targetPos, Vector2.left, checkDist, groundLayer);
        RaycastHit2D hitRight = Physics2D.Raycast(targetPos, Vector2.right, checkDist, groundLayer);

        bool isLeftBlocked = hitLeft.collider != null;
        bool isRightBlocked = hitRight.collider != null;

        if (desiredSide < 0 && isLeftBlocked && !isRightBlocked)
        {
            desiredSide = 1f;
        }
        else if (desiredSide > 0 && isRightBlocked && !isLeftBlocked)
        {
            desiredSide = -1f;
        }

        Vector3 finalPos = targetPos + new Vector3(desiredSide * actualOffset, 0f, 0f);
        facingDir = -desiredSide;

        return finalPos;
    }

    // カウンター受付の終了
    private void EndCounterWindow()
    {
        isInCounterWindow = false;
        counterTimer = 0f;
        Time.timeScale = 1f;
        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.HideOverlay();
        }
    }

    // ダッシュ攻撃（飛び蹴り）の開始：まずちょんとホップ上昇
    public void PerformFighterDashAttack()
    {
        CancelAttack(resetCharge: false);
        EndCounterWindow();

        isAttacking = true;
        comboStep = 0;
        hasBufferedNextAttack = false;
        currentActionDuration = 999f;

        dashKickPhase = DashKickPhase.Hopping;
        dashKickTimer = dashKickHopDuration;

        isDashKickContactImmune = true;
        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;

        ApplyHitboxDamage(PunchHand.Right, dashAttackDamage);
        if (hitboxR != null)
        {
            hitboxR.SetAttackProperty(AttackProperty.Normal);
            hitboxR.SetIgnoreInvincible(false);
            hitboxR.SetCustomInvincibleTime(-1f);
        }

        if (mover != null)
        {
            mover.StartDashKickHop(dashKickHopSpeedX, dashKickHopForceY);
        }
    }

    // 飛び蹴りのホップ ➔ 斜め下キック突進 ➔ 着地/時間終了の制御
    private void UpdateDashKickPhase()
    {
        dashKickTimer -= Time.deltaTime;

        switch (dashKickPhase)
        {
            case DashKickPhase.Hopping:
                if (mover != null) mover.MaintainDashKickHop(dashKickHopSpeedX);

                if (dashKickTimer <= 0f)
                {
                    dashKickPhase = DashKickPhase.Kicking;
                    dashKickTimer = dashKickMaxDuration;

                    if (anim != null)
                    {
                        if (anim.HasState(0, Animator.StringToHash(dashAttackAnimName)))
                        {
                            anim.Play(dashAttackAnimName, 0, 0f);
                        }
                        else
                        {
                            anim.Play("Fighter_Punch2", 0, 0f);
                        }
                    }

                    if (hitboxR != null) hitboxR.Activate();
                    if (mover != null) mover.SetDashKickVelocity(dashKickSpeedX, dashKickFallSpeedY);

                    if (IsBuffActive)
                    {
                        SpawnBuffExplosion(PunchHand.Right, isFinisher: false, scaleMultiplier: 1.25f);
                    }
                }
                break;

            case DashKickPhase.Kicking:
                if (mover != null)
                {
                    mover.SetDashKickVelocity(dashKickSpeedX, dashKickFallSpeedY);
                    if (mover.IsGrounded || dashKickTimer <= 0f)
                    {
                        mover.EndDashKick(mover.IsGrounded);
                        ReturnToIdle();
                    }
                }
                else if (dashKickTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;
        }
    }

    // 通常攻撃の入力判定（空中で攻撃中なら連打キャンセルせず先行入力として予約）
    private void HandleNormalAttackInput()
    {
        // 空中でサブがバランスの場合
        if (mover != null && !mover.IsGrounded && IsSubBalance())
        {
            if (!isAttacking)
            {
                // 待機中なら即座にボディブローを発動
                PerformAirBodyBlow();
            }
            else
            {
                // 攻撃中ならキャンセルせず、先行入力として予約
                hasBufferedNextAttack = true;
            }
            return;
        }

        if (!isAttacking)
        {
            comboStep = 0;
            PerformNextComboStep();
        }
        else
        {
            int maxCombo = (gearManager != null && gearManager.IsSubFighter) ? 3 : 5;
            if (comboStep >= 1 && comboStep < maxCombo)
            {
                hasBufferedNextAttack = true;

                if (actionTimer >= 0.08f)
                {
                    hasBufferedNextAttack = false;
                    PerformNextComboStep();
                }
            }
        }
    }

    // サブバランス専用：空中ボディブロー
    private void PerformAirBodyBlow()
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = airBlowDuration;
        hasBufferedNextAttack = false;

        // 壁ずり中なら壁と逆方向を向いてボディブロー
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        if (anim != null && anim.HasState(0, Animator.StringToHash(airBlowAnimName)))
        {
            anim.Play(airBlowAnimName, 0, 0f);
        }
        else if (anim != null)
        {
            anim.Play("Fighter_Punch1", 0, 0f);
        }

        int finalDamage = airBlowDamage;
        ApplyHitboxDamage(PunchHand.Right, finalDamage);
        if (hitboxR != null) hitboxR.SetAttackProperty(AttackProperty.Normal);

        if (IsBuffActive)
        {
            SpawnBuffExplosion(PunchHand.Right, isFinisher: false, scaleMultiplier: 1.15f);
        }
    }

    // サブギアがバランスかどうかの判定
    private bool IsSubBalance()
    {
        return gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }

    // コンボの次の段を実行（サブファイター時は高速3段コンボへ分岐）
    private void PerformNextComboStep()
    {
        comboStep++;
        bool isSubFighter = (gearManager != null && gearManager.IsSubFighter);
        int maxCombo = isSubFighter ? 3 : 5;
        if (comboStep > maxCombo) comboStep = 1;

        // 壁ずり中なら壁と逆方向を向いてパンチ
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        if (isSubFighter)
        {
            ExecuteSubFighterComboStep();
            return;
        }

        if (isSubFighter)
        {
            ExecuteSubFighterComboStep();
            return;
        }

        FighterActionData data = comboStep switch
        {
            1 => punch1,
            2 => punch2,
            3 => punch3,
            4 => punch4,
            5 => punch5,
            _ => punch1
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        anim.Play($"Fighter_Punch{comboStep}", 0, 0f);

        int finalDamage = data.damage;

        ApplyHitboxDamage(data.hand, finalDamage);

        // 5段目のフィニッシュブローのみボスの無敵を貫通
        if (hitboxL != null) hitboxL.SetIgnoreInvincible(comboStep == 5);
        if (hitboxR != null) hitboxR.SetIgnoreInvincible(comboStep == 5);

        // 1〜4発目は全段繋がるよう無敵時間を0.05秒に抑え、5発目フィニッシュでボスの長い無敵（-1f）を発生！
        float invTime = (comboStep == 5) ? -1f : 0.05f;
        if (hitboxL != null) hitboxL.SetCustomInvincibleTime(invTime);
        if (hitboxR != null) hitboxR.SetCustomInvincibleTime(invTime);

        // 5発目のみ盾破壊属性、1〜4発目は通常属性
        AttackProperty prop = (comboStep == 5) ? AttackProperty.GuardBreak : AttackProperty.Normal;
        if (hitboxL != null) hitboxL.SetAttackProperty(prop);
        if (hitboxR != null) hitboxR.SetAttackProperty(prop);

        if (IsBuffActive)
        {
            bool isFinisher = (comboStep == 5);
            if (isFinisher)
            {
                finisherExplosionTween?.Kill();
                finisherExplosionTween = DOVirtual.DelayedCall(finisherExplosionDelay, () =>
                {
                    if (IsBuffActive)
                    {
                        SpawnBuffExplosion(data.hand, isFinisher: true, scaleMultiplier: 1.65f);
                    }
                });
            }
            else
            {
                SpawnBuffExplosion(data.hand, isFinisher: false, scaleMultiplier: 1.15f);
            }
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        // 接地している時のみ踏み込み演出を行い、空中での落下カクつきを防止
        if (mover != null && mover.IsGrounded)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    // サブファイター専用：ワンツー(2hit) ➔ ラッシュ(3hit) ➔ ミニ昇竜落下(2hit)
    private void ExecuteSubFighterComboStep()
    {
        if (comboStep == 3)
        {
            StartMiniComboFinisher();
            return;
        }

        FighterActionData data = (comboStep == 1) ? fighterCombo1 : fighterCombo2;
        string targetAnim = (comboStep == 1) ? fighterCombo1AnimName : fighterCombo2AnimName;
        string fallbackAnim = (comboStep == 1) ? "Fighter_Punch1" : "Fighter_Punch2";

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        hasBufferedNextAttack = false;

        if (anim != null)
        {
            string playName = anim.HasState(0, Animator.StringToHash(targetAnim)) ? targetAnim : fallbackAnim;
            anim.Play(playName, 0, 0f);
        }

        ApplyHitboxDamage(data.hand, data.damage);

        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(false);
            hitboxL.SetCustomInvincibleTime(0.05f);
            hitboxL.SetAttackProperty(AttackProperty.Normal);
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(false);
            hitboxR.SetCustomInvincibleTime(0.05f);
            hitboxR.SetAttackProperty(AttackProperty.Normal);
        }

        if (IsBuffActive)
        {
            SpawnBuffExplosion(PunchHand.Right, isFinisher: false, scaleMultiplier: 1.15f);
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        if (mover != null && mover.IsGrounded)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    // 3段目フィニッシュ開始：ミニ昇竜アッパー（1hit目・盾破壊）
    private void StartMiniComboFinisher()
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = 999f;
        hasBufferedNextAttack = false;

        miniComboPhase = MiniComboPhase.Rising;
        miniComboTimer = 0.05f;

        // 3段目開始から終了・復帰まで完全無敵を付与
        if (playerHealth != null)
        {
            isMiniComboInvincible = true;
            playerHealth.SetContinuousActionInvincible(true);
        }

        if (anim != null)
        {
            string playName = anim.HasState(0, Animator.StringToHash(fighterCombo3UpAnimName)) ? fighterCombo3UpAnimName : "Fighter_Punch5";
            anim.Play(playName, 0, 0f);
        }

        ApplyHitboxDamage(fighterCombo3.hand, fighterCombo3.damage);

        // 1hit目のミニ昇竜で軽く上にトスし、2hit目の落下パンチも確実に当たるよう0.05s無敵・盾破壊に設定
        Vector2 tossVel = new Vector2(miniTossForwardX, miniTossUpY);
        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(true);
            hitboxL.SetCustomInvincibleTime(0.05f);
            hitboxL.SetAttackProperty(AttackProperty.GuardBreak);
            hitboxL.SetLaunchOnHit(true, tossVel);
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(true);
            hitboxR.SetCustomInvincibleTime(0.05f);
            hitboxR.SetAttackProperty(AttackProperty.GuardBreak);
            hitboxR.SetLaunchOnHit(true, tossVel);
        }

        if (mover != null)
        {
            mover.StartMiniShoryu(miniShoryuUpForce, miniShoryuForwardSpeed);
        }
    }

    // 3段目の進行制御：ミニ昇竜上昇 ➔ 落下パンチ ➔ 着地バックホップ（空中で足場なし時は一定時間で戻る）
    private void UpdateMiniComboPhase()
    {
        miniComboTimer -= Time.deltaTime;

        switch (miniComboPhase)
        {
            case MiniComboPhase.Rising:
                if (mover != null)
                {
                    mover.MaintainMiniShoryu(miniShoryuForwardSpeed);

                    if (miniComboTimer <= 0f && mover.CurrentVelocityY <= 0f)
                    {
                        miniComboPhase = MiniComboPhase.Falling;
                        miniComboTimer = miniDiveMaxDuration;

                        if (anim != null)
                        {
                            string playName = anim.HasState(0, Animator.StringToHash(fighterCombo3DownAnimName)) ? fighterCombo3DownAnimName : "Fighter_Punch2";
                            anim.Play(playName, 0, 0f);
                        }

                        // 2hit目の落下パンチも盾破壊＆地面への叩きつけを設定（ここで通常の長い無敵を発生）
                        Vector2 slamVel = new Vector2(miniSlamForwardX, -Mathf.Abs(miniSlamDownY));
                        if (hitboxL != null)
                        {
                            hitboxL.SetCustomInvincibleTime(-1f);
                            hitboxL.SetLaunchOnHit(true, slamVel);
                        }
                        if (hitboxR != null)
                        {
                            hitboxR.SetCustomInvincibleTime(-1f);
                            hitboxR.SetLaunchOnHit(true, slamVel);
                        }

                        mover.SetMiniComboFall(miniDiveFallSpeed);
                    }
                }
                break;

            case MiniComboPhase.Falling:
                if (mover != null)
                {
                    mover.SetMiniComboFall(miniDiveFallSpeed);

                    if (mover.IsGrounded)
                    {
                        if (IsBuffActive)
                        {
                            SpawnBuffExplosion(PunchHand.Right, isFinisher: true, scaleMultiplier: 1.55f);
                        }

                        miniComboPhase = MiniComboPhase.BackHopping;
                        miniComboTimer = miniBackHopDuration;
                        ForceResetToIdle();
                        mover.StartMiniBackHop(miniBackHopSpeedX, miniBackHopForceY);
                    }
                    else if (miniComboTimer <= 0f)
                    {
                        mover.EndMiniCombo(false);
                        ReturnToIdle();
                    }
                }
                else if (miniComboTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;

            case MiniComboPhase.BackHopping:
                if (mover != null)
                {
                    mover.MaintainMiniBackHop(miniBackHopSpeedX);

                    bool landedAfterHop = (miniComboTimer <= miniBackHopDuration - 0.05f) && mover.IsGrounded;
                    if (landedAfterHop || miniComboTimer <= 0f)
                    {
                        mover.EndMiniCombo(mover.IsGrounded);
                        ReturnToIdle();
                    }
                }
                else if (miniComboTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;
        }
    }

    // チャージ攻撃の解放
    private void ReleaseChargeAttack(int levelOverride = -1)
    {
        int useLevel = (levelOverride >= 0) ? levelOverride : currentChargeLevel;
        comboStep = 0;
        hasBufferedNextAttack = false;
        bool isGrounded = mover != null && mover.IsGrounded;

        FighterActionData data = useLevel switch
        {
            1 => semiCharge,
            2 => fullCharge,
            3 => strongCharge,
            _ => semiCharge
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;

        int finalDamage = data.damage;

        switch (useLevel)
        {
            case 1:
                StartSemiDiveAttack(finalDamage);
                break;

            case 2:
                if (anim != null)
                {
                    if (anim.HasState(0, Animator.StringToHash(fullChargeAnimName)))
                    {
                        anim.Play(fullChargeAnimName, 0, 0f);
                    }
                    else
                    {
                        anim.Play("Fighter_Punch5", 0, 0f);
                    }
                }
                ApplyHitboxDamage(data.hand, finalDamage);

                if (shoryuInvincibleDuration > 0f && playerHealth != null)
                {
                    playerHealth.TriggerActionInvincible(shoryuInvincibleDuration);
                }

                if (mover != null)
                {
                    if (isGrounded)
                    {
                        float hInput = (playerInput != null) ? playerInput.MoveInput : 0f;
                        bool isPressingForward = (Mathf.Abs(hInput) > 0.1f) && (Mathf.Sign(hInput) == mover.FacingDirection);
                        float up = isPressingForward ? groundShoryuForwardInputUp : groundShoryuUp;
                        float forward = isPressingForward ? groundShoryuForwardInputSpeed : groundShoryuForward;
                        mover.LaunchShoryuken(up, forward, lockHorizontal: true);
                    }
                    else
                    {
                        mover.LaunchShoryuken(airShoryuUp, 0f, lockHorizontal: false);
                    }
                }

                if (IsBuffActive)
                {
                    isWaitingShoryuApexExplosion = true;
                }
                break;

            case 3:
                if (anim != null && anim.HasState(0, Animator.StringToHash(strongChargeAnimName)))
                {
                    anim.Play(strongChargeAnimName, 0, 0f);
                }
                else if (anim != null)
                {
                    anim.Play("Fighter_Punch2", 0, 0f);
                }

                ApplyHitboxDamage(data.hand, finalDamage);

                majinkenExplosionTween?.Kill();
                if (majinkenExplosionDelay <= 0f)
                {
                    SpawnMajinkenExplosion(data.hand);
                }
                else
                {
                    bool useBuffed = IsBuffActive;
                    majinkenExplosionTween = DOVirtual.DelayedCall(majinkenExplosionDelay, () =>
                    {
                        if (!gameObject.activeInHierarchy) return;
                        SpawnMajinkenExplosion(data.hand, useBuffed || IsBuffActive);
                    });
                }
                break;
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        // チャージ技はすべてボスの無敵を貫通＆長い無敵発生＆盾破壊属性を設定
        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(true);
            hitboxL.SetCustomInvincibleTime(-1f);
            hitboxL.SetAttackProperty(AttackProperty.GuardBreak);
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(true);
            hitboxR.SetCustomInvincibleTime(-1f);
            hitboxR.SetAttackProperty(AttackProperty.GuardBreak);
        }
    }

    // 魔神拳の現在の拳先位置に大爆発を生成
    private void SpawnMajinkenExplosion(PunchHand hand, bool forceBuffed = false)
    {
        if (explosionPrefab == null) return;

        Transform punchFist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
        if (punchFist == null) punchFist = fistRTransform != null ? fistRTransform : transform;

        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 expPos = punchFist.position + new Vector3(dir * 0.35f, 0f, 0f);
        GameObject exp = Instantiate(explosionPrefab, expPos, Quaternion.identity);

        if (forceBuffed || IsBuffActive)
        {
            var fe = exp.GetComponent<FighterExplosion>();
            if (fe != null)
            {
                fe.SetupCustom(2, 0.08f, true, -1f, AttackProperty.GuardBreak, 1.85f, new Color(0.25f, 0.78f, 1f));
            }
        }
    }

    // セミチャ（Lv1）開始：ちょんとホップして急降下へ移行
    private void StartSemiDiveAttack(int finalDamage)
    {
        semiDivePhase = SemiDivePhase.Hopping;
        semiDiveTimer = semiHopDuration;
        pendingSemiDamage = finalDamage;
        currentActionDuration = 999f;

        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        if (anim != null && anim.HasState(0, Animator.StringToHash(semiDiveAnimName)))
        {
            anim.Play(semiDiveAnimName, 0, 0f);
        }

        ApplyHitboxDamage(semiCharge.hand, finalDamage);
        if (mover != null) mover.StartDiveHop(semiHopForce);
    }

    // 急降下スマッシュのホップ ➔ 真下落下 ➔ 着地叩きつけ衝撃波の進行制御
    private void UpdateSemiDivePhase()
    {
        semiDiveTimer -= Time.deltaTime;

        switch (semiDivePhase)
        {
            case SemiDivePhase.Hopping:
                if (semiDiveTimer <= 0f)
                {
                    semiDivePhase = SemiDivePhase.Diving;
                    if (hitboxR != null) hitboxR.Activate();
                    if (mover != null) mover.SetDiveFall(semiDiveSpeed);
                }
                break;

            case SemiDivePhase.Diving:
                if (mover != null)
                {
                    mover.SetDiveFall(semiDiveSpeed);
                    if (mover.IsGrounded)
                    {
                        ExecuteSemiDiveLanding();
                    }
                }
                break;

            case SemiDivePhase.Landing:
                if (semiDiveTimer <= 0f)
                {
                    ReturnToIdle();
                }
                break;
        }
    }

    // 地面着地時の叩きつけ攻撃および超短射程衝撃波（闘気纏い時は前後2方向）の発射
    private void ExecuteSemiDiveLanding()
    {
        semiDivePhase = SemiDivePhase.Landing;
        semiDiveTimer = semiPostLandDuration;

        if (mover != null)
        {
            mover.EndDiveAttack();
            mover.ApplyRecovery(semiPostLandDuration);
            mover.transform.DOKill(complete: true);
            mover.transform.DOPunchPosition(Vector3.down * 0.12f, 0.1f, vibrato: 1);
        }

        if (hitboxR != null) hitboxR.Activate();

        SpawnSemiShockwaves(pendingSemiDamage);

        if (IsBuffActive)
        {
            SpawnBuffExplosion(semiCharge.hand, isFinisher: false, scaleMultiplier: 1.25f);
        }
    }

    // セミチャ用・地面滑走型の小型衝撃波を生成（闘気纏い時は後方にも発射し射程延長）
    private void SpawnSemiShockwaves(int dmg)
    {
        if (shockwavePrefab == null) return;

        float dir = mover != null ? mover.FacingDirection : 1f;
        float life = IsBuffActive ? buffShockwaveLifeTime : shockwaveLifeTime;
        Color? waveColor = IsBuffActive ? new Color(0.3f, 0.8f, 1f) : (Color?)null;

        SpawnSingleShockwave(dir, dmg, life, waveColor);

        if (IsBuffActive)
        {
            SpawnSingleShockwave(-dir, dmg, life, waveColor);
        }
    }

    // 指定方向へ1本の衝撃波を生成して発射
    private void SpawnSingleShockwave(float dir, int dmg, float life, Color? waveColor)
    {
        Vector3 spawnPos = transform.position + new Vector3(dir * 0.4f, -0.3f, 0f);
        GameObject waveObj = Instantiate(shockwavePrefab, spawnPos, Quaternion.identity);
        var wave = waveObj.GetComponent<GroundWave>();
        if (wave != null)
        {
            wave.LaunchCustom(dir, dmg, shockwaveSpeed, life, shockwaveScale, waveColor);
        }
    }

    // 闘気纏い時の範囲補強用・蒼い爆風を生成（拳の先へ少し広げてリーチを補う）
    private void SpawnBuffExplosion(PunchHand hand, bool isFinisher, float scaleMultiplier)
    {
        GameObject prefabToSpawn = isFinisher
            ? (explosionPrefab != null ? explosionPrefab : miniExplosionPrefab)
            : (miniExplosionPrefab != null ? miniExplosionPrefab : explosionPrefab);
        if (prefabToSpawn == null) return;

        Transform fist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
        if (fist == null) fist = transform;

        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 spawnPos = fist.position + new Vector3(dir * 0.45f, 0f, 0f);

        GameObject expObj = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
        var fe = expObj.GetComponent<FighterExplosion>();
        if (fe != null)
        {
            Color blueAura = new Color(0.25f, 0.78f, 1f);
            if (isFinisher)
            {
                fe.SetupCustom(2, 0.06f, true, -1f, AttackProperty.GuardBreak, scaleMultiplier, blueAura);
            }
            else
            {
                fe.SetupCustom(1, 0f, false, 0.05f, AttackProperty.Normal, scaleMultiplier, blueAura);
            }
        }
    }

    // ヒットボックスのダメージ適用
    private void ApplyHitboxDamage(PunchHand hand, int dmg)
    {
        if ((hand == PunchHand.Left || hand == PunchHand.Both) && hitboxL != null)
        {
            hitboxL.SetDamage(dmg);
        }
        if ((hand == PunchHand.Right || hand == PunchHand.Both) && hitboxR != null)
        {
            hitboxR.SetDamage(dmg);
        }
    }

    // 後隙ポーズの維持開始
    private void StartHoldingPose(float duration, bool lockMove)
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = duration;

        if (lockMove && mover != null)
        {
            mover.ApplyRecovery(duration);
        }
    }

    // 待機姿勢への復帰
    private void ReturnToIdle()
    {
        isAttacking = false;
        comboStep = 0;
        actionTimer = 0f;
        hasBufferedNextAttack = false;
        semiDivePhase = SemiDivePhase.None;
        semiDiveTimer = 0f;
        dashKickPhase = DashKickPhase.None;
        dashKickTimer = 0f;
        miniComboPhase = MiniComboPhase.None;
        miniComboTimer = 0f;
        if (mover != null)
        {
            mover.EndDiveAttack();
            mover.EndDashKick(mover.IsGrounded);
            mover.EndMiniCombo(mover.IsGrounded);
        }

        if (isDashKickContactImmune)
        {
            isDashKickContactImmune = false;
            if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        }

        if (isMiniComboInvincible)
        {
            isMiniComboInvincible = false;
            if (playerHealth != null) playerHealth.SetContinuousActionInvincible(false);
        }

        if (isExecutingCounter)
        {
            isExecutingCounter = false;
            if (JustEvadeOverlayUI.Instance != null)
            {
                JustEvadeOverlayUI.Instance.FadeOutAndHide(0.15f);
            }
            if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        }

        if (hitboxL != null)
        {
            hitboxL.SetIgnoreInvincible(false);
            hitboxL.SetCustomInvincibleTime(-1f);
            hitboxL.SetAttackProperty(AttackProperty.Normal);
            hitboxL.SetLaunchOnHit(false, Vector2.zero);
            hitboxL.Deactivate();
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(false);
            hitboxR.SetCustomInvincibleTime(-1f);
            hitboxR.SetAttackProperty(AttackProperty.Normal);
            hitboxR.SetLaunchOnHit(false, Vector2.zero);
            hitboxR.Deactivate();
        }

        ForceResetToIdle();
    }

    // 攻撃の中断（チャージ保持を指定可能）
    public void CancelAttack(bool resetCharge = true)
    {
        finisherExplosionTween?.Kill();
        majinkenExplosionTween?.Kill();
        isWaitingShoryuApexExplosion = false;
        pendingReleaseTimer = 0f;
        dashKickPhase = DashKickPhase.None;
        miniComboPhase = MiniComboPhase.None;
        if (playerHealth != null) playerHealth.CancelActionInvincible();
        EndCounterWindow();
        ReturnToIdle();
        if (resetCharge) ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

    public void CancelAttack() => CancelAttack(true);

    // アイドル姿勢への強制リセット
    private void ForceResetToIdle()
    {
        if (anim != null && gameObject.activeInHierarchy)
        {
            anim.Play("Fighter_Idle", 0, 0f);
            anim.Update(0f);
        }

        if (fistLTransform != null)
        {
            fistLTransform.localPosition = defaultPosL;
            fistLTransform.localRotation = defaultRotL;
        }
        if (fistRTransform != null)
        {
            fistRTransform.localPosition = defaultPosR;
            fistRTransform.localRotation = defaultRotR;
        }
    }

    // チャージ段階の更新
    private void UpdateChargeLevel()
    {
        bool canUseStrongCharge = (gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Armor);
        int prevLevel = currentChargeLevel;

        if (canUseStrongCharge && chargeTimer >= strongChargeTime) currentChargeLevel = 3;
        else if (chargeTimer >= fullChargeTime) currentChargeLevel = 2;
        else if (chargeTimer >= semiChargeTime) currentChargeLevel = 1;
        else currentChargeLevel = 0;

        if (currentChargeLevel > prevLevel)
        {
            transform.DOKill(complete: true);
            transform.DOPunchScale(Vector3.one * 0.2f, 0.12f, vibrato: 1);
        }

        UpdateGlowColor();
    }

    // 拳のチャージ発光色の更新
    private void UpdateGlowColor()
    {
        if (fistRSr == null) return;

        if (IsBuffActive && currentChargeLevel == 0)
        {
            float blinkSpeed = IsBuffExpiring ? 24f : 8f;
            Color auraColor = IsBuffExpiring ? new Color(0.85f, 0.95f, 1f) : new Color(0.3f, 0.7f, 1f);
            float auraBlink = Mathf.PingPong(Time.time * blinkSpeed, 1f);
            fistRSr.color = Color.Lerp(originalFistColor, auraColor, auraBlink);
            return;
        }

        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => originalFistColor
        };

        if (currentChargeLevel > 0)
        {
            float blink = Mathf.PingPong(Time.time * 12f, 1f);
            fistRSr.color = Color.Lerp(originalFistColor, targetColor, blink);
        }
        else
        {
            fistRSr.color = originalFistColor;
        }
    }

    // チャージ状態のリセット
    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (fistRSr != null) fistRSr.color = originalFistColor;
    }

    // 闘気覚醒バフ用の手元炎パーティクルの表示切り替え
    private void SetBuffFlamesActive(bool active)
    {
        UpdateSingleFlame(buffFlameL, active);
        UpdateSingleFlame(buffFlameR, active);
    }

    // 個別炎パーティクルの再生・停止制御
    private void UpdateSingleFlame(ParticleSystem flame, bool active)
    {
        if (flame == null) return;
        if (active)
        {
            if (!flame.isPlaying) flame.Play(true);
        }
        else
        {
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}