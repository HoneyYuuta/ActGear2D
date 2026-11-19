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

    [Header("つよつよチャージ専用モーション設定")]
    [Tooltip("つよつよチャージ時に再生するアニメーションステート名")]
    [SerializeField] private string strongChargeAnimName = "Fighter_Punch2";

    [Header("瞬動カウンター設定")]
    [SerializeField] private int counterDamage = 7;
    [SerializeField] private float slowMotionDuration = 0.45f;
    [SerializeField] private float counterRushSpeed = 22f;
    [SerializeField] private float counterAttackDistance = 1.0f;
    [SerializeField] private LayerMask groundLayer;

    [Header("ダッシュ攻撃設定")]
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

    [Header("闘気覚醒：手元の炎エフェクト")]
    [SerializeField] private ParticleSystem buffFlameL;
    [SerializeField] private ParticleSystem buffFlameR;

    [Header("サブバランス専用：空中ボディブロー設定")]
    [SerializeField] private string airBlowAnimName = "Fighter_AirBlow";
    [SerializeField] private int airBlowDamage = 2;
    [SerializeField] private float airBlowDuration = 0.16f;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private PlayerHealth playerHealth;

    private int comboStep = 0;
    private float actionTimer = 0f;
    private float currentActionDuration = 0f;
    private bool isAttacking = false;
    private bool hasBufferedNextAttack = false;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;

    private bool isInCounterWindow = false;
    private float counterTimer = 0f;
    private Transform counterTarget;
    private bool isExecutingCounter = false;

    private float buffTimer = 0f;
    public bool IsBuffActive => buffTimer > 0f;
    public bool IsAttacking => isAttacking;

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
        }
    }

    // オブジェクト有効化時に状態をリセットし、バフ中なら手元の炎を再開
    void OnEnable()
    {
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

    // 更新ループ（ダッシュ中のチャージ維持およびバフ炎の終了監視）
    void Update()
    {
        if (buffTimer > 0f)
        {
            buffTimer -= Time.deltaTime;
            if (buffTimer <= 0f)
            {
                SetBuffFlamesActive(false);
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
            actionTimer += Time.deltaTime;

            bool isAirSpecial = mover != null && !mover.IsGrounded && IsSubBalance();

            // 地上通常コンボの先行入力派生（※空中専用技の動作中は絶対に地上コンボへ化けないようブロック）
            if (!isAirSpecial && actionTimer >= 0.08f && hasBufferedNextAttack && comboStep > 0 && comboStep < 5)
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

        // チャージ入力処理（ダッシュ中もチャージ加算を継続）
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
                    // ダッシュ中でなければ通常攻撃を実行
                    if (mover == null || !mover.IsDashing)
                    {
                        HandleNormalAttackInput();
                    }
                }

                ResetCharge();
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

    // ダッシュ攻撃の実行
    public void PerformFighterDashAttack()
    {
        CancelAttack(resetCharge: false);
        EndCounterWindow();

        anim.Play("Fighter_Punch2", 0, 0f);
        ApplyHitboxDamage(PunchHand.Right, dashAttackDamage);
        if (hitboxR != null) hitboxR.SetAttackProperty(AttackProperty.Normal);
        StartHoldingPose(0.2f, false);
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
            if (comboStep < 5)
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

        int finalDamage = airBlowDamage + (IsBuffActive ? 1 : 0);
        ApplyHitboxDamage(PunchHand.Right, finalDamage);
        if (hitboxR != null) hitboxR.SetAttackProperty(AttackProperty.Normal);

        if (IsBuffActive)
        {
            SpawnMiniExplosion(PunchHand.Right);
        }
    }

    // サブギアがバランスかどうかの判定
    private bool IsSubBalance()
    {
        return gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }

    // コンボの次の段を実行（接地時のみDOPunchPositionを実行）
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
        hasBufferedNextAttack = false;

        anim.Play($"Fighter_Punch{comboStep}", 0, 0f);

        // 壁ずり中なら壁と逆方向を向いてパンチ
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        int finalDamage = data.damage + (IsBuffActive ? 1 : 0);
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

        // 接地している時のみ踏み込み演出を行い、空中での落下カクつきを防止
        if (mover != null && mover.IsGrounded)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.08f, vibrato: 1);
        }
    }

    // チャージ攻撃の解放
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
                if (anim != null && anim.HasState(0, Animator.StringToHash(strongChargeAnimName)))
                {
                    anim.Play(strongChargeAnimName, 0, 0f);
                }
                else if (anim != null)
                {
                    anim.Play("Fighter_Punch2", 0, 0f);
                }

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

    // 拳の先端からの小型爆発生成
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
        }
        if (hitboxR != null)
        {
            hitboxR.SetIgnoreInvincible(false);
            hitboxR.SetCustomInvincibleTime(-1f);
            hitboxR.SetAttackProperty(AttackProperty.Normal);
        }

        ForceResetToIdle();
    }

    // 攻撃の中断（チャージ保持を指定可能）
    public void CancelAttack(bool resetCharge = true)
    {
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