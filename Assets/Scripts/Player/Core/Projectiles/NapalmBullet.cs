using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマーギアのサブ武器（セミチャージ）で発射される着弾起爆式ナパーム弾。
/// 
/// 主な担当機能：
/// 1. 目の前の地面に向けて射出され、接触した瞬間に火柱を展開する
/// 2. 地面めり込み防止（ClosestPoint）：
///    トリガー判定で地中にめり込んでも、衝突した地面の表面座標を自動計算して
///    地表のピッタリの高さに火柱を展開する！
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

    private Rigidbody2D rb;

    // コンポーネントの初期化と重力設定
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = 2.0f;
    }

    // 目の前の地面に向けてナパーム弾を発射する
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

    // 地面または敵に着弾した瞬間に地表を計算して火柱を展開する
    void OnTriggerEnter2D(Collider2D other)
    {
        // 敵への直撃または地面への接触を検知
        if (other.GetComponent<DummyEnemy>() != null || other.GetComponent<SimpleBoss>() != null || other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            DeployFirePillar(other);
        }
    }

    // 衝突相手の表面座標を特定して火柱を正確な高さに設置する
    private void DeployFirePillar(Collider2D hitCollider)
    {
        if (firePillarPrefab != null)
        {
            Vector3 spawnPos = transform.position;

            // 地面コライダーの表面の一番近いポイントを計算し、地中に埋まらないよう高さを補正する
            if (hitCollider != null)
            {
                Vector2 surfacePoint = hitCollider.ClosestPoint(transform.position);
                spawnPos = new Vector3(surfacePoint.x, surfacePoint.y, transform.position.z);
            }

            Instantiate(firePillarPrefab, spawnPos, Quaternion.identity);
        }

        Destroy(gameObject);
    }
}