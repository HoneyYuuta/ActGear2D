using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（R1ボタン / 右クリック）の換装ウェポンシステムを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 短押し（Lv0）：大口径ロケットランチャーを発射（着弾爆発）
/// 2. セミチャージ（Lv1・緑）：足元にグレネードを投擲 ➔ 敵の実弾を完全遮断する「火柱」を展開！
/// 3. フルチャージ（Lv2・青）：至近距離で敵を粉砕する「撃発式パイルバンカー」！
/// 4. つよつよチャージ（Lv3・赤 / サブアーマー限定）：画面端まで焼き尽くす「大口径ギガ粒子ビーム」！
/// =========================================================================================
/// </summary>
public class ArmorSubWeapon : MonoBehaviour
{
    [Header("兵装プレハブ")]
    [Tooltip("短押しロケラン弾のプレハブ")]
    [SerializeField] private GameObject rocketPrefab;
    [Tooltip("セミチャージで足元に立つ火柱のプレハブ")]
    [SerializeField] private GameObject firePillarPrefab;
    [Tooltip("フルチャージ用パイルバンカーの爆発プレハブ")]
    [SerializeField] private GameObject pileExplosionPrefab;
    [Tooltip("弾やロケランが出る位置")]
    [SerializeField] private Transform firePoint;

    [Header("チャージ時間設定（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("後隙設定")]
    [Tooltip("サブ兵器を撃った後の後隙拘束時間（秒）")]
    [SerializeField] private float subActionDuration = 0.35f;

    private IPlayerInput playerInput;
    private PlayerMover mover;
    private GearManager gearManager;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;
    private float recoveryTimer = 0f;

    void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        mover = GetComponentInParent<PlayerMover>();
        gearManager = GetComponentInParent<GearManager>();

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelSubAttack();
        }
    }

    void OnDisable()
    {
        ResetCharge();
    }

    void Update()
    {
        if (recoveryTimer > 0f) recoveryTimer -= Time.deltaTime;

        if (playerInput == null || recoveryTimer > 0f) return;

        // ★サブ武器ボタン（R1 / 右クリック）の入力検知
        if (playerInput.SubAttackHeld)
        {
            isCharging = true;
            chargeTimer += Time.deltaTime;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                ExecuteSubWeapon();
                ResetCharge();
            }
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

        // レベルアップ時に小さくパルス
        if (currentChargeLevel > prevLevel)
        {
            transform.DOKill(complete: true);
            transform.DOPunchScale(Vector3.one * 0.15f, 0.1f, vibrato: 1);
        }
    }

    private void ExecuteSubWeapon()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;

        recoveryTimer = subActionDuration;
        if (mover != null) mover.ApplyRecovery(subActionDuration); // 足を止める

        switch (currentChargeLevel)
        {
            case 0: // ★短押し：大口径ロケットランチャー！
                if (rocketPrefab != null)
                {
                    GameObject rocket = Instantiate(rocketPrefab, spawnPos, Quaternion.identity);
                    var rb = rocket.GetComponent<RocketBullet>();
                    if (rb != null) rb.Launch(new Vector2(dir, 0f));
                }
                break;

            case 1: // ★セミチャージ：足元にグレネード ➔ 弾消し火柱を展開！
                if (firePillarPrefab != null)
                {
                    // プレイヤーの足元前方に火柱をドカンと立てる！
                    Vector3 pillarPos = transform.position + new Vector3(dir * 0.8f, -0.4f, 0f);
                    Instantiate(firePillarPrefab, pillarPos, Quaternion.identity);
                }
                break;

            case 2: // ★フルチャージ：撃発式パイルバンカー！
                if (pileExplosionPrefab != null)
                {
                    Vector3 pilePos = transform.position + new Vector3(dir * 1.0f, 0f, 0f);
                    GameObject exp = Instantiate(pileExplosionPrefab, pilePos, Quaternion.identity);
                    exp.transform.localScale = Vector3.one * 1.8f; // 特大打撃
                }
                break;

            case 3: // ★つよつよチャージ：大口径ギガ粒子ビーム砲！
                if (pileExplosionPrefab != null)
                {
                    // 一旦大爆発を連続発生（後でビーム演出を乗せられます！）
                    Vector3 beamPos = transform.position + new Vector3(dir * 2.0f, 0f, 0f);
                    GameObject exp = Instantiate(pileExplosionPrefab, beamPos, Quaternion.identity);
                    exp.transform.localScale = new Vector3(3.5f * dir, 1.2f, 1f); // 前方に極太に広がる
                }
                break;
        }

        // 発射反動
        if (mover != null)
        {
            mover.transform.DOPunchPosition(Vector3.left * (0.15f * dir), 0.12f, vibrato: 1);
        }
    }

    public void CancelSubAttack()
    {
        recoveryTimer = 0f;
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
    }
}