using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（R1ボタン / 右クリック）の換装ウェポンシステムを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 短押し（Lv0）：大口径ロケットランチャー（着弾爆破）
/// 2. セミチャージ（Lv1・緑）：目の前の地面へ叩き込むナパーム弾（即時火柱展開）
/// 3. フルチャージ（Lv2・青）：対空フラックキャノン（頭上へ扇状に3発一斉射撃）
/// 4. つよつよチャージ（Lv3・赤 / サブアーマー限定）：巨大ギガ粒子ビーム砲
/// 5. 背中砲台（cannonFirePoint）からの発射制御
/// =========================================================================================
/// </summary>
public class ArmorSubWeapon : MonoBehaviour
{
    [Header("兵装プレハブ")]
    [Tooltip("短押しロケラン弾のプレハブ")]
    [SerializeField] private GameObject rocketPrefab;
    [Tooltip("セミチャージのナパーム弾プレハブ")]
    [SerializeField] private GameObject napalmPrefab;
    [Tooltip("フルチャージの対空フラック弾プレハブ")]
    [SerializeField] private GameObject flakPrefab;
    [Tooltip("つよつよチャージの巨大ビーム爆発プレハブ")]
    [SerializeField] private GameObject beamExplosionPrefab;

    [Header("砲台・銃口の位置")]
    [Tooltip("背中キャノンの砲口位置（SubFirePoint）")]
    [SerializeField] private Transform cannonFirePoint;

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

    // コンポーネント参照取得とギア切り替えイベント登録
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

    // オブジェクト無効化時にチャージをリセット
    void OnDisable()
    {
        ResetCharge();
    }

    // 毎フレームの入力検知とチャージ処理
    void Update()
    {
        if (recoveryTimer > 0f) recoveryTimer -= Time.deltaTime;

        if (playerInput == null || recoveryTimer > 0f) return;

        // サブ武器ボタン（R1 / 右クリック）の入力検知
        if (playerInput.SubAttackHeld)
        {
            isCharging = true;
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

    // チャージタイマーから段階を判定する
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

    // チャージ段階に応じた砲台兵器を発射する
    private void ExecuteSubWeapon()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;
        Vector3 spawnPos = cannonFirePoint != null ? cannonFirePoint.position : (transform.position + new Vector3(dir * 0.2f, 0.4f, 0f));

        recoveryTimer = subActionDuration;
        if (mover != null) mover.ApplyRecovery(subActionDuration);

        switch (currentChargeLevel)
        {
            case 0: // 短押し：直進ロケットランチャー
                if (rocketPrefab != null)
                {
                    GameObject rocket = Instantiate(rocketPrefab, spawnPos, Quaternion.identity);
                    var rb = rocket.GetComponent<RocketBullet>();
                    if (rb != null) rb.Launch(new Vector2(dir, 0f));
                }
                break;

            case 1: // セミチャージ：目の前の地面へ叩き込むナパーム弾（即座に火柱展開！）
                if (napalmPrefab != null)
                {
                    GameObject napalm = Instantiate(napalmPrefab, spawnPos, Quaternion.identity);
                    var nb = napalm.GetComponent<NapalmBullet>();
                    if (nb != null)
                    {
                        // 目の前の地面（前方やや下向き）へシュッと射出し、即座に着弾させる
                        nb.Launch(new Vector2(dir * 10f, -4f));
                    }
                }
                break;

            case 2: // フルチャージ：対空フラックキャノン（頭上へ扇状に3発一斉射撃）
                if (flakPrefab != null)
                {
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
                break;

            case 3: // つよつよチャージ：巨大ギガ粒子ビーム砲
                if (beamExplosionPrefab != null)
                {
                    Vector3 beamPos = transform.position + new Vector3(dir * 2.2f, 0f, 0f);
                    GameObject exp = Instantiate(beamExplosionPrefab, beamPos, Quaternion.identity);
                    exp.transform.localScale = new Vector3(4.5f * dir, 1.5f, 1f);
                }
                break;
        }

        // 発射時の重量反動
        if (mover != null)
        {
            mover.transform.DOPunchPosition(Vector3.left * (0.15f * dir), 0.12f, vibrato: 1);
        }
    }

    // 攻撃を中断して硬直とチャージを解除する
    public void CancelSubAttack()
    {
        recoveryTimer = 0f;
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
    }

    // チャージタイマーを初期値に戻す
    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
    }
}