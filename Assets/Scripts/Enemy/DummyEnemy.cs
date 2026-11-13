using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// テスト用のサンドバッグ敵。
/// 
/// 主な担当機能：
/// 1. プレイヤーへの接触ダメージ通知（接触ダメージ無効化パッシブ対応）
/// 2. 被弾時の白フラッシュ、微振動、ヒットストップ演出
/// 3. 接触ダメージ値（ContactDamage）の外部公開
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
public class DummyEnemy : MonoBehaviour
{
    [Header("ステータス")]
    [SerializeField] private int maxHp = 20;
    [SerializeField] private int contactDamage = 2;
    [SerializeField] private float invincibleDuration = 0.05f;

    [Header("手応え演出設定")]
    [SerializeField] private float defaultHitStopDuration = 0.08f;
    [SerializeField] private float shakeStrength = 0.2f;

    private int currentHp;
    private SpriteRenderer sr;
    private Color originalColor;
    private float invincibleTimer = 0f;

    public int ContactDamage => contactDamage;
    public int CurrentHp => currentHp;

    // コンポーネント参照の取得と初期化
    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        currentHp = maxHp;
    }

    // プレイヤーのソリッドコライダーとの物理押し合いを自動無効化（すり抜けを維持）
    void Start()
    {
        var player = FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            var playerCols = player.GetComponentsInChildren<Collider2D>();
            var myCols = GetComponentsInChildren<Collider2D>();

            foreach (var pCol in playerCols)
            {
                foreach (var mCol in myCols)
                {
                    if (!pCol.isTrigger && !mCol.isTrigger)
                    {
                        Physics2D.IgnoreCollision(pCol, mCol, true);
                    }
                }
            }
        }
    }

    // 無敵タイマーの減算
    void Update()
    {
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
        }
    }

    // 被弾ダメージ処理と演出
    public void TakeDamage(int damage, float hitStop = -1f)
    {
        if (invincibleTimer > 0f || currentHp <= 0) return;

        currentHp -= damage;
        invincibleTimer = invincibleDuration;

        float actualHitStop = (hitStop >= 0f) ? hitStop : defaultHitStopDuration;
        if (actualHitStop > 0f)
        {
            HitStopManager.Play(actualHitStop);
        }

        PlayWhiteFlash();

        transform.DOKill(complete: true);
        transform.DOShakePosition(0.08f, strength: shakeStrength, vibrato: 20).SetUpdate(true);

        if (currentHp <= 0)
        {
            Die();
        }
    }

    // 被弾時の白フラッシュ演出
    private void PlayWhiteFlash()
    {
        sr.DOKill();
        sr.color = Color.white;
        sr.DOColor(originalColor, 0.06f).SetUpdate(true);
    }

    // 撃破演出と消滅
    private void Die()
    {
        GameSessionData.EnemiesDefeated++;
        transform.DOScale(Vector3.zero, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            Destroy(gameObject);
        });
    }

    // 物理接触時のプレイヤーダメージ判定
    void OnCollisionStay2D(Collision2D collision)
    {
        CheckPlayerContact(collision.gameObject);
    }

    // トリガー接触時のプレイヤーダメージ判定
    void OnTriggerStay2D(Collider2D other)
    {
        CheckPlayerContact(other.gameObject);
    }

    // プレイヤーへの接触ダメージ通知
    private void CheckPlayerContact(GameObject target)
    {
        var playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(contactDamage, transform.position, isContactDamage: true);
        }
    }

    // 物理初速によるカチ上げノックバック適用（死亡時は適用せず消滅を優先）
    public void ApplyKnockback(Vector2 force)
    {
        if (currentHp <= 0) return;

        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = force;
        }
    }
}