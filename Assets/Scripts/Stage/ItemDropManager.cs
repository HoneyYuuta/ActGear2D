using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 雑魚敵撃破時の回復アイテム（小・大）確率ドロップを一元管理するマネージャークラス。
/// ステージに1つ配置しておくだけで、全EnemyBase継承敵からの自動ドロップが機能する。
/// =========================================================================================
/// </summary>
public class ItemDropManager : MonoBehaviour
{
    [Header("回復ドロッププレハブ")]
    [SerializeField] private GameObject smallHealPrefab;
    [SerializeField] private GameObject largeHealPrefab;

    [Header("ドロップ確率設定")]
    [Tooltip("敵撃破時に何かしらの回復アイテムを落とす確率（0〜1）")]
    [SerializeField][Range(0f, 1f)] private float dropChance = 0.35f;
    [Tooltip("ドロップ成功時に回復（大）になる確率（0〜1）")]
    [SerializeField][Range(0f, 1f)] private float largeHealRatio = 0.25f;

    public static ItemDropManager Instance { get; private set; }

    // シングルトン初期化
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    // 破棄時参照クリア
    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // 敵撃破座標から確率で回復アイテム（小または大）をドロップさせる
    public void TryDropFromEnemy(Vector3 spawnPos)
    {
        if (Random.value > dropChance) return;

        bool spawnLarge = (largeHealPrefab != null) && (smallHealPrefab == null || Random.value < largeHealRatio);
        GameObject prefab = spawnLarge ? largeHealPrefab : smallHealPrefab;
        if (prefab == null) return;

        GameObject obj = Instantiate(prefab, spawnPos, Quaternion.identity);
        var pickup = obj.GetComponent<HealPickup>();
        if (pickup != null)
        {
            pickup.LaunchAsDrop();
        }
    }
}