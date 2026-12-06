using System;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 1面ボスの行動AI・弾発射・撃破演出を管理するクラス。
/// EnemyBaseを継承し、被弾・接触処理を共通化しつつボス固有の戦闘ルーチンに特化。
/// 
/// 主な担当機能：
/// 1. プレイヤーへの大ジャンプ踏みつけおよび敵専用弾の発射AI
/// 2. プレイヤー位置に応じた自機の向き制御
/// 3. ボス撃破時の特別演出（赤フラッシュ・クリア通知イベント発行）
/// =========================================================================================
/// </summary>
public class SimpleBoss : EnemyBase
{
    [Header("ボス固有設定")]
    [SerializeField] private float actionInterval = 2.5f;

    [Header("攻撃用パーツ")]
    [SerializeField] private GameObject enemyBulletPrefab;
    [SerializeField] private Transform firePoint;

    private bool isActivated = false;
    private float actionTimer = 0f;
    private Transform playerTransform;

    public static event Action OnBossDefeated;

    public override bool CanBeLaunched => false;

    // ボスが現在攻撃行動中かどうかの判定（空中にいる時は踏みつけ攻撃とみなす）
    public bool IsAttackingAction => rb != null && Mathf.Abs(rb.linearVelocity.y) > 0.5f;

    // ボス固有の初期化
    protected override void Awake()
    {
        base.Awake();
        if (rb != null)
        {
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
        }
    }

    // プレイヤー参照取得
    protected override void Start()
    {
        base.Start();
        var player = FindAnyObjectByType<PlayerController>();
        if (player != null)
        {
            playerTransform = player.transform;
        }
    }

    // ボスの戦闘行動開始
    public void ActivateBoss()
    {
        isActivated = true;
        actionTimer = 1.0f;
    }

    // 行動AIループとプレイヤー追従向き制御
    protected override void Update()
    {
        base.Update();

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
        if (playerTransform == null || rb == null) return;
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

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.EnemyShoot);
        }
    }

    // ボス専用の死亡演出（赤フラッシュ ➔ 縮小消滅 ➔ クリア通知）
    protected override void Die()
    {
        isActivated = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        OnBossDefeated?.Invoke();

        if (EffectManager.Instance != null)
        {
            EffectManager.Instance.Play(EffectType.EnemyExplosion, transform.position, 1.8f);
        }
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.EnemyExplosion);
        }

        if (sr != null)
        {
            Sequence dieSeq = DOTween.Sequence();
            dieSeq.Append(sr.DOColor(Color.white, 0.1f))
                  .Append(sr.DOColor(Color.red, 0.1f))
                  .Append(transform.DOScale(Vector3.zero, 0.5f).SetEase(Ease.InBack))
                  .OnComplete(() => Destroy(gameObject));
        }
        else
        {
            Destroy(gameObject);
        }
    }
}