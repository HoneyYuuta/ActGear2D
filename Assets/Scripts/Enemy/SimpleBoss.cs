using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 1面ボスの行動・被弾・撃破演出を管理するクラス。
/// 
/// 主な担当機能：
/// 1. プレイヤーへの大ジャンプ踏みつけ ＆ 敵専用弾（EnemyBullet）の発射
/// 2. ★撃ち主情報の付与：弾を発射する際、自分自身（transform）を弾に渡す
/// 3. ★攻撃行動フラグ（IsAttackingAction）：空中にいる時や弾発射時は攻撃中とみなし、ジャスト回避の対象にする
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class SimpleBoss : MonoBehaviour
{
    [Header("ボスステータス")]
    [SerializeField] private int maxHp = 20;
    [SerializeField] private float actionInterval = 2.5f;

    [Header("攻撃用パーツ")]
    [SerializeField] private GameObject enemyBulletPrefab;
    [SerializeField] private Transform firePoint;

    private int currentHp;
    private bool isActivated = false;
    private float actionTimer = 0f;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Color originalColor;
    private Transform playerTransform;

    public static event Action OnBossDefeated;

    /// <summary>
    /// ★ボスが現在攻撃行動中かどうか（ジャスト回避の対象判定用：空中にいる時は踏みつけ攻撃中とみなす）
    /// </summary>
    public bool IsAttackingAction => Mathf.Abs(rb.linearVelocity.y) > 0.5f;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        currentHp = maxHp;

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
    }

    void Start()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) playerTransform = player.transform;
    }

    public void ActivateBoss()
    {
        isActivated = true;
        actionTimer = 1.0f;
        Debug.Log("【BOSS WARNING!】ボスが戦闘態勢に入りました！");
    }

    void Update()
    {
        if (!isActivated || currentHp <= 0) return;

        actionTimer -= Time.deltaTime;
        if (actionTimer <= 0f)
        {
            DecideAction();
            actionTimer = actionInterval;
        }

        if (playerTransform != null)
        {
            float dir = (playerTransform.position.x > transform.position.x) ? 1f : -1f;
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * dir, transform.localScale.y, 1f);
        }
    }

    private void DecideAction()
    {
        if (UnityEngine.Random.value > 0.5f)
        {
            JumpAttack();
        }
        else
        {
            ShootAttack();
        }
    }

    private void JumpAttack()
    {
        if (playerTransform == null) return;
        float dir = (playerTransform.position.x > transform.position.x) ? 1f : -1f;
        rb.linearVelocity = new Vector2(dir * 5f, 12f);
    }

    private void ShootAttack()
    {
        if (enemyBulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        GameObject b = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.identity);

        var bullet = b.GetComponent<EnemyBullet>();
        if (bullet != null && playerTransform != null)
        {
            Vector2 dir = (playerTransform.position - spawnPos).normalized;
            // ★弾に自分自身（transform）を渡す！
            bullet.Launch(dir, this.transform);
        }
    }

    public void TakeDamage(int damage, float hitStop = 0.08f)
    {
        if (!isActivated || currentHp <= 0) return;

        currentHp -= damage;
        HitStopManager.Play(hitStop);

        sr.DOKill();
        sr.color = Color.white;
        sr.DOColor(originalColor, 0.06f).SetUpdate(true);

        transform.DOKill(complete: true);
        transform.DOShakePosition(0.08f, 0.2f, 20).SetUpdate(true);

        Debug.Log($"【ボス被弾！】残りHP: {currentHp}/{maxHp}");

        if (currentHp <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        isActivated = false;
        rb.linearVelocity = Vector2.zero;

        Debug.Log("【ボス撃破！！！】");
        OnBossDefeated?.Invoke();

        Sequence dieSeq = DOTween.Sequence();
        dieSeq.Append(sr.DOColor(Color.white, 0.1f))
              .Append(sr.DOColor(Color.red, 0.1f))
              .Append(transform.DOScale(Vector3.zero, 0.5f).SetEase(Ease.InBack))
              .OnComplete(() => Destroy(gameObject));
    }
}