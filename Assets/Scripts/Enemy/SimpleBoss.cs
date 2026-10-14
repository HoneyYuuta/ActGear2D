using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// 仮のボスエネミー
/// （HP20・大ジャンプ・弾発射・撃破時クリア通知）
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class SimpleBoss : MonoBehaviour
{
    [Header("ボスステータス")]
    [SerializeField] private int maxHp = 20;
    [SerializeField] private float actionInterval = 2.5f;   // 行動間隔（秒）

    [Header("攻撃用パーツ")]
    [SerializeField] private GameObject bulletPrefab;        // 撃ってくる弾
    [SerializeField] private Transform firePoint;

    private int currentHp;
    private bool isActivated = false;
    private float actionTimer = 0f;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Color originalColor;
    private Transform playerTransform;

    // ボス撃破イベント
    public static event Action OnBossDefeated;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        currentHp = maxHp;

        rb.constraints = RigidbodyConstraints2D.FreezeRotation; // 回転防止
    }

    void Start()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null) playerTransform = player.transform;
    }

    /// <summary>
    /// ボス部屋突入時に呼ばれて行動開始
    /// </summary>
    public void ActivateBoss()
    {
        isActivated = true;
        actionTimer = 1.0f; // 1秒後に最初の行動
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

        // 常にプレイヤーの方向を向く
        if (playerTransform != null)
        {
            float dir = (playerTransform.position.x > transform.position.x) ? 1f : -1f;
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * dir, transform.localScale.y, 1f);
        }
    }

    private void DecideAction()
    {
        // ランダムで「ジャンプ踏みつけ」か「弾発射」
        if (UnityEngine.Random.value > 0.5f)
        {
            JumpAttack();
        }
        else
        {
            ShootAttack();
        }
    }

    /// <summary>
    /// プレイヤーに向かって大ジャンプ！
    /// </summary>
    private void JumpAttack()
    {
        if (playerTransform == null) return;

        float dir = (playerTransform.position.x > transform.position.x) ? 1f : -1f;
        rb.linearVelocity = new Vector2(dir * 5f, 12f);
    }

    /// <summary>
    /// 弾を発射！
    /// </summary>
    private void ShootAttack()
    {
        if (bulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        GameObject b = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);

        var bullet = b.GetComponent<ArmorBullet>();
        if (bullet != null && playerTransform != null)
        {
            Vector2 dir = (playerTransform.position - spawnPos).normalized;
            bullet.Launch(dir);
        }
    }

    public void TakeDamage(int damage, float hitStop = 0.08f)
    {
        if (!isActivated || currentHp <= 0) return;

        currentHp -= damage;
        HitStopManager.Play(hitStop);

        // 白フラッシュ
        sr.DOKill();
        sr.color = Color.white;
        sr.DOColor(originalColor, 0.06f).SetUpdate(true);

        // 微小振動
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

        // 撃破演出：激しく点滅して縮んで消滅！
        Sequence dieSeq = DOTween.Sequence();
        dieSeq.Append(sr.DOColor(Color.white, 0.1f))
              .Append(sr.DOColor(Color.red, 0.1f))
              .Append(transform.DOScale(Vector3.zero, 0.5f).SetEase(Ease.InBack))
              .OnComplete(() => Destroy(gameObject));
    }

    // 攻撃の当たり判定を受け取る
    void OnTriggerEnter2D(Collider2D other)
    {
        // プレイヤーの攻撃（SwordHitboxや拳、弾）に当たったらダメージ！
    }
}