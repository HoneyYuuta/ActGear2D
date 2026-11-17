using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム内に存在するすべての敵キャラクター（雑魚敵・ボス・固定砲台など）の基底クラス。
/// 
/// 主な担当機能：
/// 1. HPの増減管理および被弾無敵タイマー制御
/// 2. 攻撃ヒット時の共通手応え演出（白フラッシュ・微振動・ヒットストップ）
/// 3. プレイヤーのソリッドコライダーとの物理押し合い自動無効化（すり抜けの保証）
/// 4. プレイヤーへの接触ダメージ判定（ソリッド・トリガー両対応）
/// 5. 撃破カウント自動加算および仮想メソッド（Die）による死亡演出の提供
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

    // プレイヤーのソリッドコライダーとの物理押し合いを自動無効化
    protected virtual void Start()
    {
        IgnorePlayerSolidCollision();
    }

    // 無敵タイマーの減算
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

    // 被弾ダメージ処理（customInvincibleTimeが指定されている場合はその秒数を無敵時間として適用）
    public virtual void TakeDamage(int damage, float hitStop = -1f, bool ignoreInvincible = false, float customInvincibleTime = -1f)
    {
        // 通常の小技は無敵時間中に弾かれるが、大技なら無敵時間を無視してヒット
        if (!ignoreInvincible && invincibleTimer > 0f) return;
        if (currentHp <= 0) return;

        currentHp -= damage;

        // 攻撃側から個別の無敵時間が指定されていればそれを適用、なければ敵本来の無敵時間を適用
        float actualInvDuration = (customInvincibleTime >= 0f) ? customInvincibleTime : invincibleDuration;
        invincibleTimer = actualInvDuration;

        // ヒットストップの適用
        float actualHitStop = (hitStop >= 0f) ? hitStop : defaultHitStopDuration;
        if (actualHitStop > 0f)
        {
            HitStopManager.Play(actualHitStop);
        }

        // 白フラッシュ演出
        PlayWhiteFlash();

        // 無敵時間が長い場合（フィニッシュや大技被弾時）のみチカチカ点滅コルーチンを開始
        if (actualInvDuration >= 0.1f)
        {
            if (blinkCoroutine != null) StopCoroutine(blinkCoroutine);
            blinkCoroutine = StartCoroutine(BlinkRoutine(actualInvDuration));
        }

        // 被弾微振動
        transform.DOKill(complete: true);
        transform.DOShakePosition(0.08f, strength: shakeStrength, vibrato: 20).SetUpdate(true);

        if (currentHp <= 0)
        {
            Die();
        }
    }

    // 被弾時の白フラッシュ演出
    protected virtual void PlayWhiteFlash()
    {
        if (sr == null) return;
        sr.DOKill();
        sr.color = Color.white;
        sr.DOColor(originalColor, 0.06f).SetUpdate(true);
    }

    // 無敵時間中のチカチカ点滅コルーチン（ボスの無敵時間を視覚化）
    protected virtual System.Collections.IEnumerator BlinkRoutine(float duration)
    {
        float timer = 0f;
        float interval = 0.06f; // 点滅の間隔（秒）
        bool isFaded = false;

        // 白フラッシュの余韻（0.06秒）を待ってから点滅開始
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

        // 無敵時間終了時に元の色・不透明度へ確実に復帰
        if (sr != null)
        {
            sr.color = originalColor;
        }
        blinkCoroutine = null;
    }

    // 死亡演出（撃破数加算と縮小消滅）
    protected virtual void Die()
    {
        GameSessionData.EnemiesDefeated++;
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
            playerHealth.TakeDamage(contactDamage, transform.position, isContactDamage: true);
        }
    }
}