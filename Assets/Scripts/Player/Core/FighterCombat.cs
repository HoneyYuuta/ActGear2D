using UnityEngine;
using DG.Tweening;

/// <summary>
/// 攻撃時にどちらの拳を使うかを指定する列挙型
/// </summary>
public enum PunchHand
{
    Left,   // 左手
    Right,  // 右手
    Both    // 両手
}

/// <summary>
/// パンチ1段ごとの設定データを保持するクラス
/// </summary>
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
/// 2. ファイター専用ダッシュ攻撃（PerformFighterDashAttack）：足を止めずに前進打撃
/// 3. ★同名特化『瞬動カウンター』：
///    ・ジャスト回避成立 ➔ 画面赤オーバーレイ ＆ スローモーション（0.35秒）
///    ・攻撃ボタン入力 ➔ 上下に幕が「にゅっ」と開くスリット演出 ➔ 残像超高速接近 ➔ 敵背後から特大カウンター一閃！
/// 4. チャージ攻撃（Lv1前進ストレート、Lv2打ち上げ昇竜拳、Lv3その場正拳突き爆発）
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

    [Header("★瞬動カウンター設定（ファイター×ファイター同名特化）")]
    [Tooltip("カウンター攻撃の特大ダメージ")]
    [SerializeField] private int counterDamage = 7;
    [Tooltip("ジャスト回避成功時のスロー時間（実時間秒）")]
    [SerializeField] private float slowMotionDuration = 0.35f;

    [Header("【ファイター×ファイター】ダッシュ攻撃設定")]
    [Tooltip("ダッシュ攻撃のダメージ")]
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

        // スローモーションカウンター待機中の処理（実時間計測）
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

    /// <summary>
    /// PlayerHealthから呼ばれ、ジャスト回避成功時のスロー＆赤画面を開始する関数
    /// </summary>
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

        HitStopManager.Play(0.04f);
    }

    /// <summary>
    /// カウンター入力時：スリット展開 ➔ 残像超高速接近 ➔ 背後から特大カウンター一閃！
    /// </summary>
    private void ExecuteShundoCounter()
    {
        isInCounterWindow = false;

        if (JustEvadeOverlayUI.Instance != null)
        {
            JustEvadeOverlayUI.Instance.OpenSlitAndDisappear(0.25f);
        }

        Time.timeScale = 1f;

        if (counterTarget == null)
        {
            EndCounterWindow();
            return;
        }

        Transform playerRoot = mover.transform;
        float targetDir = Mathf.Sign(counterTarget.position.x - playerRoot.position.x);
        if (targetDir == 0) targetDir = mover.FacingDirection;

        Vector3 behindPos = counterTarget.position + new Vector3(targetDir * 1.0f, 0f, 0f);
        mover.FaceDirection(-targetDir);

        // 残像を出しながら一瞬で背後へ移動
        playerRoot.DOKill();
        playerRoot.DOMove(behindPos, 0.06f).SetEase(Ease.OutQuad).OnComplete(() =>
        {
            anim.Play("Fighter_Punch5", 0, 0f);
            ApplyHitboxDamage(PunchHand.Left, counterDamage);

            var enemy = counterTarget.GetComponent<DummyEnemy>();
            if (enemy != null) enemy.TakeDamage(counterDamage, hitStop: 0.18f);

            var boss = counterTarget.GetComponent<SimpleBoss>();
            if (boss != null) boss.TakeDamage(counterDamage, hitStop: 0.2f);

            if (explosionPrefab != null)
            {
                Instantiate(explosionPrefab, counterTarget.position, Quaternion.identity);
            }

            // 後隙の維持を開始
            StartHoldingPose(0.4f, true);
        });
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

    /// <summary>
    /// ★修正：古い変数を使わず、現行のactionTimer/currentActionDurationで安全に後隙ポーズ維持を開始する
    /// </summary>
    private void StartHoldingPose(float duration, bool lockMove)
    {
        isAttacking = true;
        actionTimer = 0f;
        currentActionDuration = duration;
        currentCancelWindow = duration; // カウンター技やダッシュ技の後は即座にキャンセルさせない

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