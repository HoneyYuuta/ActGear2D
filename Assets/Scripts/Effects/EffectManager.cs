using System;
using System.Collections.Generic;
using UnityEngine;

// エフェクト種別
public enum EffectType
{
    HitSpark,       // ヒット火花
    ShieldDeflect,  // 盾弾き火花
    GuardBreak,     // 盾破壊
    EnemyExplosion, // 敵撃破爆発
    WallHit,        // 壁着弾
    SwordSlash,     // 剣の斬撃閃光
    BulletHit,      // 射撃の後方拡散火花
    KiExplosion     // 気功弾の粘り気爆発
}

[Serializable]
public class EffectPoolEntry
{
    public EffectType effectType;
    public GameObject prefab;
    [Tooltip("開始時にあらかじめ生成しておく数")]
    public int prewarmCount = 5;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム内の汎用パーティクルエフェクトを一元管理・再生するオブジェクトプール内蔵マネージャー。
/// 
/// 主な担当機能：
/// 1. EffectTypeごとのプレハブ登録および事前生成（Prewarm）
/// 2. Unscaled Time対応エフェクトの即時再生とプールからの貸し出し・返却管理
/// 3. プール不足時の自動拡張生成
/// =========================================================================================
/// </summary>
public class EffectManager : MonoBehaviour
{
    [Header("エフェクト登録リスト")]
    [SerializeField] private List<EffectPoolEntry> effectEntries = new List<EffectPoolEntry>();

    public static EffectManager Instance { get; private set; }

    private readonly Dictionary<EffectType, Queue<PooledEffect>> poolDict = new Dictionary<EffectType, Queue<PooledEffect>>();
    private readonly Dictionary<EffectType, GameObject> prefabDict = new Dictionary<EffectType, GameObject>();
    private readonly Dictionary<EffectType, Transform> containerDict = new Dictionary<EffectType, Transform>();

    // シングルトン初期化と各エフェクトプールの事前生成
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializePools();
    }

    // 破棄時のシングルトン参照クリア
    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // 登録されたすべてのエフェクトのプールを構築
    private void InitializePools()
    {
        foreach (var entry in effectEntries)
        {
            if (entry.prefab == null) continue;
            if (prefabDict.ContainsKey(entry.effectType)) continue;

            prefabDict[entry.effectType] = entry.prefab;
            poolDict[entry.effectType] = new Queue<PooledEffect>();

            GameObject container = new GameObject($"Pool_{entry.effectType}");
            container.transform.SetParent(transform);
            containerDict[entry.effectType] = container.transform;

            for (int i = 0; i < entry.prewarmCount; i++)
            {
                PooledEffect effect = CreateNewEffect(entry.effectType);
                effect.gameObject.SetActive(false);
                poolDict[entry.effectType].Enqueue(effect);
            }
        }
    }

    // エフェクトの新規インスタンス生成とPooledEffectセットアップ
    private PooledEffect CreateNewEffect(EffectType type)
    {
        GameObject prefab = prefabDict[type];
        Transform parent = containerDict[type];

        GameObject obj = Instantiate(prefab, parent);
        PooledEffect pooled = obj.GetComponent<PooledEffect>();
        if (pooled == null)
        {
            pooled = obj.AddComponent<PooledEffect>();
        }

        pooled.Initialize(type, this);
        return pooled;
    }

    // 指定した種別・座標・スケール・角度・色でエフェクトを再生
    public void Play(EffectType type, Vector3 position, float scale = 1f, float angle = 0f, Color? colorOverride = null)
    {
        if (!poolDict.ContainsKey(type)) return;

        Queue<PooledEffect> queue = poolDict[type];
        PooledEffect effect = (queue.Count > 0) ? queue.Dequeue() : CreateNewEffect(type);

        effect.Play(position, scale, angle, colorOverride);
    }

    // 再生が終わったエフェクトをプールへ返却
    public void ReturnToPool(EffectType type, PooledEffect effect)
    {
        if (effect == null || !poolDict.ContainsKey(type)) return;
        poolDict[type].Enqueue(effect);
    }
}