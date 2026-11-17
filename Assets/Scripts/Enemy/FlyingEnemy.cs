using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 空中をパトロール飛行し、プレイヤーを発見するとその場で静止して狙い撃つドローン敵クラス。
/// 
/// 主な担当機能：
/// 1. 無重力ホバー物理と初期位置基準の往復パトロール飛行（縦・横・斜め自由設定）
/// 2. 索敵範囲（detectionRange）＋ 壁遮蔽チェックによるプレイヤー発見判定
/// 3. 発見時の停止ホバリングおよびプレイヤーを狙ったEnemyBullet射撃
/// 4. Sceneビューへの索敵範囲（黄色の円）およびパトロールルート（水色の線）の可視化
/// =========================================================================================
/// </summary>
public class FlyingEnemy : EnemyBase
{
    [Header("飛行パトロール設定")]
    [SerializeField] private Vector2 patrolOffset = new Vector2(3.5f, 0f);
    [SerializeField] private float patrolSpeed = 2.0f;

    [Header("索敵・射撃設定")]
    [SerializeField] private float detectionRange = 9.5f;
    [SerializeField] private float shootInterval = 1.8f;
    [SerializeField] private LayerMask groundLayer;

    [Header("弾パーツ")]
    [SerializeField] private GameObject enemyBulletPrefab;
    [SerializeField] private Transform firePoint;

    private Vector3 startPos;
    private float patrolTimer = 0f;
    private float shootTimer = 0f;
    private Transform playerTransform;

    // 無重力設定とレイヤー初期化
    protected override void Awake()
    {
        base.Awake();
        if (rb != null)
        {
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
        if (groundLayer == 0)
        {
            groundLayer = LayerMask.GetMask("Ground");
        }
    }

    // 初期位置記憶とプレイヤー参照取得
    protected override void Start()
    {
        base.Start();
        startPos = transform.position;

        var player = FindAnyObjectByType<PlayerController>();
        if (player != null) playerTransform = player.transform;
    }

    // 索敵判定・停止狙撃・パトロール飛行の制御
    protected override void Update()
    {
        base.Update();

        if (currentHp <= 0) return;

        bool canSeePlayer = IsPlayerInSight();

        if (canSeePlayer)
        {
            // プレイヤー発見時：空気抵抗のように滑らかに停止してホバリング
            if (rb != null)
            {
                rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, Time.deltaTime * 8f);
            }

            // プレイヤーの方向を向く
            float dirX = (playerTransform.position.x >= transform.position.x) ? 1f : -1f;
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * dirX, transform.localScale.y, 1f);

            // 狙って弾を撃つ
            shootTimer -= Time.deltaTime;
            if (shootTimer <= 0f)
            {
                Shoot();
                shootTimer = shootInterval;
            }
        }
        else
        {
            // 発見していない時：初期位置を中心にパトロール往復移動
            shootTimer = Mathf.Min(shootTimer, 0.5f);

            if (rb != null && rb.linearVelocity.magnitude < 10f)
            {
                patrolTimer += Time.deltaTime * patrolSpeed;
                Vector3 targetPos = startPos + (Vector3)patrolOffset * Mathf.Sin(patrolTimer);
                Vector2 toTarget = (Vector2)(targetPos - transform.position);

                rb.linearVelocity = toTarget * 4f;

                if (Mathf.Abs(rb.linearVelocity.x) > 0.1f)
                {
                    float moveFacing = Mathf.Sign(rb.linearVelocity.x);
                    transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * moveFacing, transform.localScale.y, 1f);
                }
            }
        }
    }

    // 索敵範囲内かつ間に壁がないか判定
    private bool IsPlayerInSight()
    {
        if (playerTransform == null) return false;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        float dist = Vector2.Distance(transform.position, playerTransform.position);
        if (dist > detectionRange) return false;

        RaycastHit2D hit = Physics2D.Linecast(spawnPos, playerTransform.position, groundLayer);
        return hit.collider == null;
    }

    // プレイヤーを狙って弾を発射
    private void Shoot()
    {
        if (enemyBulletPrefab == null || playerTransform == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        Vector2 shootDir = ((Vector2)playerTransform.position - (Vector2)spawnPos).normalized;

        GameObject bulletObj = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.identity);
        var bullet = bulletObj.GetComponent<EnemyBullet>();
        if (bullet != null)
        {
            bullet.Launch(shootDir, transform);
        }
    }

    // Sceneビューでの索敵範囲（黄）とパトロール軌道（水色）の可視化
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);

        Vector3 center = Application.isPlaying ? startPos : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(center - (Vector3)patrolOffset, center + (Vector3)patrolOffset);
    }
}