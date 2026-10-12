using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class AttackHitbox : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float hitStopDuration = 0.08f; // 近接はしっかり止める！
    private Collider2D col;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        col.enabled = false;
    }

    public void SetDamage(int newDamage) => damage = newDamage;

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
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            // 近接ヒットストップ（0.08秒）を渡してダメージ！
            enemy.TakeDamage(damage, hitStopDuration);
        }
    }
}