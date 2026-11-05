using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// テスト用のサンドバッグ敵。
/// プレイヤーとの接触ダメージ判定において「isContactDamage: true」を通知し、
/// ホバー中の接触無敵が正常に機能するようにする。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
public class DummyEnemy : MonoBehaviour
{
    [Header("ステータス")]
    [SerializeField] private int maxHp = 3;
    [SerializeField] private int contactDamage = 2;
    [SerializeField] private float invincibleDuration = 0.05f;

    [Header("手応え演出設定")]
    [SerializeField] private float defaultHitStopDuration = 0.08f;
    [SerializeField] private float shakeStrength = 0.2f;

    private int currentHp;
    private SpriteRenderer sr;
    private Color originalColor;
    private float invincibleTimer = 0f;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        originalColor = sr.color;
        currentHp = maxHp;
    }

    void Update()
    {
        if (invincibleTimer > 0f)
        {
            invincibleTimer -= Time.deltaTime;
        }
    }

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

    private void PlayWhiteFlash()
    {
        sr.DOKill();
        sr.color = Color.white;
        sr.DOColor(originalColor, 0.06f).SetUpdate(true);
    }

    private void Die()
    {
        GameSessionData.EnemiesDefeated++;
        transform.DOScale(Vector3.zero, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            Destroy(gameObject);
        });
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        CheckPlayerContact(collision.gameObject);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        CheckPlayerContact(other.gameObject);
    }

    /// <summary>
    /// ★プレイヤーとの接触時に「isContactDamage: true」を渡してダメージ判定！
    /// </summary>
    private void CheckPlayerContact(GameObject target)
    {
        var playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            // 第3引数に true を渡すことで、ホバー中は無敵でスルーされる！
            playerHealth.TakeDamage(contactDamage, transform.position, isContactDamage: true);
        }
    }
}