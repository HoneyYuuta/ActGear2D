using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのサブ武器（R1ボタン / 右クリック）を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 左拳突き出しモーション（Fighter_SubAttack）と気功弾発射の完全同期
/// 2. ノンチャージ掌打、セミ（高速小弾）、フル（低速大弾）、赤チャージ（闘気バフ）の統括
/// 3. サブバランスパッシブ連携（チャージ短縮）
/// 4. 先行入力対応およびギアチェンジキャンセル対応
/// 5. アクション中判定プロパティ（IsAttacking）の外部公開
/// =========================================================================================
/// </summary>
public class FighterSubWeapon : MonoBehaviour
{
    [Header("モーション設定")]
    [SerializeField] private string subAttackAnimName = "Fighter_SubAttack";
    [SerializeField] private float actionDuration = 0.35f;

    [Header("気功弾プレハブおよび発射タイミング")]
    [SerializeField] private GameObject kiBulletPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float shootDelay = 0.08f;

    [Header("パーツ参照（左拳）")]
    [SerializeField] private AttackHitbox hitboxL;
    [SerializeField] private SpriteRenderer fistLSr;

    [Header("ノンチャージ掌打の設定")]
    [SerializeField] private int palmDamage = 3;
    [SerializeField] private float palmStepForce = 0.2f;

    [Header("チャージ時間設定（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("赤チャージ：闘気覚醒バフ設定")]
    [SerializeField] private float buffDuration = 12f;

    [Header("先行入力設定")]
    [SerializeField] private float inputBufferWindow = 0.2f;

    private IPlayerInput playerInput;
    private PlayerMover mover;
    private GearManager gearManager;
    private FighterCombat fighterCombat;
    private Animator anim;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;

    private float holdTimer = 0f;
    private bool isHoldingPose = false;
    private float bufferTimer = 0f;
    private Tween shootDelayTween;
    private Color originalFistLColor = Color.white;

    public bool IsAttacking => isHoldingPose;

    // コンポーネント参照の取得
    void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        mover = GetComponentInParent<PlayerMover>();
        gearManager = GetComponentInParent<GearManager>();
        fighterCombat = GetComponent<FighterCombat>();
        anim = GetComponent<Animator>();

        if (hitboxL == null)
        {
            var fistL = transform.Find("Fist_L");
            if (fistL != null) hitboxL = fistL.GetComponent<AttackHitbox>();
        }
        if (fistLSr == null && hitboxL != null)
        {
            fistLSr = hitboxL.GetComponent<SpriteRenderer>();
        }
        if (fistLSr != null) originalFistLColor = fistLSr.color;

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

    // 毎フレームの入力検知とポーズ管理
    void Update()
    {
        if (bufferTimer > 0f)
        {
            bufferTimer -= Time.deltaTime;
        }

        if (isHoldingPose)
        {
            holdTimer -= Time.deltaTime;
            if (holdTimer <= 0f)
            {
                ReturnToIdle();

                if (bufferTimer > 0f)
                {
                    bufferTimer = 0f;
                    ExecuteSubAttack();
                }
            }
        }

        if (playerInput == null) return;

        if (isHoldingPose)
        {
            if (playerInput.SubAttackPressed)
            {
                bufferTimer = inputBufferWindow;
            }
            return;
        }

        // サブ攻撃のチャージ処理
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
                ExecuteSubAttack();
                ResetCharge();
            }
        }
    }

    // チャージレベルの判定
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

    // 左拳の発光色更新
    private void UpdateGlowColor()
    {
        if (fistLSr == null) return;

        if (fighterCombat != null && fighterCombat.IsBuffActive && currentChargeLevel == 0)
        {
            float auraBlink = Mathf.PingPong(Time.time * 8f, 1f);
            fistLSr.color = Color.Lerp(originalFistLColor, new Color(0.3f, 0.7f, 1f), auraBlink);
            return;
        }

        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => originalFistLColor
        };

        if (currentChargeLevel > 0)
        {
            float blink = Mathf.PingPong(Time.time * 12f, 1f);
            fistLSr.color = Color.Lerp(originalFistLColor, targetColor, blink);
        }
        else
        {
            fistLSr.color = originalFistLColor;
        }
    }

    // チャージ段階に応じたサブ攻撃の実行（壁ずり中は壁と逆方向を向いて発動）
    private void ExecuteSubAttack()
    {
        // 壁ずり中なら壁と逆（部屋の内側）へ反転
        float dir = mover != null ? (mover.IsWallSliding ? -mover.WallDirection : mover.FacingDirection) : 1f;
        if (mover != null && mover.IsWallSliding)
        {
            mover.transform.localScale = new Vector3(dir, 1f, 1f);
        }

        if (currentChargeLevel < 3 && anim != null)
        {
            anim.Play(subAttackAnimName, 0, 0f);
        }

        StartHoldingPose(actionDuration);
        shootDelayTween?.Kill();

        switch (currentChargeLevel)
        {
            case 0:
                ExecutePalmStrike(dir);
                break;

            case 1:
                shootDelayTween = DOVirtual.DelayedCall(shootDelay, () =>
                {
                    ShootKiBullet(isFullCharge: false);
                });
                break;

            case 2:
                shootDelayTween = DOVirtual.DelayedCall(shootDelay, () =>
                {
                    ShootKiBullet(isFullCharge: true);
                });
                break;

            case 3:
                ActivateFightingAuraBuff();
                break;
        }
    }

    // 近接掌打の実行
    private void ExecutePalmStrike(float dir)
    {
        if (hitboxL != null)
        {
            hitboxL.SetDamage(palmDamage);
        }

        if (mover != null)
        {
            mover.ApplyRecovery(actionDuration);
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * palmStepForce, 0f, 0f), 0.12f, vibrato: 1);
        }
    }

    // 気功弾の生成と発射
    private void ShootKiBullet(bool isFullCharge)
    {
        if (kiBulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        float dir = mover != null ? mover.FacingDirection : 1f;

        GameObject bulletObj = Instantiate(kiBulletPrefab, spawnPos, Quaternion.identity);
        var ki = bulletObj.GetComponent<KiBullet>();
        if (ki != null)
        {
            ki.Launch(new Vector2(dir, 0f), isFullCharge);
        }

        if (mover != null)
        {
            mover.transform.DOPunchPosition(Vector3.left * (0.08f * dir), 0.08f, vibrato: 1);
        }
    }

    // 闘気覚醒バフの付与
    private void ActivateFightingAuraBuff()
    {
        if (fighterCombat != null)
        {
            fighterCombat.ActivateAuraBuff(buffDuration);
        }

        if (mover != null)
        {
            mover.transform.DOPunchScale(Vector3.one * 0.35f, 0.25f, vibrato: 2);
        }
    }

    // ポーズ拘束時間の開始
    private void StartHoldingPose(float duration)
    {
        isHoldingPose = true;
        holdTimer = duration;
    }

    // 待機姿勢への復帰
    private void ReturnToIdle()
    {
        isHoldingPose = false;
        holdTimer = 0f;
        if (anim != null && gameObject.activeInHierarchy)
        {
            anim.Play("Fighter_Idle", 0, 0f);
        }
    }

    // サブ攻撃の中断処理
    public void CancelSubAttack()
    {
        shootDelayTween?.Kill();
        isHoldingPose = false;
        holdTimer = 0f;
        bufferTimer = 0f;
        ResetCharge();
        if (mover != null) mover.CancelRecovery();
        if (anim != null && gameObject.activeInHierarchy)
        {
            anim.Play("Fighter_Idle", 0, 0f);
        }
    }

    // チャージタイマーのリセット
    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (fistLSr != null) fistLSr.color = originalFistLColor;
    }
}