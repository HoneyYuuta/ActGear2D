using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのサブ武器（R1 / 右クリック）を統括するクラス。
/// SubWeaponBaseを継承し、掌打・気功弾発射・闘気覚醒バフ・先行入力・左拳発光を担当。
/// =========================================================================================
/// </summary>
public class FighterSubWeapon : SubWeaponBase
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

    [Header("赤チャージ：闘気覚醒バフ設定")]
    [SerializeField] private float buffDuration = 12f;

    [Header("先行入力設定")]
    [SerializeField] private float inputBufferWindow = 0.2f;

    private FighterCombat fighterCombat;
    private Animator anim;

    private float holdTimer = 0f;
    private bool isHoldingPose = false;
    private float bufferTimer = 0f;
    private Tween shootDelayTween;
    private Color originalFistLColor = Color.white;

    public bool IsAttacking => isHoldingPose;
    protected override bool CanCharge => !isHoldingPose;

    // 左拳パーツの取得とイベント登録
    protected override void OnInit()
    {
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

    // 毎フレームの先行入力と硬直ポーズ管理およびバフ発光維持
    protected override void PreUpdate()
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
                    ExecuteSubWeapon();
                }
            }
            else if (playerInput != null && playerInput.SubAttackPressed)
            {
                bufferTimer = inputBufferWindow;
            }
        }

        // チャージ中でなくても闘気覚醒バフ中の左拳発光を維持
        if (!isCharging)
        {
            OnUpdateGlowColor();
        }
    }

    // 左拳のチャージおよび闘気覚醒オーラ発光更新
    protected override void OnUpdateGlowColor()
    {
        if (fistLSr == null) return;

        if (fighterCombat != null && fighterCombat.IsBuffActive && currentChargeLevel == 0)
        {
            float blinkSpeed = fighterCombat.IsBuffExpiring ? 24f : 8f;
            Color auraColor = fighterCombat.IsBuffExpiring ? new Color(0.85f, 0.95f, 1f) : new Color(0.3f, 0.7f, 1f);
            float auraBlink = Mathf.PingPong(Time.time * blinkSpeed, 1f);
            fistLSr.color = Color.Lerp(originalFistLColor, auraColor, auraBlink);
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

    // 左拳カラーのリセット
    protected override void OnResetCharge()
    {
        if (fistLSr != null) fistLSr.color = originalFistLColor;
    }

    // サブ攻撃実行（壁ずり反転対応）
    protected override void ExecuteSubWeapon()
    {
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
            hitboxL.SetIgnoreInvincible(false);
        }

        if (mover != null)
        {
            mover.ApplyRecovery(actionDuration);
            Transform playerRoot = mover.transform;
            playerRoot.DOKill(complete: true);
            playerRoot.DOPunchPosition(new Vector3(dir * palmStepForce, 0f, 0f), 0.12f, vibrato: 1);
        }
        hitboxL.SetAttackProperty(AttackProperty.Normal);
    }

    // 気功弾の発射
    private void ShootKiBullet(bool isFullCharge)
    {
        if (kiBulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        float dir = mover != null ? (mover.IsWallSliding ? -mover.WallDirection : mover.FacingDirection) : 1f;

        GameObject bulletObj = Instantiate(kiBulletPrefab, spawnPos, Quaternion.identity);
        var ki = bulletObj.GetComponent<KiBullet>();
        if (ki != null)
        {
            ki.Launch(new Vector2(dir, 0f), isFullCharge);
        }

        if (mover != null && !mover.IsWallSliding)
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

    // 硬直ポーズ開始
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

    // ギアチェンジ時の中断処理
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
}