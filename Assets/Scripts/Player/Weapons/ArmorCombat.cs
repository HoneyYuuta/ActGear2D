using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのメイン武器（実体弾マシンガン／サブファイター時ショットガン＆ビームソード）を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 通常・バランス・アーマーサブ時：前隙構え ➔ 反動連射 ➔ 重厚後隙、および空中ホバーガトリング・追尾ミサイル
/// 2. サブファイター時：連打検知による等間隔ショットガン連射（移動撃ち対応）、長押しで赤いビームソードを展開
/// 3. 上下エイム（W/S）および壁ずり中の反転射撃制御
/// 4. ダッシュ攻撃時の専用タックルアニメーション再生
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

    [Header("ガトリング発射パラメータ")]
    [Tooltip("撃ち始めに銃を構える時間（前隙）")]
    [SerializeField] private float readyDuration = 0.12f;
    [Tooltip("弾と弾の発射間隔（秒）")]
    [SerializeField] private float fireRate = 0.1f;
    [Tooltip("連打の隙間で射撃が途切れないための入力猶予時間（秒）")]
    [SerializeField] private float tapBufferTime = 0.25f;
    [Tooltip("撃ち終わった後の重厚な後隙時間（秒）")]
    [SerializeField] private float postFireRecovery = 0.5f;

    [Header("サブファイター専用：銃口エネルギーショットガン設定（連打/単押し）")]
    [SerializeField] private string shotgunAnimName = "Armor_Shotgun";
    [SerializeField] private float shotgunPoseHoldDuration = 0.28f;
    [SerializeField] private Material shotgunAdditiveMaterial;
    [SerializeField] private Color shotgunBlastColor = new Color(0.65f, 1f, 0.1f);
    [SerializeField] private float shotgunRange = 4.2f;
    [SerializeField] private float shotgunWidth = 1.6f;
    [SerializeField] private int shotgunDamage = 3;
    [SerializeField] private float shotgunHitStop = 0f;
    [SerializeField] private float shotgunFireInterval = 0.45f;
    [Tooltip("1発目を撃つ時のみ発生する前隙（秒）")]
    [SerializeField] private float shotgunReadyDuration = 0f;
    [Tooltip("連打終了時のみ発生する後隙（秒）")]
    [SerializeField] private float shotgunRecoveryDuration = 0f;
    [SerializeField] private float shotgunVisualDuration = 0.14f;
    [SerializeField] private float shotgunRecoilDistance = 0.14f;
    [SerializeField] private bool shotgunPierceWall = false;
    [SerializeField] private LayerMask groundLayer;

    [Header("サブファイター専用：ビームソード設定（長押し）")]
    [Tooltip("長押しでビームソードに切り替わるまでの時間（秒）")]
    [SerializeField] private float beamSwordHoldThreshold = 0.15f;
    [SerializeField] private Color beamSwordColor = new Color(0.65f, 1f, 0.1f);
    [SerializeField] private float beamSwordRange = 4.5f;
    [SerializeField] private float beamSwordWidth = 0.75f;
    [SerializeField] private int beamSwordDamage = 2;
    [SerializeField] private float beamSwordHitInterval = 0.2f;
    [SerializeField] private float beamSwordHitStop = 0f;
    [SerializeField] private float beamSwordExtendDuration = 0.12f;
    [SerializeField] private float beamSwordRetractDuration = 0.12f;
    [SerializeField] private bool beamSwordPierceWall = false;

    [Header("サブファイター専用：連打検知設定")]
    [Tooltip("連打が途切れたとみなすまでの入力猶予時間（秒）")]
    [SerializeField] private float shotgunTapBufferWindow = 0.35f;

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
    [Tooltip("サブファイター時の高速上下エイム速度（度/秒）")]
    [SerializeField] private float fighterAimSpeed = 360f;
    [SerializeField] private float maxUpAngle = 60f;
    [SerializeField] private float maxDownAngle = 45f;

    [Header("サブバランス専用：空中ホバーガトリング設定")]
    [SerializeField] private float airHoverMaxDuration = 1.2f;
    [SerializeField] private float airFallAcceleration = 8.0f;
    [SerializeField] private float airMaxFallSpeed = 10.0f;
    [SerializeField] private float airMaxDownAngle = 80f;

    private bool isAirHovering = false;
    private float airHoverTimer = 0f;
    private float currentAirFallSpeed = 0f;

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

    private bool isShotgunSequenceActive = false;
    private bool isShotgunReadying = false;
    private float shotgunReadyTimer = 0f;
    private float shotgunCooldownTimer = 0f;
    private float shotgunRecoveryTimer = 0f;
    private float shotgunVisualTimer = 0f;
    private float shotgunHoldTimer = 0f;
    private float shotgunTapBufferTimer = 0f;
    private bool isShotgunPoseActive = false;
    private Vector3 defaultGunModelLocalPos;

    private float beamSwordHoldTimer = 0f;
    private ArmorBeamSword activeBeamSword;

    private float continuousFireDuration = 0f;
    private float missileTimer = 0f;

    // 移動停止が発生する状態か（ショットガン時：前隙・後隙のみ足止め、連射中やソード中は移動可能）
    public bool IsFiring => isFiring || isReadying || isShotgunReadying || shotgunRecoveryTimer > 0f;
    public bool IsBusy => isFiring || isReadying || recoveryTimer > 0f || isShotgunReadying || shotgunRecoveryTimer > 0f;

    // 各種コンポーネントの参照取得とギアチェンジイベント登録
    void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();
        playerController = GetComponentInParent<PlayerController>();

        if (gunAnim == null) gunAnim = GetComponentInChildren<Animator>();
        if (gunAnim != null) defaultGunModelLocalPos = gunAnim.transform.localPosition;
        if (groundLayer == 0) groundLayer = LayerMask.GetMask("Ground");

        if (gearManager != null)
        {
            gearManager.OnGearChanged += HandleGearChanged;
            gearManager.OnSubGearChanged += HandleSubGearChanged;
        }
    }

    // 破棄時のイベント解除
    void OnDestroy()
    {
        if (gearManager != null)
        {
            gearManager.OnGearChanged -= HandleGearChanged;
            gearManager.OnSubGearChanged -= HandleSubGearChanged;
        }
    }

    // メインギア切替時のキャンセル
    private void HandleGearChanged(GearType gear)
    {
        CancelAttack();
    }

    // サブギア切替時のホバーおよびショットガン・ビームソード・ガトリング切替リセット
    private void HandleSubGearChanged(GearType subGear)
    {
        EndAirHover();
        if (subGear != GearType.Fighter)
        {
            beamSwordHoldTimer = 0f;
            isShotgunSequenceActive = false;
            shotgunTapBufferTimer = 0f;
            StopBeamSword(immediate: true);

            if (isShotgunReadying || shotgunRecoveryTimer > 0f)
            {
                isShotgunReadying = false;
                shotgunReadyTimer = 0f;
                shotgunRecoveryTimer = 0f;
                if (mover != null) mover.CancelRecovery();
            }
        }
        else if (isFiring || isReadying)
        {
            CancelAttack();
        }
    }

    // オブジェクト有効化時に状態をクリーンな待機姿勢へ戻す
    void OnEnable()
    {
        CancelAttack();
    }

    // 毎フレームの入力検知、ガトリング／ショットガン＆ビームソード分岐、エイム制御
    void Update()
    {
        if (PauseManager.IsPaused || GearManager.IsQuickSwapOpen) return;
        if (playerInput == null) return;

        // 被弾ノックバック中は足止め処理を行わず即中断
        if (mover != null && mover.IsKnockedBack)
        {
            if (isFiring || isReadying || isShotgunReadying || activeBeamSword != null) CancelAttack();
            return;
        }

        if (shotgunCooldownTimer > 0f) shotgunCooldownTimer -= Time.deltaTime;
        if (shotgunVisualTimer > 0f) shotgunVisualTimer -= Time.deltaTime;
        if (shotgunRecoveryTimer > 0f) shotgunRecoveryTimer -= Time.deltaTime;
        if (shotgunHoldTimer > 0f) shotgunHoldTimer -= Time.deltaTime;

        bool isShotgunMode = (gearManager != null && gearManager.IsSubFighter);

        // サブギアがバランスでなくなったら即座にホバー強制解除
        if (isAirHovering && !IsSubBalance())
        {
            EndAirHover();
        }

        // 空中ホバー制御（ガトリング時のみ）
        if (isAirHovering)
        {
            UpdateAirHoverPhysics();
        }

        if (mover != null && mover.IsDashing) return;

        if (isShotgunMode)
        {
            UpdateShotgunAndSwordMode();
            return;
        }

        UpdateGatlingMode();
    }

    // アニメーション更新後に銃身のエイム角度反映およびビームソードの銃口追従を行う
    void LateUpdate()
    {
        bool isShotgunMode = (gearManager != null && gearManager.IsSubFighter);
        bool shouldKeepAim = isShotgunMode
            ? (isShotgunPoseActive || activeBeamSword != null)
            : (isFiring || isReadying);

        if (shouldKeepAim)
        {
            ApplyAimRotation();
        }

        if (activeBeamSword != null)
        {
            Vector2 origin = firePoint != null ? (Vector2)firePoint.position : (Vector2)transform.position;
            Vector2 dir = GetCalculatedShootDirection();
            Vector2 attackerPos = mover != null ? (Vector2)mover.transform.position : (Vector2)transform.position;
            activeBeamSword.UpdateSwordTransformAndHit(origin, dir, attackerPos);
        }
    }

    // サブファイター時：連打検知による等間隔ショットガン連射／長押しビームソードの統合制御
    private void UpdateShotgunAndSwordMode()
    {
        bool isSubBusy = (playerController != null && playerController.IsSubAttacking);

        if (shotgunTapBufferTimer > 0f) shotgunTapBufferTimer -= Time.deltaTime;

        // ショットガン1発目の前隙構え中
        if (isShotgunReadying)
        {
            if (shotgunReadyDuration > 0f && mover != null && mover.IsGrounded)
            {
                mover.SetVelocityX(0f);
            }

            shotgunReadyTimer -= Time.deltaTime;
            if (shotgunReadyTimer <= 0f)
            {
                isShotgunReadying = false;
                FireShotgunBlast();
            }
            HandleAiming(allowReverseTurn: false);
            return;
        }

        // ショットガン連打終了時の後隙硬直中
        if (shotgunRecoveryTimer > 0f)
        {
            if (mover != null && mover.IsGrounded) mover.SetVelocityX(0f);
            HandleAiming(allowReverseTurn: false);
            return;
        }

        // 1. 長押し判定：ボタンを押し続けて閾値を超えたらビームソード展開
        if (playerInput.AttackHeld && !isSubBusy)
        {
            beamSwordHoldTimer += Time.deltaTime;
            if (beamSwordHoldTimer >= beamSwordHoldThreshold)
            {
                shotgunTapBufferTimer = 0f;
                isShotgunSequenceActive = false;
                StartBeamSword();
            }
        }
        else
        {
            beamSwordHoldTimer = 0f;
            if (activeBeamSword != null)
            {
                StopBeamSword(immediate: false);
            }
        }

        // 2. 連打検知：ボタンが押されたら連打バッファを更新
        if (playerInput.AttackPressed && !isSubBusy && activeBeamSword == null)
        {
            shotgunTapBufferTimer = shotgunTapBufferWindow;
        }

        // 3. 連射実行：連打が継続しておりクールダウン完了していれば等間隔で発射
        if (shotgunTapBufferTimer > 0f && shotgunCooldownTimer <= 0f && activeBeamSword == null && !isSubBusy)
        {
            TriggerShotgun();
        }

        // 4. 連打終了判定：入力が途切れて一定時間経ったら後隙を適用して背負う
        if (isShotgunSequenceActive && shotgunTapBufferTimer <= 0f && shotgunCooldownTimer <= 0f && activeBeamSword == null)
        {
            isShotgunSequenceActive = false;
            if (shotgunRecoveryDuration > 0f)
            {
                shotgunRecoveryTimer = shotgunRecoveryDuration;
                if (mover != null && mover.IsGrounded) mover.ApplyRecovery(shotgunRecoveryDuration);
            }
        }

        // 構え維持と上下エイム
        bool keepPose = isShotgunReadying || shotgunRecoveryTimer > 0f || shotgunHoldTimer > 0f || activeBeamSword != null || isShotgunSequenceActive;
        if (keepPose && isShotgunPoseActive)
        {
            HandleAiming(allowReverseTurn: false);
        }
        else
        {
            if (isShotgunPoseActive && !keepPose)
            {
                isShotgunPoseActive = false;
                PlayArmorAnim("Armor_Idle");
            }

            if (playerInput.AttackHeld)
            {
                HandleAiming(allowReverseTurn: false);
            }
            else
            {
                float currentAimSpeed = (gearManager != null && gearManager.IsSubFighter) ? fighterAimSpeed : aimSpeed;
                currentAimAngle = Mathf.MoveTowards(currentAimAngle, 0f, currentAimSpeed * Time.deltaTime);
                ApplyAimRotation();
            }
        }
    }

    // ショットガン発射トリガー（1発目のみ前隙を挟み、連打中は前隙なしで即発射）
    private void TriggerShotgun()
    {
        if (!isShotgunSequenceActive && shotgunReadyDuration > 0f)
        {
            isShotgunReadying = true;
            shotgunReadyTimer = shotgunReadyDuration;
            isShotgunSequenceActive = true;

            if (!isShotgunPoseActive)
            {
                isShotgunPoseActive = true;
                string readyState = (gunAnim != null && HasParameter(gunAnim, "Armor_Ready")) ? "Armor_Ready" : shotgunAnimName;
                PlayArmorAnim(readyState, "Armor_Shoot");
            }
            if (mover != null && mover.IsGrounded) mover.ApplyRecovery(shotgunReadyDuration);
        }
        else
        {
            isShotgunSequenceActive = true;
            FireShotgunBlast();
        }
    }

    // 長押しによるビームソード展開開始
    private void StartBeamSword()
    {
        if (activeBeamSword != null) return;

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.BeamSwordStart);

        if (!isShotgunPoseActive)
        {
            isShotgunPoseActive = true;
            PlayArmorAnim(shotgunAnimName, "Armor_Shoot");
        }

        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        GameObject swordObj = new GameObject("ArmorBeamSword");
        activeBeamSword = swordObj.AddComponent<ArmorBeamSword>();
        activeBeamSword.Activate(
            beamSwordRange,
            beamSwordWidth,
            beamSwordDamage,
            beamSwordHitInterval,
            beamSwordHitStop,
            beamSwordExtendDuration,
            beamSwordRetractDuration,
            beamSwordColor,
            shotgunAdditiveMaterial,
            groundLayer,
            beamSwordPierceWall
        );
    }

    // ビームソード収納（徐々に縮むモードへ移行し、銃側は参照を解除）
    private void StopBeamSword(bool immediate)
    {
        if (activeBeamSword == null) return;

        if (immediate)
        {
            activeBeamSword.ForceStopImmediate();
        }
        else
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.BeamSwordEnd);
            activeBeamSword.StartRetract();
        }
        activeBeamSword = null;
    }

    // 銃口エネルギー爆発ブラストの発射実行（連射中は後隙による足止めを行わない）
    private void FireShotgunBlast()
    {
        shotgunCooldownTimer = shotgunFireInterval;
        shotgunVisualTimer = shotgunVisualDuration;
        shotgunHoldTimer = shotgunPoseHoldDuration;

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ShotgunBlast);

        if (!isShotgunPoseActive)
        {
            isShotgunPoseActive = true;
            PlayArmorAnim(shotgunAnimName, "Armor_Shoot");
        }

        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 shootDir = GetCalculatedShootDirection();
        Vector2 attackerPos = mover != null ? (Vector2)mover.transform.position : (Vector2)transform.position;

        GameObject blastObj = new GameObject("ArmorShotgunBlast");
        var blast = blastObj.AddComponent<ArmorShotgunBlast>();
        blast.Fire(
            spawnPos,
            shootDir,
            attackerPos,
            shotgunRange,
            shotgunWidth,
            shotgunDamage,
            shotgunHitStop,
            shotgunVisualDuration,
            shotgunBlastColor,
            shotgunAdditiveMaterial,
            groundLayer,
            shotgunPierceWall
        );

        // 銃モデルの反動（ローカル後方へ一瞬引く）
        if (gunAnim != null && shotgunRecoilDistance > 0f)
        {
            gunAnim.transform.DOKill(complete: true);
            gunAnim.transform.localPosition = defaultGunModelLocalPos;
            gunAnim.transform.DOPunchPosition(new Vector3(-shotgunRecoilDistance, 0f, 0f), 0.1f, vibrato: 1).SetLink(gameObject);
        }
    }

    // 通常のガトリング連射制御
    private void UpdateGatlingMode()
    {
        if (isFiring || isReadying)
        {
            if (mover != null && mover.IsGrounded)
            {
                mover.SetVelocityX(0f);
            }
        }

        if (recoveryTimer > 0f)
        {
            recoveryTimer -= Time.deltaTime;
            if (recoveryTimer <= 0f)
            {
                PlayArmorAnim("Armor_Idle");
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

        bool isSubBusy = (playerController != null && playerController.IsSubAttacking);
        bool isWantsToShoot = (playerInput.AttackHeld || inputBufferTimer > 0f) && recoveryTimer <= 0f;

        if (isWantsToShoot)
        {
            if (!isFiring && !isReadying)
            {
                if (!isSubBusy) StartReadying();
            }
            else if (isFiring)
            {
                fireTimer -= Time.deltaTime;
                if (fireTimer <= 0f)
                {
                    Shoot();
                    fireTimer = fireRate;
                }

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

        if (isReadying)
        {
            readyTimer -= Time.deltaTime;
            if (readyTimer <= 0f)
            {
                isReadying = false;
                isFiring = true;
                continuousFireDuration = 0f;
                missileTimer = 0f;
                PlayArmorAnim("Armor_Shoot");
                fireTimer = 0f;
            }
        }

        if (isFiring || isReadying)
        {
            HandleAiming(allowReverseTurn: true);
        }
        else
        {
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, 0f, aimSpeed * Time.deltaTime);
            ApplyAimRotation();
        }
    }

    // 空中ホバー物理の更新
    private void UpdateAirHoverPhysics()
    {
        airHoverTimer -= Time.deltaTime;

        if (mover != null)
        {
            var rb = mover.GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;

            if (airHoverTimer > 0f)
            {
                currentAirFallSpeed = 0f;
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            }
            else
            {
                currentAirFallSpeed = Mathf.MoveTowards(currentAirFallSpeed, -airMaxFallSpeed, airFallAcceleration * Time.deltaTime);
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, currentAirFallSpeed);
            }

            if (mover.IsGrounded)
            {
                EndAirHover();
            }
        }
    }

    // アーマー×アーマー同名特化時の追尾ミサイル自動射出ロジック
    private void HandleArmorSynergyMissiles()
    {
        if (gearManager == null || !gearManager.IsSynergy(GearType.Armor, GearType.Armor)) return;
        if (homingMissilePrefab == null) return;

        continuousFireDuration += Time.deltaTime;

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
        Vector2 launchDir = new Vector2(dir * 0.6f, 1.0f).normalized;
        Transform target = FindNearestFrontEnemy(dir);

        GameObject missileObj = Instantiate(homingMissilePrefab, spawnPos, Quaternion.identity);
        var missile = missileObj.GetComponent<HomingMissile>();
        if (missile != null)
        {
            missile.Launch(launchDir, target);
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.HomingMissile);
    }

    // 前方にいる最も近い敵を探索する
    private Transform FindNearestFrontEnemy(float facingDir)
    {
        Transform nearest = null;
        float minDistance = float.MaxValue;
        Vector3 myPos = transform.position;

        var enemies = FindObjectsByType<EnemyBase>();
        foreach (var e in enemies)
        {
            if (e.CurrentHp <= 0) continue;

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
        if (gunAnim != null && gunAnim.gameObject.activeInHierarchy && HasParameter(gunAnim, tackleAnimName))
        {
            gunAnim.Play(tackleAnimName, 0, 0f);
        }
    }

    // Animatorアクティブ確認とフォールバック付きの安全再生
    private void PlayArmorAnim(string stateName, string fallbackState = null)
    {
        if (gunAnim == null || !gunAnim.gameObject.activeInHierarchy) return;

        if (HasParameter(gunAnim, stateName))
        {
            gunAnim.Play(stateName, 0, 0f);
        }
        else if (!string.IsNullOrEmpty(fallbackState) && HasParameter(gunAnim, fallbackState))
        {
            gunAnim.Play(fallbackState, 0, 0f);
        }
    }

    // アニメーターに指定ステートが存在するか安全確認する
    private bool HasParameter(Animator animator, string stateName)
    {
        return animator.HasState(0, Animator.StringToHash(stateName));
    }

    // 前隙タメを開始し足を止める
    private void StartReadying()
    {
        isReadying = true;
        readyTimer = readyDuration;

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.GatlingReady);

        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(-mover.WallDirection, 1f, 1f);
        }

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
            if (mover != null && mover.IsGrounded)
            {
                mover.ApplyRecovery(999f);
            }
        }

        PlayArmorAnim("Armor_Ready");
    }

    // 実体弾を前方に撃ち出す
    private void Shoot()
    {
        if (bulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 shootDir = GetCalculatedShootDirection();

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

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.GatlingShot);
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

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.GatlingEnd);

        recoveryTimer = postFireRecovery;
        if (mover != null) mover.ApplyRecovery(postFireRecovery);

        PlayArmorAnim("Armor_Recover");
    }

    // エイム角度制御（W/Sエイム優先、サブファイター時は高速エイム適用）
    private void HandleAiming(bool allowReverseTurn)
    {
        float vInput = playerInput.VerticalInput;
        float hInput = playerInput.MoveInput;
        float currentFacing = mover != null ? mover.FacingDirection : 1f;
        bool isWallSliding = mover != null && mover.IsWallSliding;
        float currentAimSpeed = (gearManager != null && gearManager.IsSubFighter) ? fighterAimSpeed : aimSpeed;

        if (allowReverseTurn && !isWallSliding && hInput != 0 && Mathf.Sign(hInput) != currentFacing)
        {
            float newDir = Mathf.Sign(hInput);
            if (mover != null)
            {
                mover.transform.localScale = new Vector3(newDir, 1f, 1f);
            }
            ApplyAimRotation();
            return;
        }

        if (vInput > 0.1f)
        {
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, maxUpAngle, currentAimSpeed * Time.deltaTime);
            ApplyAimRotation();
            return;
        }
        else if (vInput < -0.1f)
        {
            float targetDown = isAirHovering ? airMaxDownAngle : maxDownAngle;
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, -targetDown, currentAimSpeed * Time.deltaTime);
            ApplyAimRotation();
            return;
        }

        if (!isWallSliding && hInput != 0 && Mathf.Sign(hInput) == currentFacing)
        {
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, 0f, currentAimSpeed * Time.deltaTime);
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
        isShotgunSequenceActive = false;
        isShotgunReadying = false;
        isShotgunPoseActive = false;
        beamSwordHoldTimer = 0f;
        shotgunReadyTimer = 0f;
        shotgunRecoveryTimer = 0f;
        shotgunVisualTimer = 0f;
        shotgunHoldTimer = 0f;
        shotgunTapBufferTimer = 0f;
        inputBufferTimer = 0f;
        recoveryTimer = 0f;
        continuousFireDuration = 0f;
        missileTimer = 0f;
        currentAimAngle = 0f;
        transform.localRotation = Quaternion.identity;

        StopBeamSword(immediate: true);

        if (gunAnim != null)
        {
            gunAnim.transform.DOKill(complete: true);
            gunAnim.transform.localPosition = defaultGunModelLocalPos;
            PlayArmorAnim("Armor_Idle");
        }

        if (mover != null) mover.CancelRecovery();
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