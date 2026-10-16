using UnityEngine;
using DG.Tweening;

[System.Serializable]
public class AttackActionData
{
    public int damage = 1;
    [Tooltip("★技全体の拘束時間（秒）。この時間までポーズを維持して自動でIdleに戻ります（例: 0.5秒）")]
    public float actionDuration = 0.25f;
    [Tooltip("足を止める硬直にするか（フィニッシュや大技用）")]
    public bool lockMovement = false;
}

/// <summary>
/// バランスギアの剣アクション
/// （当たり判定はアニメーション完全連動・後隙はインスペクター管理・スッキリ安定版）
/// </summary>
public class SwordCombat : MonoBehaviour
{
    [Header("コンボ受付時間")]
    [SerializeField] private float comboInputWindow = 0.5f;
    [SerializeField] private float stepForwardForce = 0.15f;
    [SerializeField] private AttackHitbox hitbox;

    [Header("【通常コンボ調整】ダメージ ＆ アクション拘束時間")]
    [SerializeField] private AttackActionData slash1 = new AttackActionData { damage = 1, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private AttackActionData slash2 = new AttackActionData { damage = 1, actionDuration = 0.25f, lockMovement = false };
    [SerializeField] private AttackActionData slash3 = new AttackActionData { damage = 2, actionDuration = 0.5f, lockMovement = true }; // 3段目フィニッシュ！

    [Header("【チャージ技調整】ダメージ ＆ アクション拘束時間")]
    [SerializeField] private AttackActionData semiCharge = new AttackActionData { damage = 2, actionDuration = 0.3f, lockMovement = false };
    [SerializeField] private AttackActionData fullCharge = new AttackActionData { damage = 4, actionDuration = 0.5f, lockMovement = true };
    [SerializeField] private AttackActionData strongCharge = new AttackActionData { damage = 6, actionDuration = 0.6f, lockMovement = true };

    [Header("チャージ所要時間")]
    [SerializeField] private float semiChargeTime = 0.4f;
    [SerializeField] private float fullChargeTime = 0.9f;
    [SerializeField] private float strongChargeTime = 1.5f;
    [SerializeField] private GameObject groundWavePrefab;

    private Animator anim;
    private IPlayerInput playerInput;
    private GearManager gearManager;
    private PlayerMover mover;
    private SpriteRenderer swordSr;
    private Color originalSwordColor;

    private int comboStep = 0;
    private float comboTimer = 0f;
    private float holdTimer = 0f;       // 後隙ポーズ維持タイマー
    private bool isHoldingPose = false;

    private float chargeTimer = 0f;
    private int currentChargeLevel = 0;
    private bool isCharging = false;
    private Vector3 originalHitboxScale = Vector3.one;

    void Awake()
    {
        anim = GetComponent<Animator>();
        playerInput = GetComponentInParent<IPlayerInput>();
        gearManager = GetComponentInParent<GearManager>();
        mover = GetComponentInParent<PlayerMover>();

        if (hitbox == null) hitbox = GetComponentInChildren<AttackHitbox>();
        if (hitbox != null) originalHitboxScale = hitbox.transform.localScale;

        swordSr = GetComponent<SpriteRenderer>();
        if (swordSr != null) originalSwordColor = swordSr.color;

        if (gearManager != null)
        {
            gearManager.OnGearChanged += (gear) => CancelAttack();
        }
    }

    void OnDisable()
    {
        ResetCharge();
    }

    void Update()
    {
        // ★後隙ポーズ維持タイマーの処理
        if (isHoldingPose)
        {
            holdTimer -= Time.deltaTime;
            // 指定時間が来たら自動でIdleへ戻す！
            if (holdTimer <= 0f)
            {
                ReturnToIdle();
            }
        }

        // コンボ受付タイマー
        if (comboStep > 0 && !isHoldingPose)
        {
            comboTimer -= Time.deltaTime;
            if (comboTimer <= 0f)
            {
                comboStep = 0;
            }
        }

        if (playerInput == null) return;

        // チャージ入力
        if (playerInput.AttackHeld)
        {
            isCharging = true;
            chargeTimer += Time.deltaTime;
            UpdateChargeLevel();
        }
        else
        {
            if (isCharging)
            {
                if (currentChargeLevel > 0)
                {
                    ReleaseChargeAttack();
                }
                else
                {
                    if (!isHoldingPose || comboStep < 3)
                    {
                        PerformComboAttack();
                    }
                }

                ResetCharge();
            }
        }
    }

    private void PerformComboAttack()
    {
        comboStep++;
        if (comboStep > 3) comboStep = 1;

        comboTimer = comboInputWindow;

        AttackActionData data = comboStep switch
        {
            1 => slash1,
            2 => slash2,
            3 => slash3,
            _ => slash1
        };

        anim.Play($"Sword_Slash{comboStep}", 0, 0f);

        // ダメージと判定スケールをセット（※判定のON/OFFはアニメーションが担当！）
        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale;
            hitbox.SetCanCutBullets(false);
            hitbox.SetDamage(data.damage);
        }

        // ポーズ維持（後隙）開始
        StartHoldingPose(data.actionDuration, data.lockMovement);

        if (mover != null)
        {
            float dir = mover.FacingDirection;
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * stepForwardForce, 0f, 0f), 0.1f, vibrato: 1);
        }
    }

    private void ReleaseChargeAttack()
    {
        comboStep = 0;
        float dir = mover != null ? mover.FacingDirection : 1f;

        AttackActionData data = currentChargeLevel switch
        {
            1 => semiCharge,
            2 => fullCharge,
            3 => strongCharge,
            _ => semiCharge
        };

        Vector3 scale = originalHitboxScale;

        switch (currentChargeLevel)
        {
            case 1: // セミ：弾消し斬り上げ
                anim.Play("Sword_Slash2", 0, 0f);
                scale = originalHitboxScale;
                break;

            case 2: // フル：巨大一閃
                anim.Play("Sword_Slash3", 0, 0f);
                scale = originalHitboxScale * 1.8f;
                break;

            case 3: // つよつよ：地走り衝撃波
                anim.Play("Sword_Slash3", 0, 0f);
                scale = originalHitboxScale * 2.2f;

                if (groundWavePrefab != null)
                {
                    Vector3 spawnPos = transform.position + new Vector3(dir * 0.5f, -0.3f, 0f);
                    GameObject waveObj = Instantiate(groundWavePrefab, spawnPos, Quaternion.identity);
                    var wave = waveObj.GetComponent<GroundWave>();
                    if (wave != null) wave.Launch(dir);
                }
                break;
        }

        if (hitbox != null)
        {
            hitbox.transform.localScale = scale;
            hitbox.SetDamage(data.damage);
            hitbox.SetCanCutBullets(true); // チャージ技は弾消し可能！
        }

        StartHoldingPose(data.actionDuration, data.lockMovement);

        if (mover != null)
        {
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * (stepForwardForce * 1.5f), 0f, 0f), 0.12f, vibrato: 1);
        }
    }

    private void StartHoldingPose(float duration, bool lockMove)
    {
        isHoldingPose = true;
        holdTimer = duration;

        if (lockMove && mover != null)
        {
            mover.ApplyRecovery(duration);
        }
    }

    private void ReturnToIdle()
    {
        isHoldingPose = false;
        holdTimer = 0f;

        if (hitbox != null)
        {
            hitbox.transform.localScale = originalHitboxScale;
            hitbox.SetCanCutBullets(false);
            hitbox.Deactivate(); // Idleに戻ったら確実に判定OFF
        }

        if (anim != null) anim.Play("Sword_Idle", 0, 0f);
    }

    public void CancelAttack()
    {
        comboStep = 0;
        comboTimer = 0f;
        ReturnToIdle();
        ResetCharge();

        if (mover != null) mover.CancelRecovery();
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
        if (swordSr == null) return;
        Color targetColor = currentChargeLevel switch
        {
            1 => Color.green,
            2 => new Color(0.2f, 0.8f, 1f),
            3 => Color.red,
            _ => originalSwordColor
        };

        if (currentChargeLevel > 0)
        {
            float blink = Mathf.PingPong(Time.time * 12f, 1f);
            swordSr.color = Color.Lerp(originalSwordColor, targetColor, blink);
        }
        else
        {
            swordSr.color = originalSwordColor;
        }
    }

    private void ResetCharge()
    {
        isCharging = false;
        chargeTimer = 0f;
        currentChargeLevel = 0;
        if (swordSr != null)
        {
            swordSr.DOKill();
            swordSr.color = originalSwordColor;
        }
    }
}