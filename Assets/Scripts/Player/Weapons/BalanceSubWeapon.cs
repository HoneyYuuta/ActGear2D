using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランスギアのサブ武器「水鉄砲チャージバスター」クラス。
/// SubWeaponBaseを継承し、画面内最大3発制限・壁ずり反転・バスター射出演出のみに特化。
/// =========================================================================================
/// </summary>
public class BalanceSubWeapon : SubWeaponBase
{
    [Header("弾の設定")]
    [SerializeField] private GameObject chargeBulletPrefab;
    [SerializeField] private Transform firePoint;

    [Header("画面内弾数制限")]
    [SerializeField] private int maxBulletsOnScreen = 3;

    private readonly List<GameObject> activeBullets = new List<GameObject>();
    private SpriteRenderer gunSr;
    private Color originalGunColor;

    // 水鉄砲スプライトの取得と初期色記憶
    protected override void OnInit()
    {
        gunSr = GetComponent<SpriteRenderer>();
        if (gunSr != null) originalGunColor = gunSr.color;
    }

    // チャージ段階に応じた銃身の発光点滅演出
    protected override void OnUpdateGlowColor()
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

    // 銃身カラーのリセット
    protected override void OnResetCharge()
    {
        if (gunSr != null)
        {
            gunSr.DOKill();
            gunSr.color = originalGunColor;
        }
    }

    // バスター発射（画面内最大3発制限 ＆ 壁ずり反転対応）
    protected override void ExecuteSubWeapon()
    {
        if (chargeBulletPrefab == null) return;

        // 消滅した弾、および盾に跳ね返された弾（IsDeflected）は3発制限カウントから即除外
        activeBullets.RemoveAll(b => b == null || (b.GetComponent<ProjectileBase>()?.IsDeflected ?? false));
        if (activeBullets.Count >= maxBulletsOnScreen) return;

        float dir = mover != null ? (mover.IsWallSliding ? -mover.WallDirection : mover.FacingDirection) : 1f;
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(dir, 1f, 1f);
        }

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;

        GameObject bulletObj = Instantiate(chargeBulletPrefab, spawnPos, Quaternion.identity);
        activeBullets.Add(bulletObj);

        var bullet = bulletObj.GetComponent<ChargeBullet>();
        if (bullet != null)
        {
            bullet.Launch(new Vector2(dir, 0f), currentChargeLevel);
        }

        if (SoundManager.Instance != null)
        {
            SoundType busterSe = currentChargeLevel switch
            {
                1 => SoundType.BusterLv1,
                2 => SoundType.BusterLv2,
                3 => SoundType.BusterLv3,
                _ => SoundType.BusterLv0
            };
            SoundManager.Instance.PlaySE(busterSe);
        }

        float kick = (currentChargeLevel + 1) * 0.06f;
        transform.DOKill(complete: true);
        transform.DOPunchPosition(Vector3.left * (kick * dir), 0.1f, vibrato: 1);
    }
}