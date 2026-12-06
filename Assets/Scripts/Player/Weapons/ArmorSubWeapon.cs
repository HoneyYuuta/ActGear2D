using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（R1 / 右クリック）の換装重火器システムを統括するクラス。
/// SubWeaponBaseを継承し、ロケラン・ナパーム・対空散弾DOTween・
/// ハイパー・メガ・キャノン（極太多段照射ビーム）の発射制御に特化。
/// =========================================================================================
/// </summary>
public class ArmorSubWeapon : SubWeaponBase
{
    private enum CannonPhase { None, Charging, Firing, Recovering }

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

    [Header("ハイパー・メガ・キャノン（Lv3）調整")]
    [SerializeField] private Material cannonAdditiveMaterial;
    [SerializeField] private float beamLength = 22f;
    [SerializeField] private float beamHeight = 1.8f;
    [SerializeField] private float beamExtendDuration = 0.05f;
    [SerializeField] private float beamWidenDuration = 0.07f;
    [SerializeField] private float cannonChargeDelay = 0.18f;
    [SerializeField] private float cannonFireDuration = 1.5f;
    [SerializeField] private float cannonRecoveryDuration = 0.25f;
    [SerializeField] private int cannonHitCount = 5;
    [SerializeField] private int cannonDamagePerHit = 2;
    [SerializeField] private float cannonShakeAmplitude = 0.28f;

    [Header("砲台・銃口の位置")]
    [SerializeField] private Transform cannonFirePoint;

    [Header("ロケット（Lv0）・ナパーム（Lv1）・対空（Lv2）調整")]
    [SerializeField] private float rocketStartupDelay = 0.16f;
    [SerializeField] private float rocketRecoveryDuration = 0.55f;
    [SerializeField] private Vector2 napalmLaunchVelocity = new Vector2(4.5f, -7f);
    [SerializeField] private float[] flakAngles = new float[] { 72f, 90f, 108f };

    [Header("通常兵装の後隙設定")]
    [SerializeField] private float subActionDuration = 0.4f;

    private float recoveryTimer = 0f;
    private Sequence flakSequence;
    private Tween rocketStartupTween;
    private bool isLaunchingRocket = false;

    private CannonPhase cannonPhase = CannonPhase.None;
    private float cannonTimer = 0f;
    private HyperMegaCannon activeCannon;

    private SpriteRenderer[] backpackRenderers;
    private Color[] originalBackpackColors;

    public bool IsAttacking => recoveryTimer > 0f || isLaunchingRocket || cannonPhase != CannonPhase.None;
    protected override bool CanCharge => recoveryTimer <= 0f && !isLaunchingRocket && cannonPhase == CannonPhase.None;
    protected override Transform ChargeFeedbackTarget => backpackTransform != null ? backpackTransform : transform;

    // ギアチェンジイベント登録および砲台レンダラーのキャッシュ
    protected override void OnInit()
    {
        if (backpackTransform != null)
        {
            backpackRenderers = backpackTransform.GetComponentsInChildren<SpriteRenderer>(true);
            originalBackpackColors = new Color[backpackRenderers.Length];
            for (int i = 0; i < backpackRenderers.Length; i++)
            {
                originalBackpackColors[i] = backpackRenderers[i].color;
            }
        }

        if (gearManager != null)
        {
            gearManager.OnGearChanged += HandleMainGearChanged;
            gearManager.OnSubGearChanged += HandleSubGearChanged;
        }
    }

    // 破棄時のイベント解除と予約Tween停止
    void OnDestroy()
    {
        rocketStartupTween?.Kill();
        flakSequence?.Kill();
        if (gearManager != null)
        {
            gearManager.OnGearChanged -= HandleMainGearChanged;
            gearManager.OnSubGearChanged -= HandleSubGearChanged;
        }
    }

    // 有効化時に砲台角度をリセット
    void OnEnable()
    {
        ResetCannonRotation();
        ResetCharge();
    }

    // メインギア変更時はキャノン含むすべてを中断
    private void HandleMainGearChanged(GearType gear)
    {
        CancelSubAttack();
    }

    // サブギア変更時：キャノン発射・構え中ならその時点で後隙へ移行
    private void HandleSubGearChanged(GearType subGear)
    {
        if (subGear != GearType.Armor && (cannonPhase == CannonPhase.Charging || cannonPhase == CannonPhase.Firing))
        {
            TransitionCannonToRecovery();
        }
    }

    // 後隙タイマーおよびハイパー・メガ・キャノン進行管理
    protected override void PreUpdate()
    {
        if (recoveryTimer > 0f) recoveryTimer -= Time.deltaTime;

        if (cannonPhase != CannonPhase.None)
        {
            UpdateCannonPhase();
        }
    }

    // チャージ段階に応じた砲台の点滅発光（緑 ➔ 青 ➔ 赤）
    protected override void OnUpdateGlowColor()
    {
        if (backpackRenderers == null) return;

        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => Color.white
        };

        float blink = Mathf.PingPong(Time.time * 12f, 1f);
        for (int i = 0; i < backpackRenderers.Length; i++)
        {
            if (backpackRenderers[i] == null) continue;
            backpackRenderers[i].color = (currentChargeLevel > 0)
                ? Color.Lerp(originalBackpackColors[i], targetColor, blink)
                : originalBackpackColors[i];
        }
    }

    // 砲台カラーの元の色への復元
    protected override void OnResetCharge()
    {
        if (backpackRenderers == null) return;

        for (int i = 0; i < backpackRenderers.Length; i++)
        {
            if (backpackRenderers[i] == null) continue;
            backpackRenderers[i].DOKill();
            backpackRenderers[i].color = originalBackpackColors[i];
        }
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

        if (currentChargeLevel == 3)
        {
            StartHyperMegaCannon(dir, spawnPos);
            return;
        }

        flakSequence?.Kill();
        rocketStartupTween?.Kill();

        if (currentChargeLevel == 0)
        {
            StartRocketWithStartup(dir);
            return;
        }

        recoveryTimer = subActionDuration;
        if (mover != null) mover.ApplyRecovery(subActionDuration);

        switch (currentChargeLevel)
        {
            case 1:
                if (napalmPrefab != null)
                {
                    GameObject napalm = Instantiate(napalmPrefab, spawnPos, Quaternion.identity);
                    var nb = napalm.GetComponent<NapalmBullet>();
                    if (nb != null)
                    {
                        nb.Launch(new Vector2(dir * napalmLaunchVelocity.x, napalmLaunchVelocity.y));
                    }
                    if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.NapalmLaunch);
                }
                break;

            case 2:
                ExecuteFlakCannonWithDOTween(dir, spawnPos);
                break;
        }

        if (mover != null && !mover.IsWallSliding)
        {
            mover.transform.DOPunchPosition(Vector3.left * (0.15f * dir), 0.12f, vibrato: 1);
        }
    }

    // ロケットの前隙構え ➔ 発射 ➔ 専用後隙を実行
    private void StartRocketWithStartup(float dir)
    {
        isLaunchingRocket = true;
        if (mover != null) mover.ApplyRecovery(rocketStartupDelay + rocketRecoveryDuration);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.RocketCharge);

        if (backpackTransform != null)
        {
            backpackTransform.DOKill(complete: true);
            backpackTransform.DOPunchPosition(Vector3.left * (0.12f * dir), rocketStartupDelay, vibrato: 1);
        }

        rocketStartupTween = DOVirtual.DelayedCall(rocketStartupDelay, () =>
        {
            isLaunchingRocket = false;
            recoveryTimer = rocketRecoveryDuration;

            Vector3 actualSpawnPos = cannonFirePoint != null
                ? cannonFirePoint.position
                : (transform.position + new Vector3(dir * 0.2f, 0.4f, 0f));

            if (rocketPrefab != null)
            {
                GameObject rocket = Instantiate(rocketPrefab, actualSpawnPos, Quaternion.identity);
                var rb = rocket.GetComponent<RocketBullet>();
                if (rb != null) rb.Launch(new Vector2(dir, 0f));
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.RocketLaunch);
            }

            if (mover != null && !mover.IsWallSliding)
            {
                mover.transform.DOPunchPosition(Vector3.left * (0.15f * dir), 0.12f, vibrato: 1);
            }
        });
    }

    // ハイパー・メガ・キャノンの前隙予兆と空中静止を開始
    private void StartHyperMegaCannon(float dir, Vector3 spawnPos)
    {
        cannonPhase = CannonPhase.Charging;
        cannonTimer = cannonChargeDelay;

        if (mover != null)
        {
            mover.BeginCustomPhysics(true, true, true, true, Vector2.zero);
            mover.ApplyRecovery(999f);
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.MegaCannonCharge);

        GameObject cannonObj = new GameObject("HyperMegaCannon");
        cannonObj.transform.position = spawnPos;
        activeCannon = cannonObj.AddComponent<HyperMegaCannon>();
        activeCannon.Setup(
            beamLength,
            beamHeight,
            beamExtendDuration,
            beamWidenDuration,
            cannonFireDuration,
            cannonHitCount,
            cannonDamagePerHit,
            cannonShakeAmplitude,
            dir,
            cannonAdditiveMaterial
        );
        activeCannon.PlayChargeTelegraph(cannonChargeDelay);
    }

    // ハイパー・メガ・キャノンの前隙 ➔ 照射 ➔ 後隙 ➔ 重力復帰を制御
    private void UpdateCannonPhase()
    {
        if (mover != null && mover.IsKnockedBack)
        {
            CancelSubAttack();
            return;
        }

        if (mover != null && mover.IsCustomPhysicsActive)
        {
            mover.SetCustomVelocity(Vector2.zero);
        }

        cannonTimer -= Time.deltaTime;

        switch (cannonPhase)
        {
            case CannonPhase.Charging:
                if (cannonTimer <= 0f)
                {
                    cannonPhase = CannonPhase.Firing;
                    cannonTimer = cannonFireDuration;
                    if (activeCannon != null) activeCannon.StartFiring();
                    if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.MegaCannonFire);
                }
                break;

            case CannonPhase.Firing:
                if (cannonTimer <= 0f)
                {
                    TransitionCannonToRecovery();
                }
                break;

            case CannonPhase.Recovering:
                if (cannonTimer <= 0f)
                {
                    FinishCannonRecovery();
                }
                break;
        }
    }

    // キャノン照射を止めて後隙フェーズへ移行
    private void TransitionCannonToRecovery()
    {
        if (activeCannon != null)
        {
            activeCannon.StopFiring();
            activeCannon = null;
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.MegaCannonEnd);

        cannonPhase = CannonPhase.Recovering;
        cannonTimer = cannonRecoveryDuration;
    }

    // キャノン後隙終了：重力復帰および操作再開
    private void FinishCannonRecovery()
    {
        cannonPhase = CannonPhase.None;
        cannonTimer = 0f;
        if (mover != null)
        {
            mover.CancelRecovery();
            mover.EndCustomPhysics(false, false);
        }
    }

    // DOTweenで背中砲台を跳ね上げて対空散弾を撃ち戻す
    private void ExecuteFlakCannonWithDOTween(float dir, Vector3 spawnPos)
    {
        if (backpackTransform != null)
        {
            backpackTransform.DOKill(complete: true);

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

    // 頭上へ扇状に対空・落下爆撃弾を射出
    private void ShootFlakSpread(float dir, Vector3 spawnPos)
    {
        if (flakPrefab == null) return;

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.FlakLaunch);

        foreach (float ang in flakAngles)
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
            backpackTransform.DOKill(complete: true);
            backpackTransform.localRotation = Quaternion.Euler(0f, 0f, defaultCannonAngle);
        }
    }

    // 攻撃中断と硬直解除（ダッシュキャンセル時はチャージを保持可能）
    public void CancelSubAttack(bool resetCharge = true)
    {
        rocketStartupTween?.Kill();
        isLaunchingRocket = false;
        flakSequence?.Kill();
        ResetCannonRotation();

        if (activeCannon != null)
        {
            activeCannon.StopFiring();
            activeCannon = null;
        }
        cannonPhase = CannonPhase.None;
        cannonTimer = 0f;

        recoveryTimer = 0f;
        if (resetCharge) ResetCharge();
        if (mover != null)
        {
            mover.CancelRecovery();
            mover.EndCustomPhysics(false, false);
        }
    }
}