using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 普段は正面を強固な盾でガードし、一定間隔で盾を上げて3連射バスターを放つギミック敵クラス。
/// 
/// 主な担当機能：
/// 1. ガード状態（向き固定・正面小技を跳弾）➔ 盾オープン ➔ 水平3連射 ➔ 振り向き再ガード
/// 2. 背後攻撃および貫通属性（爆風・バスターLv1/2等）の通常ダメージ受け入れ
/// 3. 盾破壊属性（フィニッシュ・大技・タックル等）命中時の0ダメージ盾破壊（永続ガード不能化）
/// 4. 防御成功時の盾単独フラッシュ＆振動演出、および盾吹き飛び回転消滅演出
/// =========================================================================================
/// </summary>
public class ShieldEnemy : EnemyBase
{
    private enum ShieldState
    {
        Guarding,
        Opening,
        Shooting,
        Closing
    }

    [Header("索敵・行動サイクル設定")]
    [SerializeField] private float detectionRange = 11.0f;
    [SerializeField] private float guardDuration = 2.0f;
    [SerializeField] private int burstCount = 3;
    [SerializeField] private float burstInterval = 0.25f;
    [SerializeField] private float postShootDelay = 0.4f;
    [SerializeField] private bool startFacingRight = false;

    [Header("盾ビジュアル設定")]
    [SerializeField] private Transform shieldTransform;
    [SerializeField] private float shieldOpenOffsetY = 0.85f;
    [SerializeField] private float shieldTweenDuration = 0.12f;

    [Header("射撃パーツ・銃演出")]
    [SerializeField] private GameObject enemyBulletPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private EnemyGunController gunController;

    private ShieldState currentState = ShieldState.Guarding;
    private float stateTimer = 0f;
    private int shotsRemaining = 0;
    private bool isShieldBroken = false;
    private int facingDir = -1;

    private Transform playerTransform;
    private SpriteRenderer shieldSr;
    private Color originalShieldColor = Color.white;
    private Vector3 shieldDefaultLocalPos;

    // 盾の初期化
    protected override void Awake()
    {
        base.Awake();
        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }

        if (shieldTransform != null)
        {
            shieldDefaultLocalPos = shieldTransform.localPosition;
            shieldSr = shieldTransform.GetComponent<SpriteRenderer>();
            if (shieldSr != null) originalShieldColor = shieldSr.color;
        }
        if (gunController == null)
        {
            gunController = GetComponentInChildren<EnemyGunController>();
        }

        facingDir = startFacingRight ? 1 : -1;
        UpdateFacingVisual();
        stateTimer = guardDuration;
    }

    // プレイヤー参照取得
    protected override void Start()
    {
        base.Start();
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null) playerTransform = player.transform;
    }

    // ガード ➔ 開放 ➔ 3連射 ➔ 閉鎖・振り向きのサイクル制御
    protected override void Update()
    {
        base.Update();

        if (currentHp <= 0) return;

        bool playerInRange = playerTransform != null &&
                             Vector2.Distance(transform.position, playerTransform.position) <= detectionRange;

        switch (currentState)
        {
            case ShieldState.Guarding:
                if (playerInRange)
                {
                    stateTimer -= Time.deltaTime;
                    if (stateTimer <= 0f)
                    {
                        StartOpeningShield();
                    }
                }
                break;

            case ShieldState.Shooting:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    FireHorizontalBullet();
                    shotsRemaining--;

                    if (shotsRemaining > 0)
                    {
                        stateTimer = burstInterval;
                    }
                    else
                    {
                        if (gunController != null) gunController.RetractToIdle();
                        currentState = ShieldState.Closing;
                        stateTimer = postShootDelay;
                    }
                }
                break;

            case ShieldState.Closing:
                stateTimer -= Time.deltaTime;
                if (stateTimer <= 0f)
                {
                    FinishCycleAndFacePlayer();
                }
                break;
        }
    }

    // 盾を上にパカッと開くと同時に銃を真横へ突き出す（盾破壊済みなら即射撃へ）
    private void StartOpeningShield()
    {
        if (gunController != null)
        {
            gunController.ThrustOut();
        }

        if (isShieldBroken || shieldTransform == null)
        {
            StartShooting();
            return;
        }

        currentState = ShieldState.Opening;
        shieldTransform.DOKill();
        shieldTransform.DOLocalMoveY(shieldDefaultLocalPos.y + shieldOpenOffsetY, shieldTweenDuration)
                       .SetEase(Ease.OutQuad)
                       .OnComplete(StartShooting);
    }

    // 3連射フェーズの開始
    private void StartShooting()
    {
        currentState = ShieldState.Shooting;
        shotsRemaining = burstCount;
        stateTimer = 0.05f;
    }

    // 前方水平への敵弾発射と連射反動
    private void FireHorizontalBullet()
    {
        if (enemyBulletPrefab == null) return;

        Vector3 spawnPos = (gunController != null)
            ? gunController.FirePoint.position
            : (firePoint != null ? firePoint.position : (transform.position + new Vector3(facingDir * 0.5f, 0f, 0f)));

        GameObject b = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.identity);
        var bullet = b.GetComponent<EnemyBullet>();
        if (bullet != null)
        {
            bullet.Launch(new Vector2(facingDir, 0f), transform);
        }

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.EnemyShoot);
        }

        if (gunController != null)
        {
            gunController.PlayBurstRecoil();
        }
    }

    // 攻撃サイクル終了：プレイヤー方向へ向き直り、盾を閉じる
    private void FinishCycleAndFacePlayer()
    {
        if (playerTransform != null)
        {
            facingDir = (playerTransform.position.x >= transform.position.x) ? 1 : -1;
            UpdateFacingVisual();
        }

        if (!isShieldBroken && shieldTransform != null)
        {
            shieldTransform.DOKill();
            shieldTransform.DOLocalMoveY(shieldDefaultLocalPos.y, shieldTweenDuration).SetEase(Ease.OutQuad);
        }

        currentState = ShieldState.Guarding;
        stateTimer = guardDuration;
    }

    // 盾のガード・破壊・貫通判定を含む被弾オーバーライド
    public override DamageResult TakeDamage(
        int damage,
        float hitStop = -1f,
        bool ignoreInvincible = false,
        float customInvincibleTime = -1f,
        Vector2? hitSourcePos = null,
        AttackProperty attackProperty = AttackProperty.Normal,
        Vector2? hitEffectPos = null,
        EffectType? overrideEffectType = null,
        float effectAngle = 0f,
        Color? effectColor = null)
    {
        if (currentHp <= 0) return DamageResult.Ignored;

        bool isShieldActive = !isShieldBroken && currentState == ShieldState.Guarding;

        // 盾が有効で、貫通攻撃でなく、かつ正面からの攻撃ならガード判定へ
        if (isShieldActive && attackProperty != AttackProperty.GuardBypass && IsFrontAttack(hitSourcePos))
        {
            Vector2 shieldEffectPos = hitEffectPos ?? (shieldTransform != null ? (Vector2)shieldTransform.position : (Vector2)transform.position);

            // 盾破壊属性（フィニッシュ・大技等）：盾を吹き飛ばして無防備にする（本体は0ダメージ）
            if (attackProperty == AttackProperty.GuardBreak)
            {
                BreakShield(hitSourcePos, shieldEffectPos);
                return DamageResult.GuardBroken;
            }

            // 通常属性：正面から防いで弾を跳ね返す
            PlayShieldDeflectEffect(shieldEffectPos);
            return DamageResult.Blocked;
        }

        // 無防備時・背後攻撃・貫通攻撃・盾破壊済みは通常通りダメージ適用
        return base.TakeDamage(damage, hitStop, ignoreInvincible, customInvincibleTime, hitSourcePos, attackProperty, hitEffectPos, overrideEffectType, effectAngle, effectColor);
    }

    // 攻撃が正面（盾がある側）から来たかどうかを判定
    private bool IsFrontAttack(Vector2? hitSourcePos)
    {
        if (!hitSourcePos.HasValue) return true;
        return (hitSourcePos.Value.x - transform.position.x) * facingDir >= 0f;
    }

    // 盾をクルクル回転させて吹き飛ばし、永続ガード不能化（ギミック型：0ダメージ）
    private void BreakShield(Vector2? hitSourcePos, Vector2 effectPos)
    {
        isShieldBroken = true;
        HitStopManager.Play(0.08f);

        if (EffectManager.Instance != null)
        {
            Vector3 breakPos = shieldTransform != null ? shieldTransform.position : (Vector3)effectPos;
            EffectManager.Instance.Play(EffectType.GuardBreak, breakPos, 1f);
        }
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ShieldBreak);
        }

        if (shieldTransform != null)
        {
            shieldTransform.DOKill();
            shieldTransform.SetParent(null);

            float flyDir = (hitSourcePos.HasValue) ? Mathf.Sign(transform.position.x - hitSourcePos.Value.x) : -facingDir;
            Vector3 targetPos = shieldTransform.position + new Vector3(flyDir * 2.5f, -1.0f, 0f);

            shieldTransform.DOJump(targetPos, 2.2f, 1, 0.45f).SetEase(Ease.OutQuad);
            shieldTransform.DORotate(new Vector3(0f, 0f, flyDir * 720f), 0.45f, RotateMode.FastBeyond360);

            if (shieldSr != null)
            {
                shieldSr.DOFade(0f, 0.45f).OnComplete(() => Destroy(shieldTransform.gameObject));
            }
            else
            {
                Destroy(shieldTransform.gameObject, 0.45f);
            }
        }
    }

    // 盾だけがキランと光って振動する防御演出
    private void PlayShieldDeflectEffect(Vector2 effectPos)
    {
        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.Play(EffectType.ShieldDeflect, effectPos, 1f);
        }
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ShieldDeflect);
        }

        if (shieldTransform == null) return;

        shieldTransform.DOKill(complete: true);
        shieldTransform.DOPunchPosition(new Vector3(-0.12f, 0f, 0f), 0.1f, vibrato: 1);

        if (shieldSr != null)
        {
            shieldSr.DOKill();
            shieldSr.color = new Color(0.5f, 0.9f, 1f);
            shieldSr.DOColor(originalShieldColor, 0.1f);
        }
    }

    // 盾をクルクル回転させて吹き飛ばし、永続ガード不能化（ギミック型：0ダメージ）
    private void BreakShield(Vector2? hitSourcePos)
    {
        isShieldBroken = true;
        HitStopManager.Play(0.08f);

        if (shieldTransform != null)
        {
            shieldTransform.DOKill();
            shieldTransform.SetParent(null); // 本体と切り離して吹き飛ばす

            float flyDir = (hitSourcePos.HasValue) ? Mathf.Sign(transform.position.x - hitSourcePos.Value.x) : -facingDir;
            Vector3 targetPos = shieldTransform.position + new Vector3(flyDir * 2.5f, -1.0f, 0f);

            shieldTransform.DOJump(targetPos, 2.2f, 1, 0.45f).SetEase(Ease.OutQuad);
            shieldTransform.DORotate(new Vector3(0f, 0f, flyDir * 720f), 0.45f, RotateMode.FastBeyond360);

            if (shieldSr != null)
            {
                shieldSr.DOFade(0f, 0.45f).OnComplete(() => Destroy(shieldTransform.gameObject));
            }
            else
            {
                Destroy(shieldTransform.gameObject, 0.45f);
            }
        }
    }

    // 盾だけがキランと光って振動する防御演出
    private void PlayShieldDeflectEffect()
    {
        if (shieldTransform == null) return;

        shieldTransform.DOKill(complete: true);
        shieldTransform.DOPunchPosition(new Vector3(-0.12f, 0f, 0f), 0.1f, vibrato: 1);

        if (shieldSr != null)
        {
            shieldSr.DOKill();
            shieldSr.color = new Color(0.5f, 0.9f, 1f);
            shieldSr.DOColor(originalShieldColor, 0.1f);
        }
    }

    // 死亡時に盾が残っていればクリーンに破棄
    protected override void Die()
    {
        if (shieldTransform != null)
        {
            shieldTransform.DOKill();
        }
        base.Die();
    }

    // スプライト向き反映
    private void UpdateFacingVisual()
    {
        transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * facingDir, transform.localScale.y, 1f);
    }

    // 索敵範囲のギズモ可視化
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}