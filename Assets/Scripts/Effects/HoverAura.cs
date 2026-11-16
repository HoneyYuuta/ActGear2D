using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// バランス×バランス同名特化「空中ホバー」中に展開される体当たり攻撃オーラ。
/// 
/// 主な担当機能：
/// 1. ホバー中のみコライダーとオーラ表示を有効化する
/// 2. 接触した敵に一定間隔で微弱な削りダメージ（1ダメージ）を与える
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class HoverAura : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private float damageInterval = 0.35f; // 継続ヒット間隔（秒）

    private Collider2D col;
    private SpriteRenderer sr;
    private float hitTimer = 0f;

    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        col.enabled = false; // 普段はOFF

        sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = false;
    }

    void Update()
    {
        if (hitTimer > 0f) hitTimer -= Time.deltaTime;
    }

    /// <summary>
    /// ホバー開始時にオーラと当たり判定をONにする
    /// </summary>
    public void ActivateAura()
    {
        if (col != null) col.enabled = true;
        if (sr != null) sr.enabled = true;
        hitTimer = 0f;
    }

    /// <summary>
    /// ホバー終了時にオーラと判定をOFFにする
    /// </summary>
    public void DeactivateAura()
    {
        if (col != null) col.enabled = false;
        if (sr != null) sr.enabled = false;
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (hitTimer > 0f) return;

        // 触れた敵に微弱削りダメージ！
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, hitStop: 0.02f);
            hitTimer = damageInterval;
            return;
        }

        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStop: 0.02f);
            hitTimer = damageInterval;
        }
    }
}