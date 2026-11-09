using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのメイン武器「実体弾マシンガン」およびタックル連携を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 実体弾マシンガンの長押し掃射・連射制御
/// 2. 射撃中の固定砲台化（足止め）と、W/Sキーによる上下滑らかエイム
/// 3. 前隙構え(Ready) ➔ 反動連射(Shoot) ➔ 撃ち終わり後隙(Recover)のシーケンス管理
/// 4. ギアチェンジ(L2)による後隙の即時強制キャンセル
/// 5. ダッシュ中・タックル中の射撃誤爆防止と、将来のダッシュ攻撃モーション再生枠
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

    [Header("ダッシュ攻撃専用モーション設定")]
    [Tooltip("後で作成するシールドタックル用のアニメーション名")]
    [SerializeField] private string tackleAnimName = "Armor_Tackle";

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

    // 各種コンポーネントの参照取得とギアチェンジイベントの登録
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

    // オブジェクト有効化時に状態をクリーンな待機姿勢へ戻す
    void OnEnable()
    {
        CancelAttack();
    }

    // 毎フレームの入力検知、エイム計算、射撃ループの実行
    void Update()
    {
        if (playerInput == null) return;

        // ダッシュ中およびタックル中はマシンガンの入力を遮断して誤爆を防ぐ
        if (mover != null && mover.IsDashing) return;

        // 撃ち終わり後隙タイマーの処理
        if (recoveryTimer > 0f)
        {
            recoveryTimer -= Time.deltaTime;
            if (recoveryTimer <= 0f)
            {
                if (gunAnim != null) gunAnim.Play("Armor_Idle", 0, 0f);
            }
        }

        // 後隙中でなければ攻撃ボタン入力をバッファにチャージ
        if (recoveryTimer <= 0f && playerInput.AttackPressed)
        {
            inputBufferTimer = tapBufferTime;
        }

        if (inputBufferTimer > 0f)
        {
            inputBufferTimer -= Time.deltaTime;
        }

        // 長押し中または連打バッファが残っていれば射撃継続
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

        // 射撃中は上下エイム、非射撃時はゆっくり水平へ戻す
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

    // ダッシュ攻撃時に呼び出され専用タックルモーションを再生する（後で作った時に自動再生）
    public void PlayTackleAnimation()
    {
        CancelAttack();
        if (gunAnim != null && HasParameter(gunAnim, tackleAnimName))
        {
            gunAnim.Play(tackleAnimName, 0, 0f);
        }
    }

    // アニメーターに指定ステートが存在するか安全確認するヘルパー関数
    private bool HasParameter(Animator animator, string stateName)
    {
        return animator.HasState(0, Animator.StringToHash(stateName));
    }

    // 前隙タメを開始し足を止めて固定砲台化する
    private void StartReadying()
    {
        isReadying = true;
        readyTimer = readyDuration;

        if (mover != null) mover.ApplyRecovery(999f);
        if (gunAnim != null) gunAnim.Play("Armor_Ready", 0, 0f);
    }

    // 実体弾を生成して向いている方向へ発射する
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

    // プレイヤーの向きとエイム角度から弾の進行方向ベクトルを正確に算出する
    private Vector2 GetCalculatedShootDirection()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;
        float rad = currentAimAngle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * dir, Mathf.Sin(rad)).normalized;
    }

    // 射撃を停止し後隙時間をセットして銃を下ろすモーションへ移行する
    private void StopShooting()
    {
        isReadying = false;
        isFiring = false;
        inputBufferTimer = 0f;

        recoveryTimer = postFireRecovery;
        if (mover != null) mover.ApplyRecovery(postFireRecovery);

        if (gunAnim != null) gunAnim.Play("Armor_Recover", 0, 0f);
    }

    // W/Sキーの入力に応じて照準角度を滑らかに回転させる
    private void HandleAiming()
    {
        float targetAngle = 0f;
        float vInput = playerInput.VerticalInput;

        if (vInput > 0.1f) targetAngle = maxUpAngle;
        else if (vInput < -0.1f) targetAngle = -maxDownAngle;

        currentAimAngle = Mathf.MoveTowards(currentAimAngle, targetAngle, aimSpeed * Time.deltaTime);
        ApplyAimRotation();
    }

    // 計算したエイム角度をTransformの回転に反映する
    private void ApplyAimRotation()
    {
        transform.localRotation = Quaternion.Euler(0f, 0f, currentAimAngle);
    }

    // ギアチェンジ時や被弾時に射撃を即座に中断して待機姿勢へ戻す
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