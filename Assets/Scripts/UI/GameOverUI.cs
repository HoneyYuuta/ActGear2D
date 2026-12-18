using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤー死亡時の余韻待機・画面暗転フェードアウト・中間ポイントからの自動リトライ、
/// およびステージ開始時の暗転フェードイン演出を統括するUIクラス。
/// =========================================================================================
/// </summary>
public class GameOverUI : MonoBehaviour
{
    [Header("自動リトライ演出設定")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private float postDeathWaitDuration = 1.2f;
    [SerializeField] private float fadeOutDuration = 0.4f;
    [SerializeField] private float fadeInDuration = 0.35f;

    private Image fadeOverlay;
    private bool isRetrying = false;

    // 死亡イベント購読と画面フェード用黒オーバーレイの自動生成
    void Awake()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        EnsureFadeOverlay();

        var playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.OnDied += StartAutoRetrySequence;
        }
    }

    // ステージ開始・リトライ直後に黒画面からフェードインする
    void Start()
    {
        if (fadeOverlay != null)
        {
            fadeOverlay.color = Color.black;
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.DOFade(0f, fadeInDuration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .OnComplete(() => fadeOverlay.gameObject.SetActive(false));
        }
    }

    // 最前面の全画面黒フェードオーバーレイを構築
    private void EnsureFadeOverlay()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null) return;

        GameObject obj = new GameObject("ScreenFadeOverlay", typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(canvas.transform, false);
        obj.transform.SetAsLastSibling();

        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        fadeOverlay = obj.GetComponent<Image>();
        fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
        fadeOverlay.raycastTarget = false;
        obj.SetActive(false);
    }

    // 死亡時：爆発余韻待機 → 画面暗転 → 中間ポイントから自動リロード
    private void StartAutoRetrySequence()
    {
        if (isRetrying) return;
        isRetrying = true;
        StartCoroutine(AutoRetryRoutine());
    }

    // 待機・暗転・リトライ実行コルーチン
    private IEnumerator AutoRetryRoutine()
    {
        Time.timeScale = 1f;
        yield return new WaitForSecondsRealtime(postDeathWaitDuration);

        if (fadeOverlay != null)
        {
            fadeOverlay.transform.SetAsLastSibling();
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.color = new Color(0f, 0f, 0f, 0f);
            yield return fadeOverlay.DOFade(1f, fadeOutDuration).SetEase(Ease.InQuad).SetUpdate(true).WaitForCompletion();
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // 従来の手動リトライボタン用（チェックポイント維持）
    public void OnClickRetry()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // タイトルシーンへ戻るボタン用
    public void OnClickTitle()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        Time.timeScale = 1f;
        GameSessionData.ResetData();
        SceneManager.LoadScene("TitleScene");
    }
}