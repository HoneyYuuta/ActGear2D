using UnityEngine;
using DG.Tweening;

[RequireComponent(typeof(SpriteRenderer))]
[RequireComponent(typeof(Collider2D))]
public class DummyEnemy : MonoBehaviour
{
    [Header("ステータス")]
    [SerializeField] private int maxHp = 3;
    [SerializeField] private float invincibleDuration = 0.05f;

    [Header("手応え演出設定")]
    [SerializeField] private float hitStopDuration = 0.08f; // ★ヒットストップ時間（秒）
    [SerializeField] private float shakeStrength = 0.2f;    // 振動の強さ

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

    public void TakeDamage(int damage)
    {
        if (invincibleTimer > 0f || currentHp <= 0) return;

        currentHp -= damage;
        invincibleTimer = invincibleDuration;

        // ★実時間で確実に指定秒数（0.08秒など）時を止める！
        HitStopManager.Play(hitStopDuration);

        // 白フラッシュ演出
        PlayWhiteFlash();

        // 微振動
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
        transform.DOScale(Vector3.zero, 0.15f).SetUpdate(true).OnComplete(() =>
        {
            Destroy(gameObject);
        });
    }
}