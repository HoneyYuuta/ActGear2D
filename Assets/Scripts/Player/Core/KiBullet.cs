using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイターギアのサブ攻撃「気功弾」の飛行・衝突・射程（生存時間）を制御するクラス。
/// 
/// 主な担当機能：
/// 1. セミチャージ時：超高速 ＆ 長射程（長い生存時間）で遠距離の敵をスナイプ牽制する
/// 2. フルチャージ時：低速 ＆ 短射程（短い生存時間）で近〜中距離を巨大な塊で制圧する
/// 3. インスペクター調整：セミとフルの速度・威力・寿命・サイズを完全に個別調整可能
/// 4. 大型弾セーフティ：発射直後に足元の床に擦って消えるのを防止
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
[RequireComponent(typeof(Rigidbody2D))]
public class KiBullet : MonoBehaviour
{
    [Header("【セミチャージ設定】小弾・高速・長射程")]
    [Tooltip("セミチャージの弾速（速め）")]
    [SerializeField] private float semiSpeed = 24f;
    [Tooltip("セミチャージの威力")]
    [SerializeField] private int semiDamage = 2;
    [Tooltip("★セミチャージの生存時間（秒）。長くするほど遠くまで届きます（例: 1.5秒）")]
    [SerializeField] private float semiLifeTime = 1.5f;
    [Tooltip("セミチャージの弾サイズ")]
    [SerializeField] private Vector3 semiScale = new Vector3(0.4f, 0.4f, 1f);
    [Tooltip("セミチャージの色")]
    [SerializeField] private Color semiColor = new Color(0.4f, 0.9f, 1f);

    [Header("【フルチャージ設定】大弾・低速・短射程")]
    [Tooltip("フルチャージの弾速（遅め）")]
    [SerializeField] private float fullSpeed = 9f;
    [Tooltip("フルチャージの威力")]
    [SerializeField] private int fullDamage = 4;
    [Tooltip("★フルチャージの生存時間（秒）。短くするほど目の前〜中距離で消えます（例: 0.6秒）")]
    [SerializeField] private float fullLifeTime = 0.6f;
    [Tooltip("フルチャージの弾サイズ")]
    [SerializeField] private Vector3 fullScale = new Vector3(0.9f, 0.9f, 1f);
    [Tooltip("フルチャージの色")]
    [SerializeField] private Color fullColor = new Color(0.2f, 0.6f, 1f);

    [Header("地面めり込み防止セーフティ")]
    [Tooltip("発射直後に足元の地面と接触して消滅するのを無視する猶予時間（秒）")]
    [SerializeField] private float groundIgnoreDuration = 0.08f;

    // 内部変数
    private float currentSpeed;
    private int currentDamage;
    private Vector2 moveDirection;
    private SpriteRenderer sr;
    private float groundIgnoreTimer;

    /// <summary>
    /// コンポーネントの初期化と、物理エンジンによるすり抜け防止設定
    /// </summary>
    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true; // すり抜けトリガー判定

        var rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic; // 重力を無視して直進させる
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; // 高速時の壁すり抜け防止

        sr = GetComponent<SpriteRenderer>();
        groundIgnoreTimer = groundIgnoreDuration; // セーフティタイマー開始
    }

    /// <summary>
    /// 気功弾の発射初期化関数
    /// （セミかフルかに応じて、速度・ダメージ・【生存時間（射程）】をインスペクター設定から適用）
    /// </summary>
    /// <param name="direction">発射方向</param>
    /// <param name="isFullCharge">フルチャージかどうか（falseならセミチャージ）</param>
    public void Launch(Vector2 direction, bool isFullCharge)
    {
        moveDirection = direction.normalized;
        float chosenLifeTime = 0f;

        if (isFullCharge)
        {
            // ★フルチャージ：大粒・低速・高火力・【短射程（短い寿命）】
            currentSpeed = fullSpeed;
            currentDamage = fullDamage;
            chosenLifeTime = fullLifeTime; // ★短い生存時間をセット！
            transform.localScale = fullScale;
            if (sr != null) sr.color = fullColor;

            // 巨大弾なので少しだけY座標を持ち上げて床擦りを防止
            transform.position += new Vector3(0f, 0.15f, 0f);
        }
        else
        {
            // ★セミチャージ：小粒・高速・中火力・【長射程（長い寿命）】
            currentSpeed = semiSpeed;
            currentDamage = semiDamage;
            chosenLifeTime = semiLifeTime; // ★長い生存時間をセット！
            transform.localScale = semiScale;
            if (sr != null) sr.color = semiColor;
        }

        // ★設定された生存時間（寿命）が来たら自動的に消滅させる！
        Destroy(gameObject, chosenLifeTime);
    }

    /// <summary>
    /// 毎フレーム弾を前進させる処理
    /// </summary>
    void Update()
    {
        // 発射直後の地面スルータイマーを減算
        if (groundIgnoreTimer > 0f)
        {
            groundIgnoreTimer -= Time.deltaTime;
        }

        // 指定速度で真っ直ぐ直進
        transform.position += (Vector3)(moveDirection * currentSpeed * Time.deltaTime);
    }

    /// <summary>
    /// 敵または地形に命中した時の判定処理
    /// </summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        // 雑魚敵への命中
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(currentDamage, hitStop: 0.05f);
            Destroy(gameObject);
            return;
        }

        // ボスへの命中
        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(currentDamage, hitStop: 0.05f);
            Destroy(gameObject);
            return;
        }

        // 発射直後のセーフティ時間（0.08秒）が過ぎた後に床や壁に当たったら消滅
        if (groundIgnoreTimer <= 0f && other.gameObject.layer == LayerMask.NameToLayer("Ground"))
        {
            Destroy(gameObject);
        }
    }
}