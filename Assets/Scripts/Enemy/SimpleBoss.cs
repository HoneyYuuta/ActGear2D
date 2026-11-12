using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 1面ボスの行動・被弾・接触ダメージ・撃破演出を管理するクラス。
/// 
/// 主な担当機能：
/// 1. プレイヤーへの大ジャンプ踏みつけおよび敵専用弾の発射
/// 2. プレイヤーとの物理押し合い自動無効化（地面には立ちつつ、プレイヤーによる押し出しを防止）
/// 3. 接触ダメージ判定（ソリッド・トリガー両対応）
/// 4. 弾発射時の撃ち主情報の付与
/// 5. 被弾時の演出およびボス撃破通知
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
    [SerializeField] private int contactDamage = 3;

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
    public int ContactDamage => contactDamage;

    // ボスが現在攻撃行動中かどうかの判定（空中にいる時は踏みつけ攻撃とみなす）
    public bool IsAttackingAction => Mathf.Abs(rb.linearVelocity.y) > 0.5f;

    // コンポーネント参照の取得と初期化
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        currentHp = maxHp;

        rb.constraints = RigidbodyConstraints2D.FreezeRotation;
    }

    // プレイヤー参照取得と押し合い無効化の設定
    void Start()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            playerTransform = player.transform;
            IgnorePlayerSolidCollision(player.gameObject);
        }
    }

    // プレイヤーのソリッドコライダーとの物理押し合いを無効化する
    private void IgnorePlayerSolidCollision(GameObject playerObj)
    {
        var playerCols = playerObj.GetComponentsInChildren<Collider2D>();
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

    // ボスの戦闘行動開始
    public void ActivateBoss()
    {
        isActivated = true;
        actionTimer = 1.0f;
    }

    // 行動AIループとプレイヤー追従向き制御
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

    // 行動のランダム選択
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

    // 大ジャンプ踏みつけ攻撃
    private void JumpAttack()
    {
        if (playerTransform == null) return;
        float dir = (playerTransform.position.x > transform.position.x) ? 1f : -1f;
        rb.linearVelocity = new Vector2(dir * 5f, 12f);
    }

    // 敵弾発射攻撃
    private void ShootAttack()
    {
        if (enemyBulletPrefab == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        GameObject b = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.identity);

        var bullet = b.GetComponent<EnemyBullet>();
        if (bullet != null && playerTransform != null)
        {
            Vector2 dir = (playerTransform.position - spawnPos).normalized;
            bullet.Launch(dir, transform);
        }
    }

    // 被弾ダメージ処理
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

        if (currentHp <= 0)
        {
            Die();
        }
    }

    // 撃破演出と消滅
    private void Die()
    {
        isActivated = false;
        rb.linearVelocity = Vector2.zero;

        OnBossDefeated?.Invoke();

        Sequence dieSeq = DOTween.Sequence();
        dieSeq.Append(sr.DOColor(Color.white, 0.1f))
              .Append(sr.DOColor(Color.red, 0.1f))
              .Append(transform.DOScale(Vector3.zero, 0.5f).SetEase(Ease.InBack))
              .OnComplete(() => Destroy(gameObject));
    }

    // 物理衝突時の接触ダメージ判定
    void OnCollisionStay2D(Collision2D collision)
    {
        CheckPlayerContact(collision.gameObject);
    }

    // トリガー接触時の接触ダメージ判定
    void OnTriggerStay2D(Collider2D other)
    {
        CheckPlayerContact(other.gameObject);
    }

    // プレイヤーへの接触ダメージ通知
    private void CheckPlayerContact(GameObject target)
    {
        var playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(contactDamage, transform.position, isContactDamage: true);
        }
    }
}