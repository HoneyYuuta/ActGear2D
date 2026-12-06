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
    [SerializeField] private float aimLeadTime = 0.35f;
    [SerializeField] private bool aimAtPlayer = true;
    [SerializeField] private LayerMask groundLayer;

    [Header("弾パーツ・銃演出")]
    [SerializeField] private GameObject enemyBulletPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private EnemyGunController gunController;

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
        if (gunController == null)
        {
            gunController = GetComponentInChildren<EnemyGunController>();
        }
    }

    // プレイヤー参照の取得
    protected override void Start()
    {
        base.Start();
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null) playerTransform = player.transform;
    }

    // 索敵・視線チェックおよび銃追従〜突き出し〜発射サイクル制御
    protected override void Update()
    {
        base.Update();

        if (currentHp <= 0 || playerTransform == null) return;

        Vector3 pivotPos = (gunController != null) ? gunController.PivotTransform.position : (firePoint != null ? firePoint.position : transform.position);
        float distance = Vector2.Distance(transform.position, playerTransform.position);

        // 索敵範囲内かつ壁に遮られていない時のみターゲットを捉える
        if (distance <= detectionRange && !IsBlockedByWall(pivotPos, playerTransform.position))
        {
            // 本体をプレイヤーの左右方向へ反転
            float dirX = (playerTransform.position.x >= transform.position.x) ? 1f : -1f;
            transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * dirX, transform.localScale.y, 1f);

            Vector2 aimDir = aimAtPlayer
                ? ((Vector2)playerTransform.position - (Vector2)pivotPos).normalized
                : new Vector2(dirX, 0f);

            // 範囲内は常にプレイヤー（または水平）へ銃を向けて追従
            if (gunController != null)
            {
                gunController.TrackTarget(aimDir);
            }

            shootTimer -= Time.deltaTime;

            // 発射前の構えタイミングに入ったら銃を突き出す
            if (gunController != null && shootTimer <= aimLeadTime)
            {
                gunController.ThrustOut();
            }

            if (shootTimer <= 0f)
            {
                Shoot(pivotPos, dirX);
                if (gunController != null) gunController.PlayShootRecoilAndRetract();
                shootTimer = shootInterval;
            }
        }
        else
        {
            // 見失っている間は銃を引いて真横へ戻し、再発見後すぐ構えられる待機時間で待つ
            if (gunController != null) gunController.RetractToIdle();
            shootTimer = Mathf.Clamp(shootTimer, aimLeadTime + 0.1f, aimLeadTime + 0.25f);
        }
    }

    // 砲口とプレイヤーの間に壁があるかチェック
    private bool IsBlockedByWall(Vector3 fromPos, Vector3 toPos)
    {
        RaycastHit2D hit = Physics2D.Linecast(fromPos, toPos, groundLayer);
        return hit.collider != null;
    }

    // 敵弾の発射（銃口と銃向きを反映し、逆探知カウンター対応）
    private void Shoot(Vector3 fallbackOrigin, float dirX)
    {
        if (enemyBulletPrefab == null) return;

        Vector3 spawnPos = (gunController != null)
            ? gunController.FirePoint.position
            : (firePoint != null ? firePoint.position : fallbackOrigin);

        Vector2 shootDir;
        if (gunController != null)
        {
            shootDir = gunController.GetFireDirection();
        }
        else
        {
            shootDir = aimAtPlayer
                ? ((Vector2)playerTransform.position - (Vector2)spawnPos).normalized
                : new Vector2(dirX, 0f);
        }

        GameObject bulletObj = Instantiate(enemyBulletPrefab, spawnPos, Quaternion.identity);
        var bullet = bulletObj.GetComponent<EnemyBullet>();
        if (bullet != null)
        {
            bullet.Launch(shootDir, transform);
        }

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.EnemyShoot);
        }
    }

    // Sceneビューでの索敵範囲（黄色の円）の可視化
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
    }
}