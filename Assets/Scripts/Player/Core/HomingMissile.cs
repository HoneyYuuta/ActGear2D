using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// アーマー×アーマー同名特化時に背中から自動発射される「追尾マイクロミサイル」の挙動クラス。
/// 
/// 主な担当機能：
/// 1. 発射直後：背中から斜め上空へ向けて弧を描くように打ち上がる
/// 2. 推進フェーズ：前方の敵（またはボス）を自動索敵し、滑らかに旋回しながら追尾突進する
/// 3. 着弾時：敵や地形に触れた瞬間に爆発プレハブを生成して大ダメージを与える
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class HomingMissile : MonoBehaviour
{
    [Header("ミサイル性能")]
    [SerializeField] private float launchSpeed = 10f;
    [SerializeField] private float homingSpeed = 22f;
    [SerializeField] private float rotateSpeed = 400f;
    [SerializeField] private int damage = 3;
    [SerializeField] private float lifeTime = 2.5f;

    [Header("着弾爆発プレハブ")]
    [SerializeField] private GameObject explosionPrefab;

    private Transform targetEnemy;
    private Vector2 currentVelocity;
    private float flightTimer = 0f;
    private bool isHoming = false;

    // コンポーネントの初期化と重力無効設定
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
    }

    // ミサイルの発射初期化とターゲットの設定
    public void Launch(Vector2 initialDir, Transform target)
    {
        targetEnemy = target;
        currentVelocity = initialDir.normalized * launchSpeed;

        float angle = Mathf.Atan2(currentVelocity.y, currentVelocity.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        Destroy(gameObject, lifeTime);
    }

    // 毎フレームの打ち上がりとホーミング旋回処理
    void Update()
    {
        flightTimer += Time.deltaTime;

        // 発射後0.12秒間は上空へ打ち上がり、その後ホーミングを開始する
        if (!isHoming && flightTimer >= 0.12f)
        {
            isHoming = true;
        }

        if (isHoming)
        {
            Vector2 desiredDir = currentVelocity.normalized;

            // ターゲットが存在していればその方向へ旋回
            if (targetEnemy != null)
            {
                Vector2 toTarget = (targetEnemy.position - transform.position).normalized;
                float currentAngle = Mathf.Atan2(currentVelocity.y, currentVelocity.x) * Mathf.Rad2Deg;
                float targetAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
                float newAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, rotateSpeed * Time.deltaTime);

                desiredDir = new Vector2(Mathf.Cos(newAngle * Mathf.Deg2Rad), Mathf.Sin(newAngle * Mathf.Deg2Rad));
            }

            currentVelocity = desiredDir * homingSpeed;
        }

        // 移動と機首の回転を反映
        transform.position += (Vector3)(currentVelocity * Time.deltaTime);
        float flyAngle = Mathf.Atan2(currentVelocity.y, currentVelocity.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, flyAngle);
    }

    // 敵または地形接触時の爆砕処理
    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, hitStop: 0.08f);
            Explode();
            return;
        }

        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStop: 0.08f);
            Explode();
            return;
        }

        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Explode();
        }
    }

    // 着弾爆発エフェクトを生成して自身を破棄する
    private void Explode()
    {
        if (explosionPrefab != null)
        {
            Instantiate(explosionPrefab, transform.position, Quaternion.identity);
        }
        Destroy(gameObject);
    }
}