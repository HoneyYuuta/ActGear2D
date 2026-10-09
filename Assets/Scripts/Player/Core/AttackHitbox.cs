using UnityEngine;

/// <summary>
/// 近接攻撃（剣・拳など）の汎用当たり判定
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class AttackHitbox : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    private Collider2D col;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        col.enabled = false; // 普段はOFF
    }

    public void SetDamage(int newDamage) => damage = newDamage;

    public void Activate()
    {
        col.enabled = false;
        col.enabled = true; // リフレッシュして瞬時にヒット検知
    }

    public void Deactivate()
    {
        if (col != null) col.enabled = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
        }
    }
}