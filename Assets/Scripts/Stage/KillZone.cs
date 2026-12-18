using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ステージの奈落などに配置し、落下したプレイヤーを即死させ、落下した敵を破棄するギミック。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class KillZone : MonoBehaviour
{
    private Collider2D col;

    // トリガー設定
    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
    }

    // プレイヤー落下時は即死、敵落下時は掃除破棄
    void OnTriggerEnter2D(Collider2D other)
    {
        var playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.DieInstant();
            return;
        }

        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null)
        {
            Destroy(enemy.gameObject);
        }
    }

    // Sceneビュー上で赤い半透明領域として範囲を可視化
    void OnDrawGizmos()
    {
        if (col == null) col = GetComponent<Collider2D>();
        if (col == null) return;

        Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.25f);
        Gizmos.DrawCube(col.bounds.center, col.bounds.size);
        Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.85f);
        Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
    }
}