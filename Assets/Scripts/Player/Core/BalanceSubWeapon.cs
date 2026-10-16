using UnityEngine;
using DG.Tweening;

/// <summary>
/// バランスギアのサブ武器：水鉄砲チャージバスター
/// （長押しチャージ・Lv3サブアーマー限定解放・発光演出完全対応版）
/// </summary>
public class BalanceSubWeapon : MonoBehaviour
{
    [Header("弾の設定")]
    [SerializeField] private GameObject chargeBulletPrefab; // ChargeBulletを付けたプレハブ
    [SerializeField] private Transform firePoint;

    [Header("チャージ時間設定")]
    [SerializeField] private float semiChargeTime = 0.4f;    // Lv1（緑）までの時間
    [SerializeField] private float fullChargeTime = 0.9f;    // Lv2（青）までの時間
    [SerializeField] private float strongChargeTime = 1.5f;  // ★Lv3（赤・つよつよ）までの時間

    private IPlayerInput playerInput;
    private PlayerMover mover;
    private GearManager gearManager;
    private SpriteRenderer gunSr;
    private Color originalGunColor;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0; // 0, 1, 2, 3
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

        // ★サブ武器ボタン（R1 / 右クリック）が押されている間チャージ！
        if (playerInput.SubAttackHeld)
        {
            isCharging = true;
            chargeTimer += Time.deltaTime;
            UpdateChargeLevel();
        }
        else
        {
            // ボタンを離した瞬間に発射！
            if (isCharging)
            {
                FireBuster();
                ResetCharge();
            }
        }
    }

    /// <summary>
    /// チャージ段階の更新 ＆ 発光演出
    /// </summary>
    private void UpdateChargeLevel()
    {
        // ★サブギアがアーマーなら、Lv3（つよつよチャージ）の封印が解ける！
        bool canUseStrongCharge = (gearManager != null && gearManager.CurrentSubGear != null && gearManager.CurrentSubGear.gearType == GearType.Armor);

        int prevLevel = currentChargeLevel;

        if (canUseStrongCharge && chargeTimer >= strongChargeTime)
        {
            currentChargeLevel = 3; // ★Lv3：つよつよチャージ（赤）！
        }
        else if (chargeTimer >= fullChargeTime)
        {
            currentChargeLevel = 2; // Lv2：フルチャージ（青）
        }
        else if (chargeTimer >= semiChargeTime)
        {
            currentChargeLevel = 1; // Lv1：セミチャージ（緑）
        }
        else
        {
            currentChargeLevel = 0;
        }

        // チャージ段階が上がった瞬間に、銃がピクッと弾む！
        if (currentChargeLevel > prevLevel)
        {
            transform.DOKill(complete: true);
            transform.DOPunchScale(Vector3.one * 0.2f, 0.12f, vibrato: 1);
        }

        // チャージ中のパルス発光演出（武器が激しく光る！）
        UpdateGlowColor();
    }

    private void UpdateGlowColor()
    {
        if (gunSr == null) return;

        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f), // シアン/青
            3 => Color.red,                  // ★危険色：赤！
            _ => originalGunColor
        };

        // ピカピカ点滅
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

    private void FireBuster()
    {
        if (chargeBulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        float dir = mover != null ? mover.FacingDirection : 1f;

        GameObject bulletObj = Instantiate(chargeBulletPrefab, spawnPos, Quaternion.identity);
        var bullet = bulletObj.GetComponent<ChargeBullet>();
        if (bullet != null)
        {
            bullet.Launch(new Vector2(dir, 0f), currentChargeLevel);
        }

        // チャージレベルが高いほど大きな発射反動！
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