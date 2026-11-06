using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーのHP管理・被弾無敵・リスポーン・★ジャスト回避判定を統括するクラス。
/// 
/// 主な担当機能：
/// 1. HPの増減と死亡判定、HUDへの通知
/// 2. 被弾時のノックバックと点滅無敵時間
/// 3. ★ジャストステップ見切り判定：
///    ステップ開始0.1秒以内に「敵の弾」または「攻撃中の敵」が当たった場合、
///    ダメージを完全無効化し、FighterCombatのジャスト回避成立処理を起動する！
/// 4. 棒立ちの敵に対するカウンター暴発防止（棒立ちはすり抜けるだけ）
/// =========================================================================================
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("HP設定")]
    [SerializeField] private int maxHp = 10;
    [SerializeField] private float invincibleDuration = 1.5f;
    [SerializeField] private Vector2 knockbackForce = new Vector2(5f, 6f);

    private int currentHp;
    private bool isInvincible = false;
    private Vector3 spawnPosition;

    private PlayerMover mover;
    private FighterCombat fighterCombat;
    private SpriteRenderer[] allRenderers;
    private Coroutine invincibilityCoroutine;

    public event Action<int, int> OnHpChanged;
    public event Action OnDied;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public bool IsInvincible => isInvincible;

    public bool IsContactDamageImmune { get; set; } = false;

    // ★PlayerDashStateからステップ開始0.1秒間だけtrueにされるジャスト受付フラグ！
    public bool IsJustEvadeWindowActive { get; set; } = false;

    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        fighterCombat = GetComponentInChildren<FighterCombat>();
        allRenderers = GetComponentsInChildren<SpriteRenderer>();
        currentHp = maxHp;
    }

    void Start()
    {
        spawnPosition = transform.position;
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    /// <summary>
    /// ★敵の弾（EnemyBullet）が当たった時のジャスト判定処理
    /// </summary>
    public void HandleIncomingBullet(EnemyBullet bullet, int damage, Vector2 hitPos)
    {
        // ステップ開始0.1秒以内ならジャスト回避成立！！
        if (IsJustEvadeWindowActive)
        {
            Debug.Log("【見切り成功！】敵の弾をジャスト回避した！");
            Transform target = bullet.ShooterTransform != null ? bullet.ShooterTransform : bullet.transform;
            Destroy(bullet.gameObject); // 弾を消滅させる！

            // カウンターシーケンスを起動！
            if (fighterCombat == null) fighterCombat = GetComponentInChildren<FighterCombat>();
            if (fighterCombat != null)
            {
                fighterCombat.TriggerJustEvadeSuccess(target);
            }
            return;
        }

        // ジャストでなければ通常被弾
        TakeDamage(damage, hitPos);
        Destroy(bullet.gameObject);
    }

    /// <summary>
    /// 敵本体との接触ダメージ処理（棒立ちの敵でのカウンター暴発を防止！）
    /// </summary>
    public void TakeDamage(int damage, Vector2 hitSourcePos, bool isContactDamage = false)
    {
        if (isContactDamage && IsContactDamageImmune) return;

        // ★敵本体との接触時のジャスト回避判定
        if (isContactDamage && IsJustEvadeWindowActive)
        {
            // 相手がボスで、かつ攻撃行動中（ジャンプ踏みつけ中等）の場合のみジャスト回避成立！
            var boss = FindFirstObjectByType<SimpleBoss>();
            if (boss != null && boss.IsAttackingAction)
            {
                Debug.Log("【見切り成功！】ボスの突進攻撃をジャスト回避した！");
                if (fighterCombat == null) fighterCombat = GetComponentInChildren<FighterCombat>();
                if (fighterCombat != null)
                {
                    fighterCombat.TriggerJustEvadeSuccess(boss.transform);
                }
                return;
            }

            // ★棒立ち敵ならジャスト回避は発動させず、単にすり抜ける（ノーダメージ）
            return;
        }

        if (isInvincible || currentHp <= 0) return;

        currentHp -= damage;
        currentHp = Mathf.Max(0, currentHp);
        GameSessionData.DamageTaken += damage;
        OnHpChanged?.Invoke(currentHp, maxHp);

        HitStopManager.Play(0.06f);

        if (currentHp <= 0)
        {
            Die();
            return;
        }

        if (mover != null)
        {
            float knockDir = (transform.position.x > hitSourcePos.x) ? 1f : -1f;
            Vector2 force = new Vector2(knockDir * knockbackForce.x, knockbackForce.y);
            mover.ApplyKnockback(force, 0.2f);
        }

        TriggerInvincible(invincibleDuration);
    }

    public void TakeDamage(int damage, Vector2 hitSourcePos) => TakeDamage(damage, hitSourcePos, false);

    public void TriggerInvincible(float duration)
    {
        if (invincibilityCoroutine != null) StopCoroutine(invincibilityCoroutine);
        invincibilityCoroutine = StartCoroutine(InvincibilityRoutine(duration));
    }

    private IEnumerator InvincibilityRoutine(float duration)
    {
        isInvincible = true;

        float timer = 0f;
        float blinkInterval = 0.08f;
        bool isVisible = true;

        while (timer < duration)
        {
            isVisible = !isVisible;
            SetRenderersAlpha(isVisible ? 1f : 0.3f);
            yield return new WaitForSeconds(blinkInterval);
            timer += blinkInterval;
        }

        SetRenderersAlpha(1f);
        isInvincible = false;
        invincibilityCoroutine = null;
    }

    private void SetRenderersAlpha(float alpha)
    {
        if (allRenderers == null) return;
        foreach (var sr in allRenderers)
        {
            if (sr != null)
            {
                Color c = sr.color;
                sr.color = new Color(c.r, c.g, c.b, alpha);
            }
        }
    }

    private void Die()
    {
        OnDied?.Invoke();

        transform.DOScale(Vector3.zero, 0.2f).OnComplete(() =>
        {
            transform.position = spawnPosition;
            currentHp = maxHp;
            transform.localScale = Vector3.one;
            OnHpChanged?.Invoke(currentHp, maxHp);
            TriggerInvincible(invincibleDuration);
        });
    }
}