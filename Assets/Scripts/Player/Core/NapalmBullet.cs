using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（セミチャージ）で発射される着弾起爆式ナパーム弾。
/// 
/// 主な担当機能：
/// 1. 背中の砲台から目の前の地面（前傾斜め下）に向けて高速射出される
/// 2. 目の前の地面や敵に着弾した瞬間、即座に「弾消し火柱（FirePillar）」を展開する
/// 3. 接近してくる敵や弾幕に対する即席ファイアウォールとして機能する
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class NapalmBullet : MonoBehaviour
{
    [Header("弾の設定")]
    [Tooltip("着弾時に生成する火柱プレハブ")]
    [SerializeField] private GameObject firePillarPrefab;
    [Tooltip("画面外へ消えた時の最大寿命（秒）")]
    [SerializeField] private float lifeTime = 2.0f;

    private Rigidbody2D rb;

    // コンポーネントの初期化
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 2.5f; // 素早く地面に接地する重力
    }

    // ナパーム弾を目の前の地面に向けて斜め下に射出する
    public void Launch(Vector2 initialVelocity)
    {
        rb.linearVelocity = initialVelocity;
        Destroy(gameObject, lifeTime);
    }

    // 飛行中の弾頭の向きを速度方向に合わせる
    void Update()
    {
        if (rb.linearVelocity.sqrMagnitude > 0.1f)
        {
            float angle = Mathf.Atan2(rb.linearVelocity.y, rb.linearVelocity.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    // 地面または敵に着弾した瞬間に火柱を展開する
    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<DummyEnemy>() != null || other.GetComponent<SimpleBoss>() != null || other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            DeployFirePillar();
        }
    }

    // 着弾位置に火柱を生成して自身を消滅させる
    private void DeployFirePillar()
    {
        if (firePillarPrefab != null)
        {
            Instantiate(firePillarPrefab, transform.position, Quaternion.identity);
        }
        Destroy(gameObject);
    }
}