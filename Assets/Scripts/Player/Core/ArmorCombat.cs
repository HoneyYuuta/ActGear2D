using UnityEngine;

/// <summary>
/// アーマーギアのガトリング砲撃
/// （前隙構え・連打バッファ・長押し連射・撃ち終わり後隙アニメ・上下滑らかエイム・キャンセル対応完全版）
/// </summary>
public class ArmorCombat : MonoBehaviour
{
    [Header("パーツ参照")]
    [SerializeField] private Animator gunAnim;           // 子オブジェクト（Gun_Model）のAnimator
    [SerializeField] private GameObject bulletPrefab;    // 弾プレハブ
    [SerializeField] private Transform firePoint;        // 銃口

    [Header("発射パラメータ")]
    [SerializeField] private float readyDuration = 0.12f;       // 前隙タメ（秒）
    [SerializeField] private float fireRate = 0.1f;             // 連射間隔（秒）
    [SerializeField] private float tapBufferTime = 0.25f;       // 連打猶予（秒）
    [SerializeField] private float postFireRecovery = 0.6f;     // 長めの撃ち終わり後隙（秒）

    [Header("上下エイム設定")]
    [SerializeField] private float aimSpeed = 120f;         // 角度が変わるスピード
    [SerializeField] private float maxUpAngle = 60f;        // 上向き最大角
    [SerializeField] private float maxDownAngle = 45f;      // 下向き最大角

    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private float fireTimer = 0f;
    private float readyTimer = 0f;
    private float inputBufferTimer = 0f;
    private float recoveryTimer = 0f; // 後隙タイマー
    private bool isReadying = false;
    private bool isFiring = false;
    private float currentAimAngle = 0f;

    void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();

        if (gunAnim == null) gunAnim = GetComponentInChildren<Animator>();

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void OnEnable()
    {
        CancelAttack();
    }

    void Update()
    {
        if (playerInput == null) return;

        // 後隙タイマーの処理
        if (recoveryTimer > 0f)
        {
            recoveryTimer -= Time.deltaTime;
            // 後隙が完全に終わったら通常待機（Armor_Idle）へ戻す
            if (recoveryTimer <= 0f)
            {
                if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
            }
        }

        // 後隙が解けている時だけ新しい入力を受け付ける
        if (recoveryTimer <= 0f)
        {
            if (playerInput.AttackPressed)
            {
                inputBufferTimer = tapBufferTime;
            }
        }

        if (inputBufferTimer > 0f)
        {
            inputBufferTimer -= Time.deltaTime;
        }

        bool isWantsToShoot = (playerInput.AttackHeld || inputBufferTimer > 0f) && recoveryTimer <= 0f;

        // 1. 射撃シーケンス
        if (isWantsToShoot)
        {
            // 撃ち始め：斜め下から前に構える（Armor_Ready）
            if (!isFiring && !isReadying)
            {
                StartReadying();
            }
            // 連射中：等間隔で弾を発射！
            else if (isFiring)
            {
                fireTimer -= Time.deltaTime;
                if (fireTimer <= 0f)
                {
                    Shoot();
                    fireTimer = fireRate;
                }
            }
        }
        else
        {
            // 連打が途切れた、またはボタンを離したら射撃停止！
            if (isFiring || isReadying)
            {
                StopShooting();
            }
        }

        // 前隙構え
        if (isReadying)
        {
            readyTimer -= Time.deltaTime;
            if (readyTimer <= 0f)
            {
                isReadying = false;
                isFiring = true;
                if (gunAnim != null) gunAnim.Play("Armor_Shoot", 0, 0f);
                fireTimer = 0f; // 即座に1発目発射！
            }
        }

        // 2. 上下エイム
        if (isFiring || isReadying)
        {
            HandleAiming();
        }
        else
        {
            currentAimAngle = Mathf.MoveTowards(currentAimAngle, 0f, aimSpeed * Time.deltaTime);
            ApplyAimRotation();
        }
    }

    private void StartReadying()
    {
        isReadying = true;
        readyTimer = readyDuration;

        if (mover != null) mover.ApplyRecovery(999f); // 足を止めて固定砲台化！
        if (gunAnim != null) gunAnim.Play("Armor_Ready", 0, 0f);
    }

    private void Shoot()
    {
        if (bulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 shootDir = GetCalculatedShootDirection();

        GameObject bulletObj = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);
        var bullet = bulletObj.GetComponent<ArmorBullet>();
        if (bullet != null)
        {
            bullet.Launch(shootDir);
        }
    }

    private Vector2 GetCalculatedShootDirection()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;
        float rad = currentAimAngle * Mathf.Deg2Rad;

        // 右向きなら右前、左向きなら左前へ確実に発射！
        return new Vector2(Mathf.Cos(rad) * dir, Mathf.Sin(rad)).normalized;
    }

    private void StopShooting()
    {
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;

        // 後隙をセットして足を止める
        recoveryTimer = postFireRecovery;
        if (mover != null) mover.ApplyRecovery(postFireRecovery);

        // 撃ち終わり後隙モーション（Armor_Recover）を再生！
        if (gunAnim != null) gunAnim.Play("Armor_Recover", 0, 0f);
    }

    private void HandleAiming()
    {
        float targetAngle = 0f;
        float vInput = playerInput.VerticalInput;

        if (vInput > 0.1f) targetAngle = maxUpAngle;
        else if (vInput < -0.1f) targetAngle = -maxDownAngle;

        currentAimAngle = Mathf.MoveTowards(currentAimAngle, targetAngle, aimSpeed * Time.deltaTime);
        ApplyAimRotation();
    }

    private void ApplyAimRotation()
    {
        transform.localRotation = Quaternion.Euler(0f, 0f, currentAimAngle);
    }

    /// <summary>
    /// ギアチェンジ時に呼ばれ、後隙を一瞬でキャンセル！
    /// </summary>
    public void CancelAttack()
    {
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;
        recoveryTimer = 0f;
        currentAimAngle = 0f;
        transform.localRotation = Quaternion.identity;

        if (mover != null) mover.CancelRecovery();
        if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
    }
}