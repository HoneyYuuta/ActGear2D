using UnityEngine;
using DG.Tweening;

public enum HealItemSize
{
    Small,  // 小（20%）
    Large,  // 大（40%）
    Full    // 特大（全回復）
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ステージ配置および敵撃破ドロップ兼用の回復アイテムクラス。
/// 小（20%）・大（40%）・特大（100%）の割合回復、ドロップ時の飛び跳ね着地、寿命点滅を担当。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class HealPickup : MonoBehaviour
{
    [Header("回復設定")]
    [SerializeField] private HealItemSize itemSize = HealItemSize.Small;
    [SerializeField] private float smallRatio = 0.2f;
    [SerializeField] private float largeRatio = 0.4f;

    [Header("ドロップ時の物理・寿命設定")]
    [SerializeField] private float dropGravity = 26f;
    [SerializeField] private float dropInitialVy = 8f;
    [SerializeField] private float dropHorizontalSpread = 2.5f;
    [SerializeField] private float dropLifeTime = 8f;
    [SerializeField] private LayerMask groundLayer;

    private bool isDropped = false;
    private bool isGrounded = false;
    private bool isCollected = false;
    private Vector2 velocity = Vector2.zero;
    private float lifeTimer = 0f;
    private SpriteRenderer sr;
    private Collider2D col;

    // 初期化とレイヤー確保
    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        sr = GetComponent<SpriteRenderer>();

        if (groundLayer == 0)
        {
            int groundIdx = LayerMask.NameToLayer("Ground");
            int oneWayIdx = LayerMask.NameToLayer("OneWayPlatform");
            if (groundIdx >= 0) groundLayer |= 1 << groundIdx;
            if (oneWayIdx >= 0) groundLayer |= 1 << oneWayIdx;
        }
    }

    // 敵ドロップ品としてポーンと跳ね出して出現させる
    public void LaunchAsDrop()
    {
        isDropped = true;
        isGrounded = false;
        lifeTimer = dropLifeTime;
        velocity = new Vector2(Random.Range(-dropHorizontalSpread, dropHorizontalSpread), dropInitialVy);
    }

    // ドロップ品の落下・着地および消滅前点滅制御
    void Update()
    {
        if (!isDropped || isCollected) return;

        lifeTimer -= Time.deltaTime;
        if (lifeTimer <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // 消滅2秒前からチカチカ点滅させる
        if (sr != null && lifeTimer <= 2.0f)
        {
            float alpha = (Mathf.PingPong(Time.time * 14f, 1f) > 0.5f) ? 1f : 0.25f;
            Color c = sr.color;
            sr.color = new Color(c.r, c.g, c.b, alpha);
        }

        if (isGrounded) return;

        velocity.y -= dropGravity * Time.deltaTime;
        Vector3 nextDelta = velocity * Time.deltaTime;

        // 下向き落下時に床へ着地して止まる
        if (velocity.y <= 0f && col != null)
        {
            float dist = Mathf.Abs(nextDelta.y) + 0.05f;
            RaycastHit2D hit = Physics2D.BoxCast(col.bounds.center, col.bounds.size * 0.8f, 0f, Vector2.down, dist, groundLayer);
            if (hit.collider != null)
            {
                float halfH = col.bounds.extents.y;
                transform.position = new Vector3(transform.position.x, hit.point.y + halfH, transform.position.z);
                velocity = Vector2.zero;
                isGrounded = true;
                return;
            }
        }

        transform.position += nextDelta;
    }

    // プレイヤー接触時に回復を実行（満タンでも拾って消滅）
    void OnTriggerEnter2D(Collider2D other)
    {
        if (isCollected) return;

        var playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth == null || playerHealth.IsDead) return;

        isCollected = true;
        if (col != null) col.enabled = false;

        switch (itemSize)
        {
            case HealItemSize.Small:
                playerHealth.HealPercentage(smallRatio);
                break;
            case HealItemSize.Large:
                playerHealth.HealPercentage(largeRatio);
                break;
            case HealItemSize.Full:
                playerHealth.HealFull();
                break;
        }

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ItemHeal);
        }

        transform.DOKill();
        transform.DOScale(transform.localScale * 1.35f, 0.12f).SetEase(Ease.OutQuad);
        if (sr != null) sr.DOFade(0f, 0.12f).OnComplete(() => Destroy(gameObject));
        else Destroy(gameObject, 0.12f);
    }
}