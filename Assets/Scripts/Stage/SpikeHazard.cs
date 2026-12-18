using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ステージに配置したトゲタイルマップや単体トゲのダメージ判定を行うクラス。
/// インスペクター設定により「大ダメージ＋ノックバック無敵」と「即死」の切り替えが可能。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class SpikeHazard : MonoBehaviour
{
    [Header("トゲダメージ設定")]
    [Tooltip("ONにすると触れた瞬間に即死、OFFにすると大ダメージ＋ノックバック無敵")]
    [SerializeField] private bool isInstantKill = false;
    [Tooltip("大ダメージモード時のダメージ量（最大HP32基準）")]
    [SerializeField] private int damage = 8;

    // トリガー接触時のトゲ判定
    void OnTriggerStay2D(Collider2D other)
    {
        ApplySpikeHit(other.gameObject, other.ClosestPoint(transform.position));
    }

    // 物理衝突時のトゲ判定
    void OnCollisionStay2D(Collision2D collision)
    {
        Vector2 contactPos = (collision.contactCount > 0) ? collision.GetContact(0).point : (Vector2)transform.position;
        ApplySpikeHit(collision.gameObject, contactPos);
    }

    // プレイヤーへトゲの即死または大ダメージを適用
    private void ApplySpikeHit(GameObject target, Vector2 hitPos)
    {
        var playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth == null || playerHealth.IsDead) return;

        if (isInstantKill)
        {
            playerHealth.DieInstant();
        }
        else
        {
            playerHealth.TakeDamage(damage, hitPos, isContactDamage: false, allowJustEvade: false);
        }
    }
}