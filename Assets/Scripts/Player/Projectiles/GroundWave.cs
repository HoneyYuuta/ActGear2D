using UnityEngine;

/// <summary>
/// 剣のLv3つよつよチャージで発生する地走り衝撃波
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class GroundWave : MonoBehaviour
{
    [SerializeField] private float speed = 15f;
    [SerializeField] private int damage = 6; // 超高火力！
    [SerializeField] private float lifeTime = 0.8f;

    private Vector2 moveDir;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    public void Launch(float direction)
    {
        moveDir = new Vector2(direction, 0f);
        transform.localScale = new Vector3(direction, 1f, 1f);
        Destroy(gameObject, lifeTime);
    }

    void Update()
    {
        transform.position += (Vector3)(moveDir * speed * Time.deltaTime);
    }

    // 衝撃波に触れたすべての敵へ盾貫通・無敵貫通ダメージを与える
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null)
        {
            Vector2 effectPos = other.ClosestPoint(transform.position);
            enemy.TakeDamage(damage, hitStop: 0.08f, ignoreInvincible: true, -1f, transform.position, AttackProperty.GuardBreak, effectPos);
        }
    }
}