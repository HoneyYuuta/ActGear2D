using UnityEngine;

/// <summary>
/// アーマーギアのガトリング砲撃
/// （連打バッファ・長押し連射・前隙構え・滑らか上下エイム・キャンセル対応完全版）
/// </summary>
public class ArmorCombat : MonoBehaviour
{
    [Header("パーツ参照")]
    [SerializeField] private Animator gunAnim;           // 子オブジェクト（Gun_Model）のAnimator
    [SerializeField] private GameObject bulletPrefab;    // 弾プレハブ
    [SerializeField] private Transform firePoint;        // 銃口

    [Header("発射パラメータ")]
    [SerializeField] private float readyDuration = 0.12f;   // 前に構える時間（前隙）
    [SerializeField] private float fireRate = 0.1f;         // 連射間隔（0.1秒に1発）
    [SerializeField] private float tapBufferTime = 0.25f;   // ★連打の隙間でキャンセルされない猶予時間！

    [Header("上下エイム設定")]
    [SerializeField] private float aimSpeed = 120f;         // 角度が変わるスピード
    [SerializeField] private float maxUpAngle = 60f;        // 上向き最大角
    [SerializeField] private float maxDownAngle = 45f;      // 下向き最大角

    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;

    private float fireTimer = 0f;
    private float readyTimer = 0f;
    private float inputBufferTimer = 0f; // 連打猶予タイマー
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

        // ボタンが押されたら連打猶予タイマーをチャージ！
        if (playerInput.AttackPressed)
        {
            inputBufferTimer = tapBufferTime;
        }

        // 連打猶予タイマー減算
        if (inputBufferTimer > 0f)
        {
            inputBufferTimer -= Time.deltaTime;
        }

        // 「長押し中」または「連打猶予が残っている」なら射撃入力中とみなす！
        bool isWantsToShoot = playerInput.AttackHeld || (inputBufferTimer > 0f);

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

        // 前に構え中のカウントダウン
        if (isReadying)
        {
            readyTimer -= Time.deltaTime;
            if (readyTimer <= 0f)
            {
                isReadying = false;
                isFiring = true;
                if (gunAnim != null) gunAnim.Play("Armor_Shoot", 0, 0f); // 反動射撃ループへ！
                fireTimer = 0f; // 即座に1発目発射！
            }
        }

        // 2. 射撃・構え中はW/Sキーで上下エイム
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
        if (gunAnim != null) gunAnim.Play("Armor_Ready", 0, 0f); // 前に構えるアニメ再生！
    }

    private void Shoot()
    {
        if (bulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 shootDir = firePoint != null ? (Vector2)firePoint.right : GetAimVector();

        GameObject bulletObj = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);
        var bullet = bulletObj.GetComponent<ArmorBullet>();
        if (bullet != null)
        {
            bullet.Launch(shootDir);
        }
    }

    private void StopShooting()
    {
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;

        if (mover != null) mover.ApplyRecovery(0.2f); // 撃ち終わり後隙
        if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f); // 斜め下待機へ戻す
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
        float dir = mover != null ? mover.FacingDirection : 1f;
        transform.localRotation = Quaternion.Euler(0f, 0f, currentAimAngle * dir);
    }

    private Vector2 GetAimVector()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;
        float rad = currentAimAngle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * dir, Mathf.Sin(rad)).normalized;
    }

    public void CancelAttack()
    {
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;
        currentAimAngle = 0f;
        transform.localRotation = Quaternion.identity;

        if (mover != null) mover.CancelRecovery();
        if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
    }
}