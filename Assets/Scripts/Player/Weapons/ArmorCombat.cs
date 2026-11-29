using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのメイン武器「実体弾マシンガン」および同名特化フルバーストを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 実体弾マシンガンの長押し掃射・連射制御と上下エイム
/// 2. 前隙構え(Ready) ➔ 反動連射(Shoot) ➔ 撃ち終わり後隙(Recover)のシーケンス管理
/// 3. ダッシュ攻撃時の誤爆防止
/// 4. アーマー×アーマー同名特化『フルバースト・マイクロミサイル』：
///    ガトリングを0.8秒以上撃ち続けると、背中から追尾ミサイルが自動でポンポン発射される！
/// =========================================================================================
/// </summary>
public class ArmorCombat : MonoBehaviour
{
    [Header("パーツ参照")]
    [Tooltip("子オブジェクト（Gun_Model）のAnimator")]
    [SerializeField] private Animator gunAnim;
    [Tooltip("発射する実体弾のプレハブ")]
    [SerializeField] private GameObject bulletPrefab;
    [Tooltip("弾が飛び出す銃口の位置")]
    [SerializeField] private Transform firePoint;

    [Header("発射パラメータ")]
    [Tooltip("撃ち始めに銃を構える時間（前隙）")]
    [SerializeField] private float readyDuration = 0.12f;
    [Tooltip("弾と弾の発射間隔（秒）")]
    [SerializeField] private float fireRate = 0.1f;
    [Tooltip("連打の隙間で射撃が途切れないための入力猶予時間（秒）")]
    [SerializeField] private float tapBufferTime = 0.25f;
    [Tooltip("撃ち終わった後の重厚な後隙時間（秒）")]
    [SerializeField] private float postFireRecovery = 0.5f;

    [Header("アーマー×アーマー同名特化：追尾ミサイル設定")]
    [Tooltip("発射する追尾ミサイルのプレハブ")]
    [SerializeField] private GameObject homingMissilePrefab;
    [Tooltip("ミサイルが飛び出す背中の位置（未設定ならプレイヤーの背後から発射）")]
    [SerializeField] private Transform backpackMissilePoint;
    [Tooltip("ガトリングを撃ち始めてからミサイルが出始めるまでの時間（秒）")]
    [SerializeField] private float missileStartupTime = 0.8f;
    [Tooltip("ミサイルが発射される周期（秒）")]
    [SerializeField] private float missileInterval = 0.35f;

    [Header("ダッシュ攻撃専用モーション設定")]
    [SerializeField] private string tackleAnimName = "Armor_Tackle";

    [Header("上下エイム設定")]
    [SerializeField] private float aimSpeed = 120f;
    [SerializeField] private float maxUpAngle = 60f;
    [SerializeField] private float maxDownAngle = 45f;

    [Header("サブバランス専用：空中ホバーガトリング設定")]
    [SerializeField] private float airHoverMaxDuration = 1.2f;  // 完全静止ホバー時間
    [SerializeField] private float airFallAcceleration = 8.0f;  // ホバー終了後の落下加速度
    [SerializeField] private float airMaxFallSpeed = 10.0f;     // 最大落下速度制限
    [SerializeField] private float airMaxDownAngle = 80f;

    private bool isAirHovering = false;
    private float airHoverTimer = 0f;
    private float currentAirFallSpeed = 0f; // 現在の徐々に増える落下速度

    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private PlayerController playerController;

    private float fireTimer = 0f;
    private float readyTimer = 0f;
    private float inputBufferTimer = 0f;
    private float recoveryTimer = 0f;
    private bool isReadying = false;
    private bool isFiring = false;
    private float currentAimAngle = 0f;

    public bool IsFiring => isFiring || isReadying;
    public bool IsBusy => isFiring || isReadying || recoveryTimer > 0f;
    private float continuousFireDuration = 0f;
    private float missileTimer = 0f;

    // 各種コンポーネントの参照取得とギアチェンジイベントの登録
    void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();
        playerController = GetComponentInParent<PlayerController>();

        if (gunAnim == null) gunAnim = GetComponentInChildren<Animator>();

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
            // サブギアが切り替わった時も即座にホバーを強制解除
            gearManager.OnSubGearChanged += (subGear) => EndAirHover();
        }
    }

    // オブジェクト有効化時に状態をクリーンな待機姿勢へ戻す
    void OnEnable()
    {
        CancelAttack();
    }

    // 毎フレームの入力検知、射撃ループ、追尾ミサイル自動射出の実行
    void Update()
    {
        if (playerInput == null) return;

        // 被弾ノックバック中はガトリングの接地足止め処理を行わず即中断
        if (mover != null && mover.IsKnockedBack)
        {
            if (isFiring || isReadying) CancelAttack();
            return;
        }

        // サブギアがバランスでなくなったら即座にホバー強制解除
        if (isAirHovering && !IsSubBalance())
        {
            EndAirHover();
        }

        // 空中ホバー制御：無重力を死守し、静止時間終了後に徐々に加速落下
        if (isAirHovering)
        {
            airHoverTimer -= Time.deltaTime;

            if (mover != null)
            {
                var rb = mover.GetComponent<Rigidbody2D>();
                // ブースト終了等で重力が戻されても、ホバー中は無重力（0）を死守
                rb.gravityScale = 0f;

                if (airHoverTimer > 0f)
                {
                    // 設定秒数内はY軸を完全ゼロ固定（高度をピタッと水平維持！）
                    currentAirFallSpeed = 0f;
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
                }
                else
                {
                    // 静止終了後は、重力のように徐々に下向きへ加速落下
                    currentAirFallSpeed = Mathf.MoveTowards(currentAirFallSpeed, -airMaxFallSpeed, airFallAcceleration * Time.deltaTime);
                    rb.linearVelocity = new Vector2(rb.linearVelocity.x, currentAirFallSpeed);
                }

                // 地面に着地したらホバー終了
                if (mover.IsGrounded)
                {
                    EndAirHover();
                }
            }
        }

        if (mover != null && mover.IsDashing) return;

        // ガトリング射撃中または構え中、地上にいる時は絶対に足を止める（着地・サブ武器割り込み防止）
        if (isFiring || isReadying)
        {
            if (mover != null && mover.IsGrounded)
            {
                mover.SetVelocityX(0f);
            }
        }

        // 撃ち終わり後隙タイマーの処理
        if (recoveryTimer > 0f)
        {
            recoveryTimer -= Time.deltaTime;
            if (recoveryTimer <= 0f)
            {
                if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
            }
        }

        if (recoveryTimer <= 0f && playerInput.AttackPressed)
        {
            inputBufferTimer = tapBufferTime;
        }

        if (inputBufferTimer > 0f)
        {
            inputBufferTimer -= Time.deltaTime;
        }

        bool isWantsToShoot = (playerInput.AttackHeld || inputBufferTimer > 0f) && recoveryTimer <= 0f;

        bool isSubBusy = (playerController != null && playerController.IsSubAttacking);

        if (isWantsToShoot)
        {
            if (!isFiring && !isReadying)
            {
                if (!isSubBusy)
                {
                    StartReadying();
                }
            }
            else if (isFiring)
            {
                // ガトリング弾の等間隔発射
                fireTimer -= Time.deltaTime;
                if (fireTimer <= 0f)
                {
                    Shoot();
                    fireTimer = fireRate;
                }

                // アーマー×アーマー時：連続射撃時間を計測し追尾ミサイルを自動射出！
                HandleArmorSynergyMissiles();
            }
        }
        else
        {
            if (isFiring || isReadying)
            {
                StopShooting();
            }
        }

        // 前隙構えカウントダウン
        if (isReadying)
        {
            readyTimer -= Time.deltaTime;
            if (readyTimer <= 0f)
            {
                isReadying = false;
                isFiring = true;
                continuousFireDuration = 0f;
                missileTimer = 0f;
                if (gunAnim != null) gunAnim.Play("Armor_Shoot", 0, 0f);
                fireTimer = 0f;
            }
        }

        // 上下エイムの反映
        if (isFiring || isReadying)
        {
            HandleAiming();
        }
        else
        {
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, 0f, aimSpeed * Time.deltaTime);
            ApplyAimRotation();
        }

        // アニメーション更新後に銃身のエイム角度を確実に見た目へ反映
        void LateUpdate()
        {
            if (isFiring || isReadying)
            {
                ApplyAimRotation();
            }
        }
    }

    // アーマー×アーマー同名特化時の追尾ミサイル自動射出ロジック
    private void HandleArmorSynergyMissiles()
    {
        if (gearManager == null || !gearManager.IsSynergy(GearType.Armor, GearType.Armor)) return;
        if (homingMissilePrefab == null) return;

        continuousFireDuration += Time.deltaTime;

        // ガトリングを0.8秒以上撃ち続けたらミサイルが発動！
        if (continuousFireDuration >= missileStartupTime)
        {
            missileTimer -= Time.deltaTime;
            if (missileTimer <= 0f)
            {
                FireHomingMissile();
                missileTimer = missileInterval;
            }
        }
    }

    // 背中から斜め上空へ追尾ミサイルを発射する
    private void FireHomingMissile()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 spawnPos = backpackMissilePoint != null ? backpackMissilePoint.position : (transform.position + new Vector3(-dir * 0.3f, 0.4f, 0f));

        // 背中から斜め上（45度）へ打ち出す初期方向
        Vector2 launchDir = new Vector2(dir * 0.6f, 1.0f).normalized;

        Transform target = FindNearestFrontEnemy(dir);

        GameObject missileObj = Instantiate(homingMissilePrefab, spawnPos, Quaternion.identity);
        var missile = missileObj.GetComponent<HomingMissile>();
        if (missile != null)
        {
            missile.Launch(launchDir, target);
        }
    }

    // 前方にいる最も近い敵（EnemyBase継承すべて）を探索する
    private Transform FindNearestFrontEnemy(float facingDir)
    {
        Transform nearest = null;
        float minDistance = float.MaxValue;
        Vector3 myPos = transform.position;

        var enemies = FindObjectsByType<EnemyBase>();
        foreach (var e in enemies)
        {
            if (e.CurrentHp <= 0) continue;

            // 前方にいる敵だけを対象にする
            if ((e.transform.position.x - myPos.x) * facingDir > 0)
            {
                float dist = Vector3.Distance(myPos, e.transform.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    nearest = e.transform;
                }
            }
        }

        return nearest;
    }

    // ダッシュ攻撃時に専用タックルモーションを再生する
    public void PlayTackleAnimation()
    {
        CancelAttack();
        if (gunAnim != null && HasParameter(gunAnim, tackleAnimName))
        {
            gunAnim.Play(tackleAnimName, 0, 0f);
        }
    }

    // アニメーターに指定ステートが存在するか安全確認する
    private bool HasParameter(Animator animator, string stateName)
    {
        return animator.HasState(0, Animator.StringToHash(stateName));
    }

    // 前隙タメを開始し足を止める（空中通常時はホバー、壁ずり中は通常ずり落ちを維持）
    private void StartReadying()
    {
        isReadying = true;
        readyTimer = readyDuration;

        // 壁ずり中なら壁と逆（部屋の内側）を向いて射撃開始
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        // 空中で壁ずり中でなく、サブがバランスなら空中ホバー開始
        if (mover != null && !mover.IsGrounded && !mover.IsWallSliding && IsSubBalance())
        {
            isAirHovering = true;
            airHoverTimer = airHoverMaxDuration;
            currentAirFallSpeed = 0f;
            mover.StartHoverPhysics();
            currentAimAngle = -45f;
            ApplyAimRotation();
        }
        else
        {
            // 地上にいる時のみ足を止める（壁ずり中はずり落ちを止めない）
            if (mover != null && mover.IsGrounded)
            {
                mover.ApplyRecovery(999f);
            }
        }

        if (gunAnim != null) gunAnim.Play("Armor_Ready", 0, 0f);
    }

    // 実体弾を前方に撃ち出す（プレイヤーの慣性速度を弾速へ上乗せ）
    private void Shoot()
    {
        if (bulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 shootDir = GetCalculatedShootDirection();

        // プレイヤーの水平速度（X軸）を取得し、射撃方向と同じ向きなら弾速へ加算
        float playerVx = 0f;
        if (mover != null)
        {
            float vx = mover.GetComponent<Rigidbody2D>().linearVelocity.x;
            if (Mathf.Sign(vx) == Mathf.Sign(shootDir.x))
            {
                playerVx = Mathf.Abs(vx);
            }
        }

        GameObject bulletObj = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);
        var bullet = bulletObj.GetComponent<ArmorBullet>();
        if (bullet != null)
        {
            bullet.Launch(shootDir, playerVx);
        }
    }

    // 弾の進行方向ベクトルを算出する（壁ずり中は壁の反対方向を基準にする）
    private Vector2 GetCalculatedShootDirection()
    {
        float dir = mover != null ? (mover.IsWallSliding ? -mover.WallDirection : mover.FacingDirection) : 1f;
        float rad = currentAimAngle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * dir, Mathf.Sin(rad)).normalized;
    }

    // 射撃を停止し後隙時間をセットして銃を下ろす
    private void StopShooting()
    {
        EndAirHover();
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;
        continuousFireDuration = 0f;
        missileTimer = 0f;

        recoveryTimer = postFireRecovery;
        if (mover != null) mover.ApplyRecovery(postFireRecovery);

        if (gunAnim != null) gunAnim.Play("Armor_Recover", 0, 0f);
    }

    // エイム角度制御（W/Sエイム優先、壁ずり中は角度キープ保証）
    private void HandleAiming()
    {
        float vInput = playerInput.VerticalInput;
        float hInput = playerInput.MoveInput;
        float currentFacing = mover != null ? mover.FacingDirection : 1f;
        bool isWallSliding = mover != null && mover.IsWallSliding;

        // 1. 後ろキー入力：地上や通常空中ならパッと反対側へ振り向く（壁ずり中は反転しない）
        if (!isWallSliding && hInput != 0 && Mathf.Sign(hInput) != currentFacing)
        {
            float newDir = Mathf.Sign(hInput);
            if (mover != null)
            {
                mover.transform.localScale = new Vector3(newDir, 1f, 1f);
            }
            ApplyAimRotation();
            return;
        }

        // 2. W/S入力：上下に角度を変更（最優先処理）
        if (vInput > 0.1f)
        {
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, maxUpAngle, aimSpeed * Time.deltaTime);
            ApplyAimRotation();
            return;
        }
        else if (vInput < -0.1f)
        {
            float targetDown = isAirHovering ? airMaxDownAngle : maxDownAngle;
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, -targetDown, aimSpeed * Time.deltaTime);
            ApplyAimRotation();
            return;
        }

        // 3. 前キー入力：壁ずり中でなく、W/Sを押していない時だけ真横（0度）へスムーズに復帰
        if (!isWallSliding && hInput != 0 && Mathf.Sign(hInput) == currentFacing)
        {
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, 0f, aimSpeed * Time.deltaTime);
            ApplyAimRotation();
            return;
        }

        ApplyAimRotation();
    }

    // 計算したエイム角度をTransformに反映する
    private void ApplyAimRotation()
    {
        transform.localRotation = Quaternion.Euler(0f, 0f, currentAimAngle);
    }

    // 射撃を即座に中断して待機姿勢へ戻す
    public void CancelAttack()
    {
        EndAirHover();
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;
        recoveryTimer = 0f;
        continuousFireDuration = 0f;
        missileTimer = 0f;
        currentAimAngle = 0f;
        transform.localRotation = Quaternion.identity;

        if (mover != null) mover.CancelRecovery();
        if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
    }

    // 空中ホバーの終了と重力復帰
    private void EndAirHover()
    {
        if (isAirHovering)
        {
            isAirHovering = false;
            airHoverTimer = 0f;
            if (mover != null) mover.StopHoverPhysics();
        }
    }

    // サブギアがバランスかどうかの判定
    private bool IsSubBalance()
    {
        return gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Balance;
    }
}