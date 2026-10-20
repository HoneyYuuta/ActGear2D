using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーのHP管理・被弾リアクション・無敵時間・リスポーンを統括するクラス。
/// 
/// 主な担当機能：
/// 1. HPの増減と死亡判定、HUDへの通知イベント発行
/// 2. 被弾時のノックバック・ヒットストップ・点滅無敵時間
/// 3. ★技による一時無敵付与（TriggerInvincible）：突進技や回避技で無敵状態にする
/// 4. 落下やHPゼロ時のリスポーン（初期位置復帰）処理
/// =========================================================================================
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("HP設定")]
    [SerializeField] private int maxHp = 10;
    [SerializeField] private float invincibleDuration = 1.5f; // 被弾後の無敵時間（秒）
    [SerializeField] private Vector2 knockbackForce = new Vector2(5f, 6f); // のけぞり力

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

    /// <summary>
    /// ダメージを受ける処理（無敵時間中は完全にガードする）
    /// </summary>
    public void TakeDamage(int damage, Vector2 hitSourcePos)
    {
        if (isInvincible || currentHp <= 0) return;

        currentHp -= damage;
        currentHp = Mathf.Max(0, currentHp);

        // リザルト集計用
        GameSessionData.DamageTaken += damage;

        Debug.Log($"【プレイヤー被弾！】残りHP: {currentHp}/{maxHp}");
        OnHpChanged?.Invoke(currentHp, maxHp);

        HitStopManager.Play(0.06f);

        if (currentHp <= 0)
        {
            Die();
            return;
        }

        // ノックバック
        if (mover != null)
        {
            float knockDir = (transform.position.x > hitSourcePos.x) ? 1f : -1f;
            Vector2 force = new Vector2(knockDir * knockbackForce.x, knockbackForce.y);
            mover.ApplyKnockback(force, 0.2f);
        }

        // 被弾後の点滅無敵
        TriggerInvincible(invincibleDuration);
    }

    /// <summary>
    /// ★突進技や回避技から呼ばれ、指定秒数だけ完全無敵状態にする関数
    /// </summary>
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
            SetRenderersAlpha(isVisible ? 1f : 0.3f); // 半透明点滅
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
        Debug.Log("【プレイヤー死亡！】リスポーンします。");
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