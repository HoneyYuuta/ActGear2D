using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ステージの中間ポイント（チェックポイント）を管理するクラス。
/// 通過時に復活地点を保存し、本体発光演出・SE再生・画面への「CHECKPOINT!」通知を行う。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class CheckpointFlag : MonoBehaviour
{
    [Header("チェックポイント設定")]
    [SerializeField] private string uniqueCheckpointId;
    [Tooltip("リトライ時の復活地点（空ならこのオブジェクト自身の位置）")]
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private Color inactiveColor = new Color(0.55f, 0.55f, 0.65f, 1f);
    [SerializeField] private Color activatedColor = new Color(0.25f, 0.95f, 1f, 1f);

    [Header("画面通知テキスト（未設定時はCanvasへ自動生成して表示）")]
    [SerializeField] private TextMeshProUGUI checkpointBannerText;
    [SerializeField] private float bannerDuration = 1.6f;

    private bool isActivated = false;
    private SpriteRenderer sr;

    // 既に通過済みのチェックポイントなら最初から点灯状態で起動
    void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        sr = GetComponent<SpriteRenderer>();

        if (string.IsNullOrEmpty(uniqueCheckpointId))
        {
            string sceneName = SceneManager.GetActiveScene().name;
            uniqueCheckpointId = $"CP_{sceneName}_{transform.position.x:F1}_{transform.position.y:F1}";
        }

        if (GameSessionData.HasCheckpoint && GameSessionData.CheckpointId == uniqueCheckpointId)
        {
            isActivated = true;
            if (sr != null) sr.color = activatedColor;
        }
        else if (sr != null)
        {
            sr.color = inactiveColor;
        }
    }

    // プレイヤー通過時にチェックポイントを登録し演出を実行
    void OnTriggerEnter2D(Collider2D other)
    {
        if (isActivated) return;

        var playerHealth = other.GetComponent<PlayerHealth>();
        if (playerHealth == null || playerHealth.IsDead) return;

        isActivated = true;

        Vector3 spawnPos = (respawnPoint != null) ? respawnPoint.position : transform.position;
        GameSessionData.SetCheckpoint(spawnPos, uniqueCheckpointId);

        if (sr != null)
        {
            sr.DOKill();
            sr.color = Color.white;
            sr.DOColor(activatedColor, 0.25f);
        }

        transform.DOKill(complete: true);
        transform.DOPunchScale(transform.localScale * 0.3f, 0.22f, vibrato: 2);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.Checkpoint);
        }

        ShowCheckpointBanner();
    }

    // 画面上へ「CHECKPOINT!」テキストをポップ表示してフェードアウトさせる
    private void ShowCheckpointBanner()
    {
        TextMeshProUGUI targetText = checkpointBannerText;
        bool isTempCreated = false;

        if (targetText == null)
        {
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            GameObject obj = new GameObject("CheckpointBanner", typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(canvas.transform, false);
            obj.transform.SetAsLastSibling();

            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.72f);
            rt.anchorMax = new Vector2(0.5f, 0.72f);
            rt.sizeDelta = new Vector2(600f, 90f);
            rt.anchoredPosition = Vector2.zero;

            targetText = obj.GetComponent<TextMeshProUGUI>();
            targetText.alignment = TextAlignmentOptions.Center;
            targetText.fontSize = 54f;
            targetText.fontStyle = FontStyles.Bold | FontStyles.Italic;
            isTempCreated = true;
        }

        targetText.gameObject.SetActive(true);
        targetText.text = "CHECKPOINT!";
        targetText.color = activatedColor;
        targetText.DOKill();
        targetText.transform.DOKill();
        targetText.transform.localScale = Vector3.zero;

        Sequence seq = DOTween.Sequence();
        seq.Append(targetText.transform.DOScale(Vector3.one, 0.22f).SetEase(Ease.OutBack))
           .AppendInterval(Mathf.Max(0.2f, bannerDuration - 0.5f))
           .Append(targetText.DOFade(0f, 0.28f))
           .SetUpdate(true)
           .OnComplete(() =>
           {
               if (isTempCreated && targetText != null)
               {
                   Destroy(targetText.gameObject);
               }
               else if (targetText != null)
               {
                   targetText.gameObject.SetActive(false);
               }
           });
    }
}