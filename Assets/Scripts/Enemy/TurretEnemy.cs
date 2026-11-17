using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 定位置に設置され、索敵範囲内のプレイヤーへEnemyBulletを発射する砲台敵クラス。
/// 
/// 主な担当機能：
/// 1. Kinematic物理による完全固定（押されず、カチ上げも無効）
/// 2. 索敵範囲（detectionRange）判定および壁遮蔽チェック（間に壁がある時は撃たない）
/// 3. 360°狙撃モードと水平射撃モードのインスペクター切り替え対応
/// 4. Sceneビューへの索敵範囲（黄色の円）ギズモ表示
/// =========================================================================================
/// </summary>
public class TurretEnemy : EnemyBase
{
    [Header("砲台索敵・射撃設定")]
    [SerializeField] private float detectionRange = 9.5f;
    [SerializeField] private float shootInterval = 2.0f;
    [SerializeField] private bool aimAtPlayer = true;
    [SerializeField] private LayerMask groundLayer;

    [Header("弾パーツ")]
    [SerializeField] private GameObject enemyBulletPrefab;
    [SerializeField] private Transform firePoint;

    private float shootTimer = 0f;
    private Transform playerTransform;

    public override bool CanBeLaunched => false;

    // 砲台用のKinematic固定とレイヤー初期化
    protected override void Awake()
    {
        base.Awake();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
        if (groundLayer == 0)
        {
            groundLayer = LayerMask.GetMask("Ground");
        }
    }

    // プレイヤー参照の取得
    protected override void Start()
    {
        base.Start();
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null) playerTransform = player.transform;
    }

    // 索敵・視線チェックおよび射撃タイマー更新
    protected override void Update()
    {
        base.Update();

        if (currentHp <= 0 || playerTransform == null) return;

        Vector3 spawnPos = firePoint != null ? firePoint.position : transform.position;
        float distance = Vector2.Distance(transform.position, playerTransform.position);

        // 索敵範囲内かつ壁に遮られていない時のみターゲットを捉える
        if (distance <= detectionRange && !IsBlockedByWall(spawnPos, playerTransform.position))
        {
            // プレイヤーの方を向く
            float dirX = (playerTransform.position.x >= transform.position.x) ? 1f : -1f;
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * dirX, transform.localScale.y, 1f);

            shootTimer -= Time.deltaTime;
            if (shootTimer <= 0f)
            {
                Shoot(spawnPos, dirX);
                shootTimer = shootInterval;
            }
        }
        else
        {
            // 見失っている間は即撃てるように少し手前で待機
            shootTimer = Mathf.Min(shootTimer, 0.4f);
        }
    }

    // 砲口とプレイヤーの間に壁があるかチェック
    private bool IsBlockedByWall(Vector3 fromPos, Vector3 toPos)
    {
        RaycastHit2D hit = Physics2D.Linecast(fromPos, toPos, groundLayer);
        return hit.collider != null;
    }

    // 敵弾の発射（撃ち主に自身を渡して逆探知カウンター対応）
    private void Shoot(Vector3 spawnPos, float dirX)
    {
        if (enemyBulletPrefab == null) return;

        Vector2 shootDir = aimAtPlayer
            ? ((Vector2)playerTransform.position - (Vector2)spawnPos).normalized
            : new Vector2(dirX, 0f);

        GameObject bulletObj = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.identity);
        var bullet = bulletObj.GetComponent<EnemyBullet>();
        if (bullet != null)
        {
            bullet.Launch(shootDir, transform);
        }
    }

    // Sceneビューでの索敵範囲（黄色の円）の可視化
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}