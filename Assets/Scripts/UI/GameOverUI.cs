using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// ゲームオーバー時の爆速リトライ・タイトル遷移を管理するUI
/// </summary>
public class GameOverUI : MonoBehaviour
{
    [SerializeField] private GameObject gameOverPanel; // GAME OVERの親パネル

    void Awake()
    {
        if (gameOverPanel != null) gameOverPanel.SetActive(false);

        var playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.OnDied += ShowGameOver;
        }
    }

    private void ShowGameOver()
    {
        Time.timeScale = 0.2f; // 一瞬スロー演出！
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
    }

    /// <summary>
    /// ★RETRYボタン：即座にその場で現在のステージを再読込！（爆速リトライ）
    /// </summary>
    public void OnClickRetry()
    {
        Time.timeScale = 1f;
        GameSessionData.ResetData();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>
    /// ★TITLEボタン：タイトルシーンへ戻る
    /// </summary>
    public void OnClickTitle()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("TitleScene");
    }
}