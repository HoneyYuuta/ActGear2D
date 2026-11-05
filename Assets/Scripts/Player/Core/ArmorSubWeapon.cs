using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（R1ボタン / 右クリック）の換装ウェポンシステムを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 短押し（Lv0ロケラン）、セミ（Lv1弾消し火柱）、フル（Lv2パイル）、つよつよ（Lv3ビーム）
/// 2. ★サブバランスパッシブ連携：サブがバランスならチャージ時間が20%短縮！
/// 3. L2キャンセル対応
/// =========================================================================================
/// </summary>
public class ArmorSubWeapon : MonoBehaviour
{
    [Header("兵装プレハブ")]
    [SerializeField] private GameObject rocketPrefab;
    [SerializeField] private GameObject firePillarPrefab;
    [SerializeField] private GameObject pileExplosionPrefab;
    [SerializeField] private Transform firePoint;

    [Header("チャージ時間設定（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("後隙設定")]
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

        // サブ武器チャージ処理
        if (playerInput.SubAttackHeld)
        {
            isCharging = true;

            // ★重要：GearManagerからチャージ倍率を取得（サブがバランスなら1.25倍速で溜まる！）
            float chargeMultiplier = (gearManager != null) ? gearManager.ChargeSpeedMultiplier : 1.0f;
            chargeTimer += Time.deltaTime * chargeMultiplier;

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
        if (mover != null) mover.ApplyRecovery(subActionDuration);

        switch (currentChargeLevel)
        {
            case 0: // 短押しロケラン
                if (rocketPrefab != null)
                {
                    GameObject rocket = Instantiate(rocketPrefab, spawnPos, Quaternion.identity);
                    var rb = rocket.GetComponent<RocketBullet>();
                    if (rb != null) rb.Launch(new Vector2(dir, 0f));
                }
                break;

            case 1: // セミ火柱グレネード
                if (firePillarPrefab != null)
                {
                    Vector3 pillarPos = transform.position + new Vector3(dir * 0.8f, -0.4f, 0f);
                    Instantiate(firePillarPrefab, pillarPos, Quaternion.identity);
                }
                break;

            case 2: // フルパイルバンカー
                if (pileExplosionPrefab != null)
                {
                    Vector3 pilePos = transform.position + new Vector3(dir * 1.0f, 0f, 0f);
                    GameObject exp = Instantiate(pileExplosionPrefab, pilePos, Quaternion.identity);
                    exp.transform.localScale = Vector3.one * 1.8f;
                }
                break;

            case 3: // つよつよビーム
                if (pileExplosionPrefab != null)
                {
                    Vector3 beamPos = transform.position + new Vector3(dir * 2.0f, 0f, 0f);
                    GameObject exp = Instantiate(pileExplosionPrefab, beamPos, Quaternion.identity);
                    exp.transform.localScale = new Vector3(3.5f * dir, 1.2f, 1f);
                }
                break;
        }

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