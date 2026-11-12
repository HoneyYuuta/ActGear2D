using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// チャージ段階（Lv0〜Lv3）によって性能と挙動が劇的に変化する水鉄砲バスター弾クラス。
/// 
/// 主な担当機能：
/// 1. Lv0（通常単発）：小粒・直進・壁で消滅
/// 2. Lv1（セミ）・Lv2（フル）：中〜大弾・直進・壁抜け貫通（地形Groundを無視）
/// 3. Lv3（つよつよチャージ）：
///    ・飛行中：弾の進行軸（X軸）を中心に上下・手前・奥を立体的にスクリュー公転（演出）
///    ・着弾時：敵・ボス・壁接触で特大ダメージ（5）を与えて自身は消滅
///    ・拡散炸裂：着弾地点から斜め4方向（45°/135°/225°/315°）へ拡散光弾（ダメージ2）を4発一斉射出！
/// 4. 発射直後の床擦り消滅防止セーフティ内蔵
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class ChargeBullet : MonoBehaviour
{
    [SerializeField] private float speed = 20f;
    [SerializeField] private float lifeTime = 1.5f;
    [SerializeField] private float groundIgnoreDuration = 0.08f;

    [Header("Lv3つよチャージ設定")]
    [SerializeField] private int mainDamage = 5;
    [SerializeField] private int spreadDamage = 2;
    [SerializeField] private float spreadSpeed = 22f;
    [SerializeField] private float spreadLifeTime = 0.35f;

    private int damage = 1;
    private int chargeLevel = 0;
    private bool isSpreadBullet = false;
    private Vector2 moveDirection;
    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private float groundIgnoreTimer;

    // Lv3専用：X軸スクリュー回転用パラメータ
    private GameObject orb1;
    private GameObject orb2;
    private SpriteRenderer orbSr1;
    private SpriteRenderer orbSr2;
    private float orbitAngle = 0f;
    private float orbitRadiusY = 0.45f;
    private float orbitRadiusX = 0.15f;
    private float orbitSpeed = 720f;

    // コンポーネント参照の取得と物理初期設定
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        sr = GetComponent<SpriteRenderer>();
        groundIgnoreTimer = groundIgnoreDuration;
    }

    // チャージレベルに応じた発射初期化
    public void Launch(Vector2 direction, int level)
    {
        chargeLevel = level;
        moveDirection = direction.normalized;

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);

        float yOffset = chargeLevel * 0.08f;
        transform.position += new Vector3(0f, yOffset, 0f);

        switch (chargeLevel)
        {
            case 0:
                damage = 1;
                transform.localScale = new Vector3(0.25f, 0.15f, 1f);
                if (sr != null) sr.color = Color.yellow;
                break;

            case 1:
                damage = 2;
                transform.localScale = new Vector3(0.45f, 0.3f, 1f);
                if (sr != null) sr.color = Color.green;
                break;

            case 2:
                damage = 3;
                transform.localScale = new Vector3(0.7f, 0.5f, 1f);
                if (sr != null) sr.color = new Color(0.2f, 0.7f, 1f);
                break;

            case 3:
                damage = mainDamage;
                transform.localScale = new Vector3(1.1f, 0.8f, 1f);
                if (sr != null) sr.color = new Color(1f, 0.15f, 0.15f);
                CreateOrbitingOrbs();
                break;
        }

        Destroy(gameObject, lifeTime);
    }

    // Lv3専用：周囲をスクリュー回転する光弾を生成
    private void CreateOrbitingOrbs()
    {
        if (sr == null || sr.sprite == null) return;

        orb1 = CreateSingleOrb("OrbitOrb1", out orbSr1);
        orb2 = CreateSingleOrb("OrbitOrb2", out orbSr2);
    }

    // 単一の光弾GameObjectを生成
    private GameObject CreateSingleOrb(string name, out SpriteRenderer orbSr)
    {
        GameObject orb = new GameObject(name);
        orb.transform.SetParent(transform);
        orb.transform.localPosition = Vector3.zero;
        orb.transform.localScale = Vector3.one * 0.35f;

        orbSr = orb.AddComponent<SpriteRenderer>();
        orbSr.sprite = sr.sprite;
        orbSr.color = new Color(1f, 0.6f, 0.2f, 0.9f);
        orbSr.sortingLayerID = sr.sortingLayerID;
        orbSr.sortingOrder = sr.sortingOrder + 1;

        return orb;
    }

    // 拡散光弾としての発射初期化
    public void LaunchAsSpreadBullet(Vector2 direction)
    {
        isSpreadBullet = true;
        chargeLevel = -1;
        moveDirection = direction.normalized;
        damage = spreadDamage;
        speed = spreadSpeed;

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0, 0, angle);
        transform.localScale = new Vector3(0.35f, 0.2f, 1f);

        if (sr != null) sr.color = new Color(1f, 0.4f, 0.1f);

        Destroy(gameObject, spreadLifeTime);
    }

    // 毎フレームの移動および立体スクリュー回転更新
    void Update()
    {
        if (groundIgnoreTimer > 0f)
        {
            groundIgnoreTimer -= Time.deltaTime;
        }

        transform.position += (Vector3)(moveDirection * speed * Time.deltaTime);

        // Lv3飛行中の立体スクリュー回転（X軸まわり）
        if (chargeLevel == 3)
        {
            orbitAngle += orbitSpeed * Time.deltaTime;
            float rad1 = orbitAngle * Mathf.Deg2Rad;
            float rad2 = (orbitAngle + 180f) * Mathf.Deg2Rad;

            UpdateOrbPositionAndDepth(orb1, orbSr1, rad1);
            UpdateOrbPositionAndDepth(orb2, orbSr2, rad2);
        }
    }

    // 光弾の上下移動および手前・奥の深度・スケール更新
    private void UpdateOrbPositionAndDepth(GameObject orb, SpriteRenderer orbSr, float rad)
    {
        if (orb == null || orbSr == null) return;

        float y = Mathf.Sin(rad) * orbitRadiusY;
        float zDepth = Mathf.Cos(rad);
        float x = zDepth * orbitRadiusX;

        orb.transform.localPosition = new Vector3(x, y, 0f);

        // 手前にいる時は拡大して前面表示、奥にいる時は縮小して背面表示
        if (zDepth > 0)
        {
            orbSr.sortingOrder = sr.sortingOrder + 1;
            orb.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.48f, zDepth);
        }
        else
        {
            orbSr.sortingOrder = sr.sortingOrder - 1;
            orb.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.22f, -zDepth);
        }
    }

    // 敵および地形との接触判定
    void OnTriggerEnter2D(Collider2D other)
    {
        // 雑魚敵への命中
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            float hitStop = (chargeLevel >= 2) ? 0.05f : 0f;
            enemy.TakeDamage(damage, hitStop);

            if (chargeLevel == 3)
            {
                ExplodeAndSpread();
                return;
            }

            Destroy(gameObject);
            return;
        }

        // ボスへの命中
        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStop: 0.05f);

            if (chargeLevel == 3)
            {
                ExplodeAndSpread();
                return;
            }

            Destroy(gameObject);
            return;
        }

        // 地面および壁（Ground）接触判定
        if (other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            // Lv1およびLv2は壁抜け貫通
            if (chargeLevel == 1 || chargeLevel == 2)
            {
                return;
            }

            // Lv3は壁や地面に着弾して消滅し、4方向へ拡散
            if (chargeLevel == 3)
            {
                ExplodeAndSpread();
                return;
            }

            // 通常弾および拡散弾は壁で消滅
            if (groundIgnoreTimer <= 0f)
            {
                Destroy(gameObject);
            }
        }
    }

    // Lv3着弾時の消滅および斜め4方向拡散射出
    private void ExplodeAndSpread()
    {
        if (orb1 != null) Destroy(orb1);
        if (orb2 != null) Destroy(orb2);

        float[] spreadAngles = new float[] { 45f, 135f, 225f, 315f };

        foreach (float ang in spreadAngles)
        {
            float rad = ang * Mathf.Deg2Rad;
            Vector2 spreadDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;

            GameObject spreadObj = Instantiate(gameObject, transform.position, Quaternion.identity);
            var spreadBullet = spreadObj.GetComponent<ChargeBullet>();
            if (spreadBullet != null)
            {
                spreadBullet.LaunchAsSpreadBullet(spreadDir);
            }
        }

        Destroy(gameObject);
    }
}