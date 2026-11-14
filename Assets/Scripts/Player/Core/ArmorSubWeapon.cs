using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（R1ボタン / 右クリック）の換装ウェポンシステムを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 短押し（Lv0）：大口径ロケットランチャー（着弾爆破）
/// 2. セミチャージ（Lv1）：目の前の地面へ叩き込むナパーム弾（即時火柱展開）
/// 3. フルチャージ（Lv2）：背負い砲台のDOTween角度制御（-20度 ➔ 70度） ＆ 対空フラック弾発射
///    ・ガトリングのエイムと干渉しないよう、Decorationsの砲台を直接DOTweenで上へ向かせて撃ち戻す！
/// 4. つよつよチャージ（Lv3）：巨大ギガ粒子ビーム砲
/// 5. 背中砲台（SubFirePoint）からの発射制御とチャージ短縮パッシブ連動
/// =========================================================================================
/// </summary>
public class ArmorSubWeapon : MonoBehaviour
{
    [Header("砲台（バックパック）DOTween回転設定")]
    [Tooltip("回転させる背中の砲台オブジェクト（ArmorBackpack_0）")]
    [SerializeField] private Transform backpackTransform;
    [Tooltip("普段の砲台の角度（Z軸）")]
    [SerializeField] private float defaultCannonAngle = -20f;
    [Tooltip("対空散弾を発射する時の上向き角度（Z軸）")]
    [SerializeField] private float aimUpCannonAngle = 70f;
    [Tooltip("上を向くまでの素早い時間（秒）")]
    [SerializeField] private float rotateUpDuration = 0.1f;
    [Tooltip("撃ち終わった後に元の角度へ戻る時間（秒）")]
    [SerializeField] private float rotateBackDuration = 0.15f;

    [Header("兵装プレハブ")]
    [SerializeField] private GameObject rocketPrefab;
    [SerializeField] private GameObject napalmPrefab;
    [SerializeField] private GameObject flakPrefab;
    [SerializeField] private GameObject beamExplosionPrefab;

    [Header("砲台・銃口の位置")]
    [Tooltip("背中キャノンの砲口位置（SubFirePoint）")]
    [SerializeField] private Transform cannonFirePoint;

    [Header("チャージ時間設定（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("後隙設定")]
    [SerializeField] private float subActionDuration = 0.4f;

    private IPlayerInput playerInput;
    private PlayerMover mover;
    private GearManager gearManager;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;
    private float recoveryTimer = 0f;
    private Sequence flakSequence;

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

    // オブジェクト有効化時に砲台をデフォルト角度にする
    void OnEnable()
    {
        ResetCannonRotation();
        ResetCharge();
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

    // チャージ段階に応じた砲台兵器を発射する（壁ずり中は壁と逆方向を向いて発射）
    private void ExecuteSubWeapon()
    {
        // 壁ずり中なら壁と逆（部屋の内側）へ反転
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

        // 発射時の重量反動（壁ずり中は壁から離れないよう反動をスキップしてずり落ちを維持）
        if (mover != null && !mover.IsWallSliding)
        {
            mover.transform.DOPunchPosition(Vector3.left * (0.15f * dir), 0.12f, vibrato: 1);
        }
    }

    // DOTweenで背中の砲台を70度に跳ね上げて弾を撃ち元の角度へ戻す一連のシーケンス
    private void ExecuteFlakCannonWithDOTween(float dir, Vector3 spawnPos)
    {
        if (backpackTransform != null)
        {
            backpackTransform.DOKill();

            flakSequence = DOTween.Sequence();
            // 1. ガシャッ！と 70度（上向き）へ回転
            flakSequence.Append(backpackTransform.DOLocalRotate(new Vector3(0f, 0f, aimUpCannonAngle), rotateUpDuration).SetEase(Ease.OutQuad))
                        // 2. 上を向き切った瞬間に頭上へ対空散弾を発射！
                        .AppendCallback(() => ShootFlakSpread(dir, cannonFirePoint != null ? cannonFirePoint.position : spawnPos))
                        // 3. 発射の余韻（0.06秒）
                        .AppendInterval(0.06f)
                        // 4. スッと元の -20度 へ戻す！
                        .Append(backpackTransform.DOLocalRotate(new Vector3(0f, 0f, defaultCannonAngle), rotateBackDuration).SetEase(Ease.OutQuad));
        }
        else
        {
            // バックパックが未設定でも安全に弾だけ発射
            ShootFlakSpread(dir, spawnPos);
        }
    }

    // 頭上へ向けて扇状に対空散弾を3発一斉射撃する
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

    // 砲台の角度をデフォルト（-20度）にリセットする
    private void ResetCannonRotation()
    {
        if (backpackTransform != null)
        {
            backpackTransform.DOKill();
            backpackTransform.localRotation = Quaternion.Euler(0f, 0f, defaultCannonAngle);
        }
    }

    // 攻撃を中断して硬直とチャージを解除する
    public void CancelSubAttack()
    {
        flakSequence?.Kill();
        ResetCannonRotation();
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