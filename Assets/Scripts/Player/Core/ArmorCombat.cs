using UnityEngine;

/// <summary>
/// アーマーギアのガトリング砲撃
/// （長めの撃ち終わり後隙 ＆ ギア切り替えキャンセル完全対応版）
/// </summary>
public class ArmorCombat : MonoBehaviour
{
    [Header("パーツ参照")]
    [SerializeField] private Animator gunAnim;
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform firePoint;

    [Header("発射パラメータ")]
    [SerializeField] private float readyDuration = 0.12f;       // 前に構える前隙タメ（秒）
    [SerializeField] private float fireRate = 0.1f;             // 連射間隔（秒）
    [SerializeField] private float tapBufferTime = 0.25f;       // 連打猶予時間（秒）
    [SerializeField] private float postFireRecovery = 0.6f;     // ★長めの撃ち終わり後隙（秒）

    [Header("上下エイム設定")]
    [SerializeField] private float aimSpeed = 120f;
    [SerializeField] private float maxUpAngle = 60f;
    [SerializeField] private float maxDownAngle = 45f;

    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private float fireTimer = 0f;
    private float readyTimer = 0f;
    private float inputBufferTimer = 0f;
    private float recoveryTimer = 0f; // ★撃ち終わりクールダウン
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

        // 後隙クールダウン減算
        if (recoveryTimer > 0f)
        {
            recoveryTimer -= Time.deltaTime;
        }

        // 後隙中は新しい射撃を開始できない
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
            if (!isFiring && !isReadying)
            {
                StartReadying();
            }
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
                fireTimer = 0f;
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

        if (mover != null) mover.ApplyRecovery(999f); // 撃っている間は完全足止め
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
        return new Vector2(Mathf.Cos(rad) * dir, Mathf.Sin(rad)).normalized;
    }

    private void StopShooting()
    {
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;

        // ★長めの撃ち終わり後隙（0.6秒）を適用して足を止める！
        recoveryTimer = postFireRecovery;
        if (mover != null) mover.ApplyRecovery(postFireRecovery);

        if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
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
    /// ★ギアチェンジ時に呼ばれ、長い後隙を一瞬で踏み倒す！
    /// </summary>
    public void CancelAttack()
    {
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;
        recoveryTimer = 0f; // ★クールダウンを即解除！
        currentAimAngle = 0f;
        transform.localRotation = Quaternion.identity;

        if (mover != null) mover.CancelRecovery(); // ★足止めも即解除！
        if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
    }
}