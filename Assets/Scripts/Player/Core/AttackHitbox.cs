using UnityEngine;

/// <summary>
/// 近接攻撃の当たり判定（敵の弾消し対応版）
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class AttackHitbox : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float hitStopDuration = 0.08f;
    [SerializeField] private bool canCutBullets = false; // ★弾を切り落とせるか

    private Collider2D col;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        col.enabled = false;
    }

    public void SetDamage(int newDamage) => damage = newDamage;
    public void SetCanCutBullets(bool enable) => canCutBullets = enable;

    public void Activate()
    {
        col.enabled = false;
        col.enabled = true;
    }

    public void Deactivate()
    {
        if (col != null) col.enabled = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // 1. 敵へのダメージ
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, hitStopDuration);
            return;
        }

        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStopDuration);
            return;
        }

        // 2. ★敵の弾を切り落とす！（弾消し機能）
        if (canCutBullets)
        {
            var bullet = other.GetComponent<ArmorBullet>();
            if (bullet != null)
            {
                Debug.Log("【見切り！】敵の弾を真っ二つに切り落とした！");
                Destroy(other.gameObject); // 弾を消滅させる！
            }
        }
    }
}