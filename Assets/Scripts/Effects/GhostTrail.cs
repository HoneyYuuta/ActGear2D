using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// プレイヤーにアタッチして残像を自動生成するクラス（オブジェクトプール内蔵）
/// </summary>
[RequireComponent(typeof(PlayerController))] // ← PlayerController を必須にする
[RequireComponent(typeof(SpriteRenderer))]
public class GhostTrail : MonoBehaviour
{
    [Header("残像設定")]
    [SerializeField] private float spawnInterval = 0.04f;      // 残像が出る間隔（秒）
    [SerializeField] private float ghostDuration = 0.25f;      // 残像が消えるまでの時間
    [SerializeField] private Color defaultTrailColor = new Color(0.2f, 0.6f, 1f, 0.6f); // 半透明シアン

    private PlayerController player; // ← PlayerController を参照
    private SpriteRenderer playerSr;
    private float spawnTimer;

    // オブジェクトプール
    private readonly Queue<GhostInstance> pool = new Queue<GhostInstance>();
    private Transform poolContainer;

    // 将来ギアシステムから色を変えられるように公開
    public Color CurrentTrailColor { get; set; }

    void Awake()
    {
        player = GetComponent<PlayerController>();
        playerSr = GetComponent<SpriteRenderer>();
        CurrentTrailColor = defaultTrailColor;

        // ヒエラルキー整理用の親オブジェクト
        GameObject containerObj = new GameObject($"{gameObject.name}_GhostPool");
        poolContainer = containerObj.transform;
    }

    void Update()
    {
        // ★PlayerController の ShouldEmitTrail をチェック！
        if (player.ShouldEmitTrail)
        {
            spawnTimer -= Time.deltaTime;
            if (spawnTimer <= 0f)
            {
                SpawnGhost();
                spawnTimer = spawnInterval;
            }
        }
        else
        {
            spawnTimer = 0f;
        }
    }

    private void SpawnGhost()
    {
        if (playerSr.sprite == null) return;

        GhostInstance ghost = GetGhostFromPool();

        // プレイヤーの姿をコピーして残像化
        ghost.Activate(
            playerSr.sprite,
            transform.position,
            transform.rotation,
            transform.localScale,
            CurrentTrailColor,
            playerSr.material,
            playerSr.sortingOrder - 1, // プレイヤーの少し背後に表示
            ghostDuration,
            ReturnToPool
        );
    }

    private GhostInstance GetGhostFromPool()
    {
        if (pool.Count > 0)
        {
            return pool.Dequeue();
        }

        GameObject ghostObj = new GameObject("Ghost");
        ghostObj.transform.SetParent(poolContainer);
        return ghostObj.AddComponent<GhostInstance>();
    }

    private void ReturnToPool(GhostInstance ghost)
    {
        pool.Enqueue(ghost);
    }
}