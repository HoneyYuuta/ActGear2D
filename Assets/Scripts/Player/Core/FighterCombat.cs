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
    [Tooltip("振りが終わる時間（秒）")]
    public float comboCancelWindow = 0.08f;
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
/// 1. 通常5連パンチコンボの先行入力＆後隙制御
/// 2. ★瞬動カウンター（表裏選択 ＆ 壁埋まり完全自動防止版）：
///    ・デフォルトは敵の前方（正面）へ突進
///    ・左右キー入力で「任意の方向（背後/正面）」を選択可能
///    ・壁に密着している場合は、Raycastで壁を検知し【空いている側へ自動補正】して壁埋まりを根絶！
/// 3. チャージ攻撃（Lv1前進ストレート、Lv2打ち上げ昇竜拳、Lv3その場正拳突き爆発）
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Animator))]
public class FighterCombat : MonoBehaviour
{
    [Header("当たり判定パーツ（左右の拳）")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private AttackHitbox hitboxR;

    [Header("【通常5連撃調整】手 / ダメージ / 振りの時間 / 全体拘束時間")]
    [SerializeField] private FighterActionData punch1 = new FighterActionData { hand = PunchHand.Right, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch2 = new FighterActionData { hand = PunchHand.Left, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch3 = new FighterActionData { hand = PunchHand.Right, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch4 = new FighterActionData { hand = PunchHand.Left, damage = 1, comboCancelWindow = 0.08f, actionDuration = 0.2f, lockMovement = false };
    [SerializeField] private FighterActionData punch5 = new FighterActionData { hand = PunchHand.Left, damage = 2, comboCancelWindow = 0.15f, actionDuration = 0.45f, lockMovement = true };

    [Header("【チャージ技調整】")]
    [SerializeField] private FighterActionData semiCharge = new FighterActionData { hand = PunchHand.Right, damage = 2, comboCancelWindow = 0.12f, actionDuration = 0.22f, lockMovement = false };
    [SerializeField] private FighterActionData fullCharge = new FighterActionData { hand = PunchHand.Left, damage = 4, comboCancelWindow = 0.15f, actionDuration = 0.45f, lockMovement = false };
    [SerializeField] private FighterActionData strongCharge = new FighterActionData { hand = PunchHand.Right, damage = 6, comboCancelWindow = 0.2f, actionDuration = 0.5f, lockMovement = true };

    [Header("★瞬動カウンター設定")]
    [Tooltip("カウンター攻撃の特大ダメージ")]
    [SerializeField] private int counterDamage = 7;
    [Tooltip("見切り成功時のスロー時間（実時間秒）")]
    [SerializeField] private float slowMotionDuration = 0.45f;
    [Tooltip("カウンター時の残像突進スピード")]
    [SerializeField] private float counterRushSpeed = 22f;
    [Tooltip("敵と密着して殴る間合い距離")]
    [SerializeField] private float counterAttackDistance = 1.0f;
    [Tooltip("壁埋まりを検知する地形レイヤー")]
    [SerializeField] private LayerMask groundLayer;

    [Header("【ファイター×ファイター】ダッシュ攻撃設定")]
    [SerializeField] private int dashAttackDamage = 3;

    [Header("地上での移動・跳躍力")]
    [SerializeField] private float groundStepSpeed = 16f;
    [SerializeField] private float groundShoryuUp = 16f;
    [SerializeField] private float groundShoryuForward = 4f;

    [Header("空中での力加減")]
    [SerializeField] private float airStepSpeed = 10f;
    [SerializeField] private float airShoryuUp = 10f;
    [SerializeField] private float airShoryuForward = 3f;

    [Header("チャージ時間の閾値（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("爆発エフェクトプレハブ")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject miniExplosionPrefab;

    [Header("演出設定")]
    [SerializeField] private float stepForwardForce = 0.12f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private PlayerHealth playerHealth;

    private int comboStep = 0;
    private float actionTimer = 0f;
    private float currentActionDuration = 0f;
    private float currentCancelWindow = 0f;
    private bool isAttacking = false;
    private bool hasBufferedNextAttack = false;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;

    // カウンター管理変数
    private bool isInCounterWindow = false;
    private float counterTimer = 0f;
    private Transform counterTarget;
    private bool isExecutingCounter = false;

    private float buffTimer = 0f;
    public bool IsBuffActive => buffTimer > 0f;

    private Transform fistLTransform;
    private Transform fistRTransform;
    private Vector3 defaultPosL, defaultPosR;
    private Quaternion defaultRotL, defaultRotR;
    private SpriteRenderer fistRSr;
    private Color originalFistColor = Color.white;

    public bool IsRecoveryCancelable => isAttacking && (actionTimer >= currentCancelWindow);

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();
        playerHealth = GetComponentInParent<PlayerHealth>();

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

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void OnEnable()
    {
        ForceResetToIdle();
        ResetCharge();
    }

    public void ActivateAuraBuff(float duration)
    {
        buffTimer = duration;
    }

    void Update()
    {
        if (buffTimer > 0f) buffTimer -= Time.deltaTime;

        // スロー中（カウンター待機中）の処理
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
            actionTimer += Time.deltaTime;

            if (actionTimer >= currentCancelWindow && mover != null)
            {
                mover.SetCanDashCancel(true);
            }

            if (actionTimer >= currentCancelWindow && hasBufferedNextAttack && comboStep < 5)
            {
                hasBufferedNextAttack = false;
                PerformNextComboStep();
                return;
            }

            if (actionTimer >= currentActionDuration)
            {
                ReturnToIdle();
            }
        }

        if (playerInput == null) return;

        if (mover != null && mover.IsDashing) return;

        if (playerInput.AttackHeld)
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
                if (currentChargeLevel > 0)
                {
                    ReleaseChargeAttack();
                }
                else
                {
                    HandleNormalAttackInput();
                }

                ResetCharge();
            }
        }
    }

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

    /// <summary>
    /// ★カウンター入力時：プレイヤー入力（左右選択）と壁判定を考慮して出現位置を決定し突進！
    /// </summary>
    private void ExecuteShundoCounter()
    {
        isInCounterWindow = false;
        isExecutingCounter = true;

        Transform playerRoot = mover.transform;
        Vector3 targetPos = (counterTarget != null) ? counterTarget.position : (playerRoot.position + Vector3.right * mover.FacingDirection * 2f);

        // 斜めスリット展開
        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.OpenSlitTowardsTarget(playerRoot.position, targetPos, 0.2f);
        }

        // スロー解除
        Time.timeScale = 1f;

        // ★★★ スマート出現位置決定ロジック（表裏選択 ＆ 壁埋まり自動回避） ★★★
        Vector3 chosenPos = CalculateSafeCounterPosition(playerRoot.position, targetPos, out float facingDirAfterWarp);

        // 敵までの距離と突進時間を計算
        float distance = Vector3.Distance(playerRoot.position, chosenPos);
        float rushDuration = Mathf.Max(0.08f, distance / counterRushSpeed);

        if (playerHealth != null) playerHealth.IsContactDamageImmune = true;

        // 突進開始
        playerRoot.DOKill();
        playerRoot.DOMove(chosenPos, rushDuration).SetEase(Ease.OutQuad).OnComplete(() =>
        {
            // 敵の方を確実に向く
            mover.FaceDirection(facingDirAfterWarp);

            // カウンターアッパー炸裂！
            anim.Play("Fighter_Punch5", 0, 0f);
            ApplyHitboxDamage(PunchHand.Left, counterDamage);

            if (counterTarget != null)
            {
                var targetRb = counterTarget.GetComponent<Rigidbody2D>();
                if (targetRb != null) targetRb.linearVelocity = Vector2.zero;

                var enemy = counterTarget.GetComponent<DummyEnemy>();
                if (enemy != null) enemy.TakeDamage(counterDamage, hitStop: 0.18f);

                var boss = counterTarget.GetComponent<SimpleBoss>();
                if (boss != null) boss.TakeDamage(counterDamage, hitStop: 0.2f);

                if (explosionPrefab != null)
                {
                    Instantiate(explosionPrefab, counterTarget.position, Quaternion.identity);
                }
            }

            StartHoldingPose(0.4f, true);
        });
    }

    /// <summary>
    /// ★プレイヤーの入力と壁の有無を判定し、最も安全で意図通りの着地座標を計算する関数
    /// </summary>
    private Vector3 CalculateSafeCounterPosition(Vector3 myPos, Vector3 targetPos, out float facingDir)
    {
        float inputX = playerInput != null ? playerInput.MoveInput : 0f;
        float desiredSide = 0f; // -1: 敵の左側, +1: 敵の右側

        // 1. 希望の方向を決定（左右入力があれば入力側、ニュートラルなら手前/正面）
        if (Mathf.Abs(inputX) > 0.1f)
        {
            // 入力された側（左キーなら敵の左、右キーなら敵の右）へ行く！
            desiredSide = Mathf.Sign(inputX);
        }
        else
        {
            // 【デフォルト】：もともと自分がいた側（正面）に出現！
            desiredSide = (myPos.x < targetPos.x) ? -1f : 1f;
        }

        // 2. ★壁めり込みチェック（Raycastで壁があるか調べる）
        float checkDist = counterAttackDistance + 0.3f;
        RaycastHit2D hitLeft = Physics2D.Raycast(targetPos, Vector2.left, checkDist, groundLayer);
        RaycastHit2D hitRight = Physics2D.Raycast(targetPos, Vector2.right, checkDist, groundLayer);

        bool isLeftBlocked = hitLeft.collider != null;
        bool isRightBlocked = hitRight.collider != null;

        // 希望した側が壁で埋まっていたら、自動的に空いている反対側へ切り替える！
        if (desiredSide < 0 && isLeftBlocked && !isRightBlocked)
        {
            desiredSide = 1f; // 左が壁なので右（空いている側）へ！
        }
        else if (desiredSide > 0 && isRightBlocked && !isLeftBlocked)
        {
            desiredSide = -1f; // 右が壁なので左（空いている側）へ！
        }

        // 3. 最終出現座標の決定（敵から指定距離だけ離れた位置）
        Vector3 finalPos = targetPos + new Vector3(desiredSide * counterAttackDistance, 0f, 0f);

        // 敵を見る向き（敵の左に出たなら右向き[+1]、右に出たなら左向き[-1]）
        facingDir = -desiredSide;

        return finalPos;
    }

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

    public void PerformFighterDashAttack()
    {
        CancelAttack();
        EndCounterWindow();

        anim.Play("Fighter_Punch2", 0, 0f);
        ApplyHitboxDamage(PunchHand.Right, dashAttackDamage);
        StartHoldingPose(0.2f, false);
    }

    private void HandleNormalAttackInput()
    {
        if (!isAttacking)
        {
            comboStep = 0;
            PerformNextComboStep();
        }
        else
        {
            if (comboStep < 5)
            {
                hasBufferedNextAttack = true;

                if (actionTimer >= currentCancelWindow)
                {
                    hasBufferedNextAttack = false;
                    PerformNextComboStep();
                }
            }
        }
    }

    private void PerformNextComboStep()
    {
        comboStep++;
        if (comboStep > 5) comboStep = 1;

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
        currentCancelWindow = data.comboCancelWindow;
        hasBufferedNextAttack = false;

        if (mover != null) mover.SetCanDashCancel(false);

        anim.Play($"Fighter_Punch{comboStep}", 0, 0f);

        int finalDamage = data.damage + (IsBuffActive ? 1 : 0);
        ApplyHitboxDamage(data.hand, finalDamage);

        if (IsBuffActive)
        {
            if (comboStep == 5)
            {
                if (explosionPrefab != null && fistLTransform != null)
                {
                    GameObject exp = Instantiate(explosionPrefab, fistLTransform.position, Quaternion.identity, fistLTransform);
                    exp.transform.localPosition = Vector3.zero;
                }
            }
            else
            {
                SpawnMiniExplosion(data.hand);
            }
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }

        if (mover != null)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    private void ReleaseChargeAttack()
    {
        comboStep = 0;
        hasBufferedNextAttack = false;
        bool isGrounded = mover != null && mover.IsGrounded;

        FighterActionData data = currentChargeLevel switch
        {
            1 => semiCharge,
            2 => fullCharge,
            3 => strongCharge,
            _ => semiCharge
        };

        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = data.actionDuration;
        currentCancelWindow = data.comboCancelWindow;

        if (mover != null) mover.SetCanDashCancel(false);

        int finalDamage = data.damage + (IsBuffActive ? 2 : 0);

        switch (currentChargeLevel)
        {
            case 1:
                anim.Play("Fighter_Punch2", 0, 0f);
                ApplyHitboxDamage(data.hand, finalDamage);
                if (IsBuffActive) SpawnMiniExplosion(data.hand);

                float speed = isGrounded ? (groundStepSpeed > 0 ? groundStepSpeed : 16f) : (airStepSpeed > 0 ? airStepSpeed : 10f);
                if (mover != null)
                {
                    mover.DashStep(speed, data.actionDuration);
                }

                if (playerHealth != null)
                {
                    playerHealth.TriggerInvincible(data.actionDuration);
                }
                break;

            case 2:
                anim.Play("Fighter_Punch5", 0, 0f);
                ApplyHitboxDamage(data.hand, finalDamage);

                if (mover != null)
                {
                    float up = isGrounded ? groundShoryuUp : airShoryuUp;
                    float forward = isGrounded ? groundShoryuForward : airShoryuForward;
                    mover.LaunchShoryuken(up, forward);
                }

                if (IsBuffActive && explosionPrefab != null && fistLTransform != null)
                {
                    GameObject exp = Instantiate(explosionPrefab, fistLTransform.position, Quaternion.identity, fistLTransform);
                    exp.transform.localPosition = Vector3.zero;
                }
                break;

            case 3:
                anim.Play("Fighter_Punch2", 0, 0f);
                ApplyHitboxDamage(data.hand, finalDamage);

                Transform punchFist = (data.hand == PunchHand.Right) ? fistRTransform : fistLTransform;
                if (punchFist == null) punchFist = fistRTransform != null ? fistRTransform : transform;

                if (explosionPrefab != null && punchFist != null)
                {
                    GameObject exp = Instantiate(explosionPrefab, punchFist.position, Quaternion.identity, punchFist);
                    exp.transform.localPosition = Vector3.zero;

                    if (IsBuffActive)
                    {
                        exp.transform.localScale *= 1.7f;
                    }
                }
                break;
        }

        if (data.lockMovement && mover != null)
        {
            mover.ApplyRecovery(data.actionDuration);
        }
    }

    private void SpawnMiniExplosion(PunchHand hand)
    {
        GameObject prefabToSpawn = miniExplosionPrefab != null ? miniExplosionPrefab : explosionPrefab;
        if (prefabToSpawn == null) return;

        Transform fist = (hand == PunchHand.Right) ? fistRTransform : fistLTransform;
        if (fist != null)
        {
            GameObject mini = Instantiate(prefabToSpawn, fist.position, Quaternion.identity);
            mini.transform.localScale = Vector3.one * 0.6f;
        }
    }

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

    private void StartHoldingPose(float duration, bool lockMove)
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = duration;
        currentCancelWindow = duration;

        if (lockMove && mover != null)
        {
            mover.ApplyRecovery(duration);
        }
    }

    private void ReturnToIdle()
    {
        isAttacking = false;
        comboStep = 0;
        actionTimer = 0f;
        hasBufferedNextAttack = false;

        if (isExecutingCounter)
        {
            isExecutingCounter = false;
            if (JustEvadeOverlayUI.Instance != null)
            {
                JustEvadeOverlayUI.Instance.FadeOutAndHide(0.15f);
            }
            if (playerHealth != null) playerHealth.IsContactDamageImmune = false;
        }

        if (mover != null) mover.SetCanDashCancel(false);

        ForceResetToIdle();
    }

    public void CancelAttack()
    {
        EndCounterWindow();
        ReturnToIdle();
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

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

    private void UpdateGlowColor()
    {
        if (fistRSr == null) return;

        if (IsBuffActive && currentChargeLevel == 0)
        {
            float auraBlink = Mathf.PingPong(Time.time * 8f, 1f);
            fistRSr.color = Color.Lerp(originalFistColor, new Color(0.3f, 0.7f, 1f), auraBlink);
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

    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (fistRSr != null) fistRSr.color = originalFistColor;
    }
}