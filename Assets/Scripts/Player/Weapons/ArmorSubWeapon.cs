using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（R1 / 右クリック）の換装重火器システムを統括するクラス。
/// SubWeaponBaseを継承し、ロケラン・ナパーム・対空散弾DOTween・ギガ粒子砲の発射制御に特化。
/// =========================================================================================
/// </summary>
public class ArmorSubWeapon : SubWeaponBase
{
    [Header("砲台（バックパック）DOTween回転設定")]
    [SerializeField] private Transform backpackTransform;
    [SerializeField] private float defaultCannonAngle = -20f;
    [SerializeField] private float aimUpCannonAngle = 70f;
    [SerializeField] private float rotateUpDuration = 0.1f;
    [SerializeField] private float rotateBackDuration = 0.15f;

    [Header("兵装プレハブ")]
    [SerializeField] private GameObject rocketPrefab;
    [SerializeField] private GameObject napalmPrefab;
    [SerializeField] private GameObject flakPrefab;
    [SerializeField] private GameObject beamExplosionPrefab;

    [Header("砲台・銃口の位置")]
    [SerializeField] private Transform cannonFirePoint;

    [Header("後隙設定")]
    [SerializeField] private float subActionDuration = 0.4f;

    private float recoveryTimer = 0f;
    private Sequence flakSequence;

    protected override bool CanCharge => recoveryTimer <= 0f;

    // ギアチェンジイベント登録
    protected override void OnInit()
    {
        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelSubAttack();
        }
    }

    // 有効化時に砲台角度をリセット
    void OnEnable()
    {
        ResetCannonRotation();
        ResetCharge();
    }

    // 後隙タイマーの減算
    protected override void PreUpdate()
    {
        if (recoveryTimer > 0f) recoveryTimer -= Time.deltaTime;
    }

    // チャージ段階に応じた砲台兵器の発射（壁ずり反転対応）
    protected override void ExecuteSubWeapon()
    {
        float dir = mover != null ? (mover.IsWallSliding ? -mover.WallDirection : mover.FacingDirection) : 1f;
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(dir, 1f, 1f);
        }

        Vector3 spawnPos = cannonFirePoint != null ? cannonFirePoint.position : (transform.position + new Vector3(dir * 0.2f, 0.4f, 0f));

        recoveryTimer = subActionDuration;
        if (mover != null) mover.ApplyRecovery(subActionDuration);
        flakSequence?.Kill();

        switch (currentChargeLevel)
        {
            case 0:
                if (rocketPrefab != null)
                {
                    GameObject rocket = Instantiate(rocketPrefab, spawnPos, Quaternion.identity);
                    var rb = rocket.GetComponent<RocketBullet>();
                    if (rb != null) rb.Launch(new Vector2(dir, 0f));
                }
                break;

            case 1:
                if (napalmPrefab != null)
                {
                    GameObject napalm = Instantiate(napalmPrefab, spawnPos, Quaternion.identity);
                    var nb = napalm.GetComponent<NapalmBullet>();
                    if (nb != null)
                    {
                        nb.Launch(new Vector2(dir * 10f, -4f));
                    }
                }
                break;

            case 2:
                ExecuteFlakCannonWithDOTween(dir, spawnPos);
                break;

            case 3:
                if (beamExplosionPrefab != null)
                {
                    Vector3 beamPos = transform.position + new Vector3(dir * 2.2f, 0f, 0f);
                    GameObject exp = Instantiate(beamExplosionPrefab, beamPos, Quaternion.identity);
                    exp.transform.localScale = new Vector3(4.5f * dir, 1.5f, 1f);
                }
                break;
        }

        if (mover != null && !mover.IsWallSliding)
        {
            mover.transform.DOPunchPosition(Vector3.left * (0.15f * dir), 0.12f, vibrato: 1);
        }
    }

    // DOTweenで背中砲台を跳ね上げて対空散弾を撃ち戻す
    private void ExecuteFlakCannonWithDOTween(float dir, Vector3 spawnPos)
    {
        if (backpackTransform != null)
        {
            backpackTransform.DOKill();

            flakSequence = DOTween.Sequence();
            flakSequence.Append(backpackTransform.DOLocalRotate(new Vector3(0f, 0f, aimUpCannonAngle), rotateUpDuration).SetEase(Ease.OutQuad))
                        .AppendCallback(() => ShootFlakSpread(dir, cannonFirePoint != null ? cannonFirePoint.position : spawnPos))
                        .AppendInterval(0.06f)
                        .Append(backpackTransform.DOLocalRotate(new Vector3(0f, 0f, defaultCannonAngle), rotateBackDuration).SetEase(Ease.OutQuad));
        }
        else
        {
            ShootFlakSpread(dir, spawnPos);
        }
    }

    // 頭上へ扇状に対空散弾を3発射出
    private void ShootFlakSpread(float dir, Vector3 spawnPos)
    {
        if (flakPrefab == null) return;

        float[] angles = new float[] { 60f, 90f, 120f };
        foreach (float ang in angles)
        {
            float rad = ang * Mathf.Deg2Rad;
            Vector2 flakDir = new Vector2(Mathf.Cos(rad) * dir, Mathf.Sin(rad));

            GameObject flak = Instantiate(flakPrefab, spawnPos, Quaternion.identity);
            var fb = flak.GetComponent<FlakBullet>();
            if (fb != null) fb.Launch(flakDir);
        }
    }

    // 砲台角度のリセット
    private void ResetCannonRotation()
    {
        if (backpackTransform != null)
        {
            backpackTransform.DOKill();
            backpackTransform.localRotation = Quaternion.Euler(0f, 0f, defaultCannonAngle);
        }
    }

    // 攻撃中断と硬直解除
    public void CancelSubAttack()
    {
        flakSequence?.Kill();
        ResetCannonRotation();
        recoveryTimer = 0f;
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }
}