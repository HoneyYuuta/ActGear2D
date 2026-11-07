using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤーのHP管理・被弾無敵・リスポーン・ジャスト見切り判定を統括。
/// 
/// 主な担当機能：
/// 1. HPの増減と死亡判定、HUDへの通知
/// 2. 被弾時のノックバックと点滅無敵時間
/// 3. ★最寄り敵サーチ（FindNearestEnemy）：
///    ボスを無条件優先するのではなく、距離計算で一番近い敵を特定してカウンター対象にする！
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

    private float justEvadeTimer = 0f;
    public bool IsJustEvadeActive => justEvadeTimer > 0f;

    public event Action<int, int> OnHpChanged;
    public event Action OnDied;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public bool IsInvincible => isInvincible;
    public bool IsContactDamageImmune { get; set; } = false;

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

    void Update()
    {
        if (justEvadeTimer > 0f)
        {
            justEvadeTimer -= Time.deltaTime;
        }
    }

    public void TriggerJustEvadeWindow(float duration = 0.18f)
    {
        justEvadeTimer = duration;
    }

    public void HandleIncomingBullet(EnemyBullet bullet, int damage, Vector2 hitPos)
    {
        if (IsJustEvadeActive)
        {
            Debug.Log("【見切り成功！】敵の弾をジャスト回避した！");
            Transform target = bullet.ShooterTransform != null ? bullet.ShooterTransform : bullet.transform;
            Destroy(bullet.gameObject);

            if (fighterCombat == null) fighterCombat = GetComponentInChildren<FighterCombat>();
            if (fighterCombat != null) fighterCombat.TriggerJustEvadeSuccess(target);

            justEvadeTimer = 0f;
            return;
        }

        TakeDamage(damage, hitPos);
        Destroy(bullet.gameObject);
    }

    public void TakeDamage(int damage, Vector2 hitSourcePos, bool isContactDamage = false)
    {
        if (isContactDamage && IsContactDamageImmune) return;

        // ステップ出始めならジャスト見切り成功！
        if (IsJustEvadeActive)
        {
            Debug.Log("【見切り成功！】敵の体当たりをジャスト回避した！");
            // ★超重要修正：目の前の一番近い敵を正確に取得！
            Transform target = FindNearestEnemy();

            if (fighterCombat == null) fighterCombat = GetComponentInChildren<FighterCombat>();
            if (fighterCombat != null) fighterCombat.TriggerJustEvadeSuccess(target);

            justEvadeTimer = 0f;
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

    /// <summary>
    /// ★距離計算で一番近い敵（サンドバッグ敵やボス）を正確に探す関数
    /// </summary>
    private Transform FindNearestEnemy()
    {
        Transform nearest = null;
        float minDistance = float.MaxValue;
        Vector3 myPos = transform.position;

        // 全ての敵（DummyEnemy）をチェック
        var enemies = FindObjectsByType<DummyEnemy>(FindObjectsSortMode.None);
        foreach (var e in enemies)
        {
            float dist = Vector3.Distance(myPos, e.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                nearest = e.transform;
            }
        }

        // ボスもチェック
        var boss = FindFirstObjectByType<SimpleBoss>();
        if (boss != null)
        {
            float dist = Vector3.Distance(myPos, boss.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                nearest = boss.transform;
            }
        }

        return nearest;
    }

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