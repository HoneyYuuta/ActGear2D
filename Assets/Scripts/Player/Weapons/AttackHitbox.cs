using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 近接攻撃（剣・拳）の当たり判定を制御するクラス。
/// EnemyBaseへダメージ・ヒットストップ・無敵無視・個別無敵時間・攻撃属性・プレイヤー座標を伝達。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class AttackHitbox : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float hitStopDuration = 0.08f;
    [SerializeField] private bool canCutBullets = false;

    private bool ignoreInvincible = false;
    private float customInvincibleTime = -1f;
    private AttackProperty attackProperty = AttackProperty.Normal;
    private Collider2D col;
    private Transform playerRoot;

    // コンポーネント初期化とプレイヤー本体座標の記憶
    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        col.enabled = false;

        var player = GetComponentInParent<PlayerController>();
        playerRoot = player != null ? player.transform : transform.root;
    }

    public void SetDamage(int newDamage) => damage = newDamage;
    public void SetCanCutBullets(bool enable) => canCutBullets = enable;
    public void SetIgnoreInvincible(bool enable) => ignoreInvincible = enable;
    public void SetCustomInvincibleTime(float duration) => customInvincibleTime = duration;
    public void SetAttackProperty(AttackProperty prop) => attackProperty = prop;

    // 判定有効化
    public void Activate()
    {
        col.enabled = false;
        col.enabled = true;
    }

    // 判定無効化
    public void Deactivate()
    {
        if (col != null) col.enabled = false;
    }

    // 敵および敵弾との接触判定
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null)
        {
            Vector2 sourcePos = playerRoot != null ? (Vector2)playerRoot.position : (Vector2)transform.position;
            Vector2 effectPos = other.ClosestPoint(transform.position);
            enemy.TakeDamage(damage, hitStopDuration, ignoreInvincible, customInvincibleTime, sourcePos, attackProperty, effectPos);
            return;
        }

        if (canCutBullets)
        {
            var bullet = other.GetComponent<EnemyBullet>();
            if (bullet != null)
            {
                Destroy(other.gameObject);
            }
        }
    }
}