using UnityEngine;
using DG.Tweening;

[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
public class DummyEnemy : MonoBehaviour
{
    [Header("ステータス")]
    [SerializeField] private int maxHp = 3;
    [SerializeField] private int contactDamage = 2;            // ★触れた時のダメージ量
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
        GameSessionData.EnemiesDefeated++; // 撃破数カウント！
        transform.DOScale(Vector3.zero, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            Destroy(gameObject);
        });
    }

    /// <summary>
    /// ★プレイヤーが触れたらダメージを与える接触判定！
    /// </summary>
    void OnCollisionStay2D(Collision2D collision)
    {
        CheckPlayerContact(collision.gameObject);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        CheckPlayerContact(other.gameObject);
    }

    private void CheckPlayerContact(GameObject target)
    {
        var playerHealth = target.GetComponent<PlayerHealth>();
        if (playerHealth != null)
        {
            // 接触ダメージを与える！
            playerHealth.TakeDamage(contactDamage, transform.position);
        }
    }
}