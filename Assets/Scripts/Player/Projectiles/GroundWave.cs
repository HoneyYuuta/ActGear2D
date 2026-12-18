using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 剣のLv3チャージやファイターのセミチャージ叩きつけで発生する地走り衝撃波クラス。
/// 
/// 主な担当機能：
/// 1. 水平方向への直進および寿命による自動消滅
/// 2. 呼び出し元からのダメージ・速度・射程（寿命）・スケール・色のカスタマイズ対応
/// 3. 同一の敵への多段ヒット防止および盾破壊・無敵貫通ダメージの適用
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class GroundWave : MonoBehaviour
{
    [SerializeField] private float speed = 15f;
    [SerializeField] private int damage = 6;
    [SerializeField] private float lifeTime = 0.8f;

    private Vector2 moveDir;
    private readonly HashSet<EnemyBase> hitEnemies = new HashSet<EnemyBase>();
    private Color? hitEffectColor = null;

    // トリガー・Kinematic初期化
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    // 基本発射（剣Lv3用：プレハブ既定値で発射）
    public void Launch(float direction)
    {
        hitEffectColor = null;
        moveDir = new Vector2(Mathf.Sign(direction), 0f);
        transform.localScale = new Vector3(Mathf.Abs(transform.localScale.x) * Mathf.Sign(direction), transform.localScale.y, 1f);
        Destroy(gameObject, lifeTime);
    }

    // カスタムパラメータ発射（ファイターセミチャ用：短射程・サイズ・色を指定可能）
    public void LaunchCustom(float direction, int customDamage, float customSpeed, float customLifeTime, Vector3 customScale, Color? customColor = null)
    {
        damage = customDamage;
        speed = customSpeed;
        lifeTime = customLifeTime;
        hitEffectColor = customColor;
        moveDir = new Vector2(Mathf.Sign(direction), 0f);

        transform.localScale = new Vector3(Mathf.Abs(customScale.x) * Mathf.Sign(direction), customScale.y, customScale.z);

        if (customColor.HasValue)
        {
            var sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = customColor.Value;
        }

        Destroy(gameObject, lifeTime);
    }

    // 水平直進移動
    void Update()
    {
        transform.position += (Vector3)(moveDir * speed * Time.deltaTime);
    }

    // 衝撃波に触れたすべての敵へ盾破壊・無敵貫通ダメージを1回ずつ与える
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<EnemyBase>();
        if (enemy != null && !hitEnemies.Contains(enemy))
        {
            hitEnemies.Add(enemy);
            Vector2 effectPos = other.ClosestPoint(transform.position);
            enemy.TakeDamage(damage, hitStop: 0.08f, ignoreInvincible: true, -1f, transform.position, AttackProperty.GuardBreak, effectPos, effectColor: hitEffectColor);
        }
    }
}