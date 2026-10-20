using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのメイン武器「実体弾マシンガン」を統括するクラス。
/// 
/// 主な担当機能：
/// 1. チャージ処理を完全撤廃し、「ボタン長押し/連打で等間隔に撃ち続ける」純粋な連射銃に特化
/// 2. 連射中は足を止めて固定砲台化し、W/Sキーで滑らかに上下へエイム可能
/// 3. 前隙（Armor_Ready）➔ 反動連射（Armor_Shoot）➔ 撃ち終わり後隙（Armor_Recover）の完全制御
/// 4. ギアチェンジ(L2)による後隙の即時強制キャンセル対応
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
    [Tooltip("弾と弾の発射間隔（秒）。小さいほど連射が早くなります")]
    [SerializeField] private float fireRate = 0.1f;
    [Tooltip("連打の隙間で射撃が途切れないための入力猶予時間（秒）")]
    [SerializeField] private float tapBufferTime = 0.25f;
    [Tooltip("撃ち終わった後の重厚な後隙時間（秒）。L2でキャンセル可能")]
    [SerializeField] private float postFireRecovery = 0.5f;

    [Header("上下エイム設定")]
    [Tooltip("W/Sキーで銃が上下に傾くスピード")]
    [SerializeField] private float aimSpeed = 120f;
    [Tooltip("見上げられる最大角度")]
    [SerializeField] private float maxUpAngle = 60f;
    [Tooltip("見下ろせる最大角度")]
    [SerializeField] private float maxDownAngle = 45f;

    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private float fireTimer = 0f;
    private float readyTimer = 0f;
    private float inputBufferTimer = 0f;
    private float recoveryTimer = 0f;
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

        // 撃ち終わり後隙タイマーの処理
        if (recoveryTimer > 0f)
        {
            recoveryTimer -= Time.deltaTime;
            if (recoveryTimer <= 0f)
            {
                if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
            }
        }

        // 後隙中でなければ、攻撃ボタン入力をバッファにチャージ
        if (recoveryTimer <= 0f && playerInput.AttackPressed)
        {
            inputBufferTimer = tapBufferTime;
        }

        if (inputBufferTimer > 0f)
        {
            inputBufferTimer -= Time.deltaTime;
        }

        // ボタン長押し中、または連打バッファが残っていれば射撃継続
        bool isWantsToShoot = (playerInput.AttackHeld || inputBufferTimer > 0f) && recoveryTimer <= 0f;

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

        // 前隙構えカウントダウン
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

        // 射撃・構え中はW/Sキーでエイム角度を変更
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

        recoveryTimer = postFireRecovery;
        if (mover != null) mover.ApplyRecovery(postFireRecovery);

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