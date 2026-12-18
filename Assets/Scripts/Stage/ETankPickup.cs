using UnityEngine;
using UnityEngine.SceneManagement;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ステージ上に配置されるライフタンク（E缶）の取得処理を行うクラス。
/// 取得済みIDをGameSessionDataに記録し、チェックポイントリトライ時の重複取得を防止する。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ETankPickup : MonoBehaviour
{
    [Header("固有ID（空ならシーン名と座標から自動生成）")]
    [SerializeField] private string uniqueItemId;

    private bool isCollected = false;
    private SpriteRenderer sr;
    private Collider2D col;

    // 取得済みチェックと自動非表示化
    void Awake()
    {
        col = GetComponent<Collider2D>();
        col.isTrigger = true;
        sr = GetComponent<SpriteRenderer>();

        if (string.IsNullOrEmpty(uniqueItemId))
        {
            string sceneName = SceneManager.GetActiveScene().name;
            uniqueItemId = $"ETank_{sceneName}_{transform.position.x:F1}_{transform.position.y:F1}";
        }

        if (GameSessionData.IsItemCollected(uniqueItemId))
        {
            Destroy(gameObject);
        }
    }

    // プレイヤー接触時にE缶カウントを加算し取得演出後に破棄
    void OnTriggerEnter2D(Collider2D other)
    {
        if (isCollected) return;

        var playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth == null || playerHealth.IsDead) return;

        isCollected = true;
        if (col != null) col.enabled = false;

        GameSessionData.MarkItemCollected(uniqueItemId);
        GameSessionData.ETankCount++;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ItemETank);
        }

        transform.DOKill();
        transform.DOScale(transform.localScale * 1.4f, 0.16f).SetEase(Ease.OutBack);
        if (sr != null) sr.DOFade(0f, 0.16f).OnComplete(() => Destroy(gameObject));
        else Destroy(gameObject, 0.16f);
    }
}