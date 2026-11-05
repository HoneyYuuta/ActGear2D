using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーのHP管理・被弾無敵・リスポーン・接触ダメージ無効を統括するクラス。
/// 
/// 主な担当機能：
/// 1. HPの増減と死亡判定、HUDへの通知
/// 2. 被弾時のノックバックと点滅無敵時間
/// 3. ★ホバー中専用：敵との接触ダメージを完全無効化するプロパティ（IsContactDamageImmune）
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
    private SpriteRenderer[] allRenderers;
    private Coroutine invincibilityCoroutine;

    public event Action<int, int> OnHpChanged;
    public event Action OnDied;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public bool IsInvincible => isInvincible;

    // ★ホバー中など、敵との接触ダメージを完全無効化するフラグ！
    public bool IsContactDamageImmune { get; set; } = false;

    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        allRenderers = GetComponentsInChildren<SpriteRenderer>();
        currentHp = maxHp;
    }

    void Start()
    {
        spawnPosition = transform.position;
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    public void TakeDamage(int damage, Vector2 hitSourcePos, bool isContactDamage = false)
    {
        // ★ホバー中なら、敵との接触ダメージを完全無効化！
        if (isContactDamage && IsContactDamageImmune) return;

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

    // 既存のオーバーロード（後方互換）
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