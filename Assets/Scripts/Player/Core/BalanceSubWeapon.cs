using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのサブ武器：水鉄砲チャージバスターを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 長押しによるチャージバスター射撃（短押しLv0、セミLv1、フルLv2、赤つよつよLv3）
/// 2. ★サブバランスパッシブ連携：サブギアがバランスならチャージ時間が20%短縮！
/// 3. サブアーマー時のLv3赤貫通弾の封印解除
/// =========================================================================================
/// </summary>
public class BalanceSubWeapon : MonoBehaviour
{
    [Header("弾の設定")]
    [SerializeField] private GameObject chargeBulletPrefab;
    [SerializeField] private Transform firePoint;

    [Header("チャージ時間設定（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;    // Lv1（緑）
    [SerializeField] private float fullChargeTime = 0.9f;    // Lv2（青）
    [SerializeField] private float strongChargeTime = 1.5f;  // Lv3（赤）

    [Header("画面内弾数制限")]
    [SerializeField] private int maxBulletsOnScreen = 3;
    private readonly System.Collections.Generic.List<GameObject> activeBullets = new System.Collections.Generic.List<GameObject>();

    private IPlayerInput playerInput;
    private PlayerMover mover;
    private GearManager gearManager;
    private SpriteRenderer gunSr;
    private Color originalGunColor;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;

    void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        mover = GetComponentInParent<PlayerMover>();
        gearManager = GetComponentInParent<GearManager>();

        gunSr = GetComponent<SpriteRenderer>();
        if (gunSr != null) originalGunColor = gunSr.color;
    }

    void OnDisable()
    {
        ResetCharge();
    }

    void Update()
    {
        if (playerInput == null) return;

        // サブ武器ボタン（R1 / 右クリック）の入力検知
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
                FireBuster();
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
            transform.DOPunchScale(Vector3.one * 0.2f, 0.12f, vibrato: 1);
        }

        UpdateGlowColor();
    }

    private void UpdateGlowColor()
    {
        if (gunSr == null) return;

        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => originalGunColor
        };

        if (currentChargeLevel > 0)
        {
            float blink = Mathf.PingPong(Time.time * 12f, 1f);
            gunSr.color = Color.Lerp(originalGunColor, targetColor, blink);
        }
        else
        {
            gunSr.color = originalGunColor;
        }
    }

    // バスター発射（画面内最大3発制限 ＆ 壁ずり反転両立版）
    private void FireBuster()
    {
        if (chargeBulletPrefab == null) return;

        // 既に消滅した弾（敵や壁に当たって消えた弾、画面外に消えた弾）をリストから掃除
        activeBullets.RemoveAll(b => b == null);

        // 画面内に3発存在している時は発射できない（ロックマン伝統ルール）
        if (activeBullets.Count >= maxBulletsOnScreen) return;

        // 壁ずり中なら壁と逆（部屋の内側）へ反転
        float dir = mover != null ? (mover.IsWallSliding ? -mover.WallDirection : mover.FacingDirection) : 1f;
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(dir, 1f, 1f);
        }

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;

        GameObject bulletObj = Instantiate(chargeBulletPrefab, spawnPos, Quaternion.identity);
        activeBullets.Add(bulletObj); // 生存弾として登録

        var bullet = bulletObj.GetComponent<ChargeBullet>();
        if (bullet != null)
        {
            bullet.Launch(new Vector2(dir, 0f), currentChargeLevel);
        }

        float kick = (currentChargeLevel + 1) * 0.06f;
        transform.DOKill(complete: true);
        transform.DOPunchPosition(Vector3.left * (kick * dir), 0.1f, vibrato: 1);
    }

    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (gunSr != null)
        {
            gunSr.DOKill();
            gunSr.color = originalGunColor;
        }
    }
}