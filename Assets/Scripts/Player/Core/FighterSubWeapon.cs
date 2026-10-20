using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのサブ武器（R1ボタン / 右クリック）を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 左拳突き出しモーション（Fighter_SubAttack）と気功弾発射の完全同期
///    ・ボタン離しで手を突き出し、手が伸び切った瞬間（shootDelay後）に気功弾を射出！
/// 2. ノンチャージ掌打、セミ（高速小弾）、フル（低速大弾）、赤チャージ（闘気バフ）の統括
/// 3. 全チャージ段階での先行入力（Input Buffer）対応（連打でも綺麗なテンポで最速発射）
/// 4. 左拳（Fist_L）のみをチャージ段階に合わせてパルス発光させる視覚制御
/// 5. ギアチェンジ(L2)による即時強制キャンセル対応（未発射の弾予約も即時キル）
/// =========================================================================================
/// </summary>
public class FighterSubWeapon : MonoBehaviour
{
    [Header("モーション設定")]
    [Tooltip("サブ攻撃で再生する左拳突き出しアニメーション名")]
    [SerializeField] private string subAttackAnimName = "Fighter_SubAttack";
    [Tooltip("技後のポーズ維持時間（後隙）。指定時間後に自動でIdleに戻ります")]
    [SerializeField] private float actionDuration = 0.35f;

    [Header("気功弾プレハブ ＆ 発射タイミング")]
    [SerializeField] private GameObject kiBulletPrefab;
    [SerializeField] private Transform firePoint;
    [Tooltip("★アニメーション開始から弾が飛び出すまでの遅延時間（秒）。手が伸び切った瞬間に合わせます")]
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
    [Tooltip("技の終わり際にボタン入力を予約しておく猶予時間（秒）")]
    [SerializeField] private float inputBufferWindow = 0.2f;

    private IPlayerInput playerInput;
    private PlayerMover mover;
    private GearManager gearManager;
    private FighterCombat fighterCombat;
    private Animator anim;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;

    // 後隙・先行入力タイマー
    private float holdTimer = 0f;
    private bool isHoldingPose = false;
    private float bufferTimer = 0f;
    private Tween shootDelayTween; // 弾の発射遅延用Tween
    private Color originalFistLColor = Color.white;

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

    void OnDisable()
    {
        ResetCharge();
    }

    void Update()
    {
        // 先行入力タイマーの減算
        if (bufferTimer > 0f)
        {
            bufferTimer -= Time.deltaTime;
        }

        // 後隙ポーズ維持タイマーの処理
        if (isHoldingPose)
        {
            holdTimer -= Time.deltaTime;
            if (holdTimer <= 0f)
            {
                ReturnToIdle();

                // 後隙が明けた瞬間に先行入力があれば、即座に次のサブ攻撃を発動！
                if (bufferTimer > 0f)
                {
                    bufferTimer = 0f;
                    ExecuteSubAttack();
                }
            }
        }

        if (playerInput == null) return;

        // 後隙中のボタン入力は「先行入力」として予約！
        if (isHoldingPose)
        {
            if (playerInput.SubAttackPressed)
            {
                bufferTimer = inputBufferWindow;
            }
            return;
        }

        // 通常のチャージ入力処理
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
                ExecuteSubAttack();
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

    /// <summary>
    /// サブ技の実行関数（モーション再生 ＆ タイミングを合わせて弾を発射！）
    /// </summary>
    private void ExecuteSubAttack()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;

        // 左拳突き出しモーションを再生
        if (currentChargeLevel < 3 && anim != null)
        {
            anim.Play(subAttackAnimName, 0, 0f);
        }

        // 後隙ポーズ維持を開始（この間は先行入力モードへ）
        StartHoldingPose(actionDuration);

        // 前回の発射予約があれば一旦キル
        shootDelayTween?.Kill();

        switch (currentChargeLevel)
        {
            case 0: // ノンチャージ掌打（コライダーで直接当てる）
                ExecutePalmStrike(dir);
                break;

            case 1: // ★セミチャージ気功弾：手が伸び切った瞬間（shootDelay後）に発射！
                shootDelayTween = DOVirtual.DelayedCall(shootDelay, () =>
                {
                    ShootKiBullet(isFullCharge: false);
                });
                break;

            case 2: // ★フルチャージ気功弾：手が伸び切った瞬間（shootDelay後）に発射！
                shootDelayTween = DOVirtual.DelayedCall(shootDelay, () =>
                {
                    ShootKiBullet(isFullCharge: true);
                });
                break;

            case 3: // 赤チャージ闘気覚醒バフ発動！
                ActivateFightingAuraBuff();
                break;
        }
    }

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

        // 弾発射時の反動
        if (mover != null)
        {
            mover.transform.DOPunchPosition(Vector3.left * (0.08f * dir), 0.08f, vibrato: 1);
        }
    }

    private void ActivateFightingAuraBuff()
    {
        Debug.Log("【闘気覚醒！】拳が紅蓮の闘気を纏い、全攻撃に爆発が付与された！");

        if (fighterCombat != null)
        {
            fighterCombat.ActivateAuraBuff(buffDuration);
        }

        if (mover != null)
        {
            mover.transform.DOPunchScale(Vector3.one * 0.35f, 0.25f, vibrato: 2);
        }
    }

    private void StartHoldingPose(float duration)
    {
        isHoldingPose = true;
        holdTimer = duration;
    }

    private void ReturnToIdle()
    {
        isHoldingPose = false;
        holdTimer = 0f;
        if (anim != null && gameObject.activeInHierarchy)
        {
            anim.Play("Fighter_Idle", 0, 0f);
        }
    }

    public void CancelSubAttack()
    {
        // ギアチェンジ時は、発射前の弾予約も即座に消滅させる！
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

    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (fistLSr != null) fistLSr.color = originalFistLColor;
    }
}