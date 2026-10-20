using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのセミチャージで足元に展開される「弾消し火柱（ファイアウォール）」。
/// 
/// 主な担当機能：
/// 1. 指定時間（2.5秒）その場で燃え盛り、触れた敵に継続ダメージを与える
/// 2. ★敵の弾（EnemyBullet）だけを完全消滅させ、プレイヤーの弾は100%素通りさせる！
/// 3. 消える瞬間に小さくなって消滅する演出
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class FirePillar : MonoBehaviour
{
    [SerializeField] private float duration = 2.5f;
    [SerializeField] private int damagePerHit = 2;
    [SerializeField] private float damageInterval = 0.4f;

    private float timer = 0f;
    private float hitTimer = 0f;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        Vector3 targetScale = transform.localScale;
        transform.localScale = new Vector3(targetScale.x, 0f, targetScale.z);
        transform.DOScaleY(targetScale.y, 0.15f).SetEase(Ease.OutBack);
    }

    void Update()
    {
        timer += Time.deltaTime;
        hitTimer -= Time.deltaTime;

        if (timer >= duration)
        {
            transform.DOScaleY(0f, 0.15f).OnComplete(() => Destroy(gameObject));
            enabled = false;
        }
    }

    void OnTriggerStay2D(Collider2D other)
    {
        // 1. 敵への継続ダメージ
        if (hitTimer <= 0f)
        {
            var enemy = other.GetComponent<DummyEnemy>();
            if (enemy != null)
            {
                enemy.TakeDamage(damagePerHit, hitStop: 0.04f);
                hitTimer = damageInterval;
            }

            var boss = other.GetComponent<SimpleBoss>();
            if (boss != null)
            {
                boss.TakeDamage(damagePerHit, hitStop: 0.04f);
                hitTimer = damageInterval;
            }
        }

        // 2. ★超重要修正：【敵の弾（EnemyBullet）だけ】を消滅させる！
        // （プレイヤーの弾は一切邪魔されず、火柱を素通りして前へ飛びます！）
        var enemyBullet = other.GetComponent<EnemyBullet>();
        if (enemyBullet != null)
        {
            Debug.Log("【ファイアウォール！】火柱が敵の弾を燃やし尽くした！");
            Destroy(other.gameObject);
        }
    }
}