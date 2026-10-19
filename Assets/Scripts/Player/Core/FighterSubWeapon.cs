using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのサブ武器（R1ボタン / 右クリック）を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 左拳突き出しアニメーション（Fighter_SubAttack）をノンチャージ〜フルチャージで共通再生
/// 2. ノンチャージ掌打：判定のON/OFFはアニメーションに完全委託し、プログラム側の即時判定を撤廃！
/// 3. セミチャージ（高速小弾）とフルチャージ（低速大弾）の気功弾射撃
/// 4. 赤チャージ（サブアーマー限定）：闘気覚醒バフの発動
/// 5. 左拳（Fist_L）のみをチャージ段階に合わせてパルス発光させる視覚制御
/// =========================================================================================
/// </summary>
public class FighterSubWeapon : MonoBehaviour
{
    [Header("モーション設定")]
    [Tooltip("サブ攻撃で再生する左拳突き出しアニメーション名")]
    [SerializeField] private string subAttackAnimName = "Fighter_SubAttack";
    [Tooltip("技後のポーズ維持時間（後隙）。指定時間後に自動でIdleに戻ります")]
    [SerializeField] private float actionDuration = 0.35f;

    [Header("気功弾プレハブ")]
    [SerializeField] private GameObject kiBulletPrefab;
    [SerializeField] private Transform firePoint;

    [Header("パーツ参照（左拳）")]
    [Tooltip("左拳の当たり判定コンポーネント（アニメーションでON/OFFされるもの）")]
    [SerializeField] private AttackHitbox hitboxL;
    [Tooltip("サブチャージで光らせる左拳（Fist_L）のスプライト")]
    [SerializeField] private SpriteRenderer fistLSr;

    [Header("ノンチャージ掌打の設定")]
    [Tooltip("ノンチャージ掌打のダメージ（判定はアニメーション側が担当）")]
    [SerializeField] private int palmDamage = 3;
    [Tooltip("掌打で前方に踏み込む手応え距離")]
    [SerializeField] private float palmStepForce = 0.2f;

    [Header("チャージ時間設定（秒）")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;

    [Header("赤チャージ：闘気覚醒バフ設定")]
    [SerializeField] private float buffDuration = 12f;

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
    private Color originalFistLColor = Color.white;

    void Awake()
    {
        playerInput = GetComponentInParent<IPlayerInput>();
        mover = GetComponentInParent<PlayerMover>();
        gearManager = GetComponentInParent<GearManager>();
        fighterCombat = GetComponent<FighterCombat>();
        anim = GetComponent<Animator>();

        // 左拳パーツの自動取得と初期色メモ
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
        // 後隙ポーズ維持タイマー：指定時間が来たら自動で待機(Idle)へ戻す
        if (isHoldingPose)
        {
            holdTimer -= Time.deltaTime;
            if (holdTimer <= 0f)
            {
                ReturnToIdle();
            }
        }

        if (playerInput == null) return;

        // サブ攻撃ボタン（R1 / 右クリック）の入力検知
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

    private void ExecuteSubAttack()
    {
        float dir = mover != null ? mover.FacingDirection : 1f;

        // 左拳突き出しモーションを共通再生
        if (currentChargeLevel < 3 && anim != null)
        {
            anim.Play(subAttackAnimName, 0, 0f);
        }

        StartHoldingPose(actionDuration);

        switch (currentChargeLevel)
        {
            case 0: // ノンチャージ掌打
                ExecutePalmStrike(dir);
                break;

            case 1: // セミチャージ気功弾
                ShootKiBullet(isFullCharge: false);
                break;

            case 2: // フルチャージ気功弾
                ShootKiBullet(isFullCharge: true);
                break;

            case 3: // 赤チャージ闘気覚醒バフ
                ActivateFightingAuraBuff();
                break;
        }
    }

    /// <summary>
    /// ノンチャージ掌打：威力を設定し踏み込む（判定のON/OFFはアニメーションが100%担当！）
    /// </summary>
    private void ExecutePalmStrike(float dir)
    {
        // ★修正：コード側の勝手なダメージ判定（OverlapCircleAll）を完全に撤廃！
        // 左拳のHitboxに掌打ダメージを設定するだけにし、ヒットタイミングはアニメーションのコライダーに委ねる
        if (hitboxL != null)
        {
            hitboxL.SetDamage(palmDamage);
        }

        if (mover != null)
        {
            mover.ApplyRecovery(actionDuration); // 後隙中は足を止める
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
        isHoldingPose = false;
        holdTimer = 0f;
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