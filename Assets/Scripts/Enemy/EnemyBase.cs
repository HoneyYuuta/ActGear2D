using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

// 攻撃のガード相性属性
public enum AttackProperty
{
    Normal,      // 通常の小技・通常弾（正面の盾に弾かれる）
    GuardBreak,  // フィニッシュ・大技・チャージ（正面の盾を吹き飛ばして破壊）
    GuardBypass  // 爆風・火柱・貫通弾（盾を素通りして本体に直接ダメージ）
}

// ダメージ判定の結果
public enum DamageResult
{
    Ignored,     // 無敵時間中などで無効
    Hit,         // 正常にダメージ命中
    Blocked,     // 盾に防がれて跳弾
    GuardBroken  // 盾を破壊した
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム内に存在するすべての敵キャラクター（雑魚敵・ボス・ギミック敵）の基底クラス。
/// 
/// 主な担当機能：
/// 1. HPの増減管理および被弾無敵タイマー・点滅演出制御
/// 2. 攻撃ヒット時の共通手応え演出（白フラッシュ・微振動・ヒットストップ）
/// 3. 攻撃属性（通常・盾破壊・盾貫通）および攻撃元座標の受け渡しインターフェース
/// 4. プレイヤーとの物理押し合い自動無効化および接触ダメージ判定
/// 5. 撃破カウント加算と仮想メソッド（Die）による死亡演出
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("ステータス")]
    [SerializeField] protected int maxHp = 3;
    [SerializeField] protected int contactDamage = 2;
    [SerializeField] protected float invincibleDuration = 0.05f;
    [SerializeField] protected bool canBeLaunched = true;
    [SerializeField] protected bool canDropItem = true;

    [Header("手応え演出設定")]
    [SerializeField] protected float defaultHitStopDuration = 0.08f;
    [SerializeField] protected float shakeStrength = 0.2f;

    protected int currentHp;
    protected float invincibleTimer = 0f;
    protected Rigidbody2D rb;
    protected Collider2D col;
    protected SpriteRenderer sr;
    protected Color originalColor;
    protected Coroutine blinkCoroutine;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public int ContactDamage => contactDamage;
    public bool IsInvincible => invincibleTimer > 0f;
    public virtual bool CanBeLaunched => canBeLaunched;
    protected virtual bool AllowJustEvadeOnContact => false;

    // コンポーネント参照の取得と初期化
    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        col = GetComponent<Collider2D>();
        sr = GetComponent<SpriteRenderer>();

        if (sr != null)
        {
            originalColor = sr.color;
        }

        currentHp = maxHp;
    }

    // プレイヤーとの押し合い無効化
    protected virtual void Start()
    {
        IgnorePlayerSolidCollision();
    }

    // 無敵タイマー減算
    protected virtual void Update()
    {
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
        }
    }

    // プレイヤーのソリッドコライダーと押し合わないよう自動設定
    protected void IgnorePlayerSolidCollision()
    {
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            var playerCols = player.GetComponentsInChildren<Collider2D>();
            var myCols = GetComponentsInChildren<Collider2D>();

            foreach (var pCol in playerCols)
            {
                foreach (var mCol in myCols)
                {
                    if (!pCol.isTrigger && !mCol.isTrigger)
                    {
                        Physics2D.IgnoreCollision(pCol, mCol, true);
                    }
                }
            }
        }
    }

    // 被弾ダメージ処理（攻撃元座標・攻撃属性・個別無敵時間・エフェクト＆SE制御に対応）
    public virtual DamageResult TakeDamage(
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
        if (!ignoreInvincible && invincibleTimer > 0f) return DamageResult.Ignored;
        if (currentHp <= 0) return DamageResult.Ignored;

        currentHp -= damage;

        float actualInvDuration = (customInvincibleTime >= 0f) ? customInvincibleTime : invincibleDuration;
        invincibleTimer = actualInvDuration;

        float actualHitStop = (hitStop >= 0f) ? hitStop : defaultHitStopDuration;
        if (actualHitStop > 0f)
        {
            HitStopManager.Play(actualHitStop);
        }

        bool isHeavyHit = (attackProperty == AttackProperty.GuardBreak || damage >= 3);

        // 武器指定エフェクトまたは自動スケール調整されたヒット火花を再生
        if (EffectManager.Instance != null)
        {
            EffectType effectToPlay = overrideEffectType ?? EffectType.HitSpark;
            Vector3 sparkPos = hitEffectPos.HasValue ? (Vector3)hitEffectPos.Value : transform.position;
            float sparkScale = isHeavyHit ? 1.4f : (damage <= 1 ? 0.75f : 1.0f);
            EffectManager.Instance.Play(effectToPlay, sparkPos, sparkScale, effectAngle, effectColor);
        }

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(isHeavyHit ? SoundType.HitHeavy : SoundType.HitLight);
        }

        PlayWhiteFlash();

        if (actualInvDuration >= 0.1f)
        {
            if (blinkCoroutine != null) StopCoroutine(blinkCoroutine);
            blinkCoroutine = StartCoroutine(BlinkRoutine(actualInvDuration));
        }

        transform.DOKill(complete: true);
        transform.DOShakePosition(0.08f, strength: shakeStrength, vibrato: 20).SetUpdate(true);

        if (currentHp <= 0)
        {
            Die();
        }

        return DamageResult.Hit;
    }

    // 被弾白フラッシュ演出
    protected virtual void PlayWhiteFlash()
    {
        if (sr == null) return;
        sr.DOKill();
        sr.color = Color.white;
        sr.DOColor(originalColor, 0.06f).SetUpdate(true);
    }

    // 無敵時間中のチカチカ点滅コルーチン
    protected virtual IEnumerator BlinkRoutine(float duration)
    {
        float timer = 0f;
        float interval = 0.06f;
        bool isFaded = false;

        yield return new WaitForSeconds(0.06f);
        timer += 0.06f;

        while (timer < duration)
        {
            isFaded = !isFaded;
            if (sr != null)
            {
                Color c = originalColor;
                c.a = isFaded ? 0.3f : 1f;
                sr.color = c;
            }
            yield return new WaitForSeconds(interval);
            timer += interval;
        }

        if (sr != null)
        {
            sr.color = originalColor;
        }
        blinkCoroutine = null;
    }

    // 打ち上げ・叩きつけの物理初速を適用（FlyingEnemy等の上書き対応）
    public virtual void ApplyLaunch(Vector2 velocity, float gravityStunDuration = 0.4f)
    {
        if (!CanBeLaunched || rb == null || currentHp <= 0) return;
        rb.linearVelocity = velocity;
    }

    // 死亡演出と回復ドロップ判定
    protected virtual void Die()
    {
        GameSessionData.EnemiesDefeated++;
        if (canDropItem && ItemDropManager.Instance != null)
        {
            ItemDropManager.Instance.TryDropFromEnemy(transform.position);
        }

        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.Play(EffectType.EnemyExplosion, transform.position, 1f);
        }
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.EnemyExplosion);
        }

        transform.DOScale(Vector3.zero, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            Destroy(gameObject);
        });
    }

    // 物理衝突時の接触ダメージ判定
    protected virtual void OnCollisionStay2D(Collision2D collision)
    {
        CheckPlayerContact(collision.gameObject);
    }

    // トリガー接触時の接触ダメージ判定
    protected virtual void OnTriggerStay2D(Collider2D other)
    {
        CheckPlayerContact(other.gameObject);
    }

    // プレイヤーへの接触ダメージ通知
    protected virtual void CheckPlayerContact(GameObject target)
    {
        var playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(contactDamage, transform.position, isContactDamage: true, allowJustEvade: AllowJustEvadeOnContact);
        }
    }
}