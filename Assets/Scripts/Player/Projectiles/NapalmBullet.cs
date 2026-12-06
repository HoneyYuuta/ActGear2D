using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（セミチャージ）で発射される着弾起爆式ナパーム弾。
/// 
/// 主な担当機能：
/// 1. 手前の地面へ向けて急落下し、接触した瞬間に火柱を展開する
/// 2. Continuous設定と軌跡CircleCast走査により、高速落下時の地面すり抜け・地中爆発を完全防止
/// 3. 敵への直撃時も確実に火柱を展開して消滅する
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
    [Tooltip("急落下させるための重力倍率")]
    [SerializeField] private float napalmGravityScale = 5.0f;
    [SerializeField] private float bulletRadius = 0.12f;
    [SerializeField] private LayerMask groundLayer;

    private Rigidbody2D rb;
    private Vector2 lastPos;
    private bool hasExploded = false;

    // コンポーネントの初期化と連続衝突検知・重力設定
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = napalmGravityScale;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        if (groundLayer == 0)
        {
            groundLayer = LayerMask.GetMask("Ground");
        }
    }

    // 手前の地面に向けてナパーム弾を発射する
    public void Launch(Vector2 initialVelocity)
    {
        rb.linearVelocity = initialVelocity;
        lastPos = transform.position;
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

    // 物理フレームごとに前位置からの軌跡を走査して地面すり抜けを防止
    void FixedUpdate()
    {
        if (hasExploded) return;

        Vector2 currentPos = transform.position;
        Vector2 delta = currentPos - lastPos;
        float dist = delta.magnitude;

        if (dist > 0.001f)
        {
            RaycastHit2D hit = Physics2D.CircleCast(lastPos, bulletRadius, delta.normalized, dist, groundLayer);
            if (hit.collider != null)
            {
                Vector3 surfacePos = (hit.distance > 0f)
                    ? (Vector3)hit.point
                    : (Vector3)hit.collider.ClosestPoint(lastPos);
                DeployFirePillarAt(surfacePos);
                return;
            }
        }

        lastPos = currentPos;
    }

    // 敵または地面へのトリガー接触時に火柱を展開する
    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasExploded) return;

        if (other.GetComponent<EnemyBase>() != null || other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Vector2 surfacePoint = other.ClosestPoint(lastPos);
            DeployFirePillarAt(new Vector3(surfacePoint.x, surfacePoint.y, transform.position.z));
        }
    }

    // 指定した表面座標に火柱を展開して弾を破棄する
    private void DeployFirePillarAt(Vector3 spawnPos)
    {
        if (hasExploded) return;
        hasExploded = true;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.Explosion);
        }

        if (firePillarPrefab != null)
        {
            Instantiate(firePillarPrefab, spawnPos, Quaternion.identity);
        }

        Destroy(gameObject);
    }
}