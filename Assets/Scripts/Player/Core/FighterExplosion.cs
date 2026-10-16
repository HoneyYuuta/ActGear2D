using UnityEngine;
using DG.Tweening;

/// <summary>
/// ファイターのLv3つよつよチャージで発生する爆発判定
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class FighterExplosion : MonoBehaviour
{
    [SerializeField] private int damage = 5;
    [SerializeField] private float lifeTime = 0.25f;

    void Awake()
    {
        var col = GetComponent<Collider2D>();
        col.isTrigger = true;

        // ドカンと一瞬広がる演出
        transform.localScale = Vector3.zero;
        transform.DOScale(Vector3.one * 1.5f, 0.12f).SetEase(Ease.OutBack);

        Destroy(gameObject, lifeTime);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        var enemy = other.GetComponent<DummyEnemy>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage, hitStop: 0.08f);
            return;
        }

        var boss = other.GetComponent<SimpleBoss>();
        if (boss != null)
        {
            boss.TakeDamage(damage, hitStop: 0.08f);
        }
    }
}