using System;
using System.Collections;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// プレイヤーのHP・被弾無敵・ノックバック・リスポーンを管理するクラス
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("HP設定")]
    [SerializeField] private int maxHp = 10;
    [SerializeField] private float invincibleDuration = 1.5f; // 被弾後の無敵時間（秒）
    [SerializeField] private Vector2 knockbackForce = new Vector2(5f, 6f); // のけぞり力

    private int currentHp;
    private bool isInvincible = false;
    private Vector3 spawnPosition; // スタート位置（リスポーン用）

    private PlayerMover mover;
    private SpriteRenderer[] allRenderers; // 点滅させる全身のスプライト

    // 将来UIを作る時に繋ぐイベント
    public event Action<int, int> OnHpChanged; // (現在HP, 最大HP)
    public event Action OnDied;

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;

    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        allRenderers = GetComponentsInChildren<SpriteRenderer>();
        currentHp = maxHp;
    }

    void Start()
    {
        spawnPosition = transform.position; // 開始位置を記録
        OnHpChanged?.Invoke(currentHp, maxHp);
    }

    /// <summary>
    /// ダメージを受ける処理
    /// </summary>
    public void TakeDamage(int damage, Vector2 hitSourcePos)
    {
        // 無敵時間中ならダメージ無効
        if (isInvincible || currentHp <= 0) return;

        currentHp -= damage;
        currentHp = Mathf.Max(0, currentHp);

        // 被弾ダメージ数を集計！
        GameSessionData.DamageTaken += damage;

        Debug.Log($"【プレイヤー被弾！】残りHP: {currentHp}/{maxHp}");
        OnHpChanged?.Invoke(currentHp, maxHp);

        // 被弾ヒットストップ（0.06秒）
        HitStopManager.Play(0.06f);

        // 死亡判定
        if (currentHp <= 0)
        {
            Die();
            return;
        }

        // ★ノックバック（敵の反対方向へ小さく跳ねる）
        if (mover != null)
        {
            float knockDir = (transform.position.x > hitSourcePos.x) ? 1f : -1f;
            Vector2 force = new Vector2(knockDir * knockbackForce.x, knockbackForce.y);
            mover.ApplyKnockback(force, 0.2f);
        }

        // ★チカチカ点滅する無敵時間を開始！
        StartCoroutine(InvincibilityRoutine());
    }

    /// <summary>
    /// 無敵時間のチカチカ点滅コルーチン
    /// </summary>
    private IEnumerator InvincibilityRoutine()
    {
        isInvincible = true;

        float timer = 0f;
        float blinkInterval = 0.08f;
        bool isVisible = true;

        while (timer < invincibleDuration)
        {
            isVisible = !isVisible;
            SetRenderersAlpha(isVisible ? 1f : 0.2f); // 半透明と不透明を繰り返す
            yield return new WaitForSeconds(blinkInterval);
            timer += blinkInterval;
        }

        // 無敵終了
        SetRenderersAlpha(1f);
        isInvincible = false;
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

        // 死亡演出：一瞬小さくなって消滅 ➔ 開始位置で復活！
        transform.DOScale(Vector3.zero, 0.2f).OnComplete(() =>
        {
            // 開始位置に戻して全回復
            transform.position = spawnPosition;
            currentHp = maxHp;
            transform.localScale = Vector3.one;
            OnHpChanged?.Invoke(currentHp, maxHp);
            StartCoroutine(InvincibilityRoutine()); // 復活時も少し無敵
        });
    }
}