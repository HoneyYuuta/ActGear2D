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

        var playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth != null)
        {
            playerHealth.OnDied += ShowGameOver;
        }
    }

    private void ShowGameOver()
    {
        if (PauseManager.Instance != null) PauseManager.Instance.SetPauseLocked(true);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.StopBGM(0.2f);
            SoundManager.Instance.PlaySE(SoundType.GameOver);
        }

        Time.timeScale = 0.2f;
        if (gameOverPanel != null) gameOverPanel.SetActive(true);
    }

    // RETRYボタン：即座にその場で現在のステージを再読込
    public void OnClickRetry()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }
        Time.timeScale = 1f;
        GameSessionData.ResetData();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // TITLEボタン：タイトルシーンへ戻る
    public void OnClickTitle()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }
        Time.timeScale = 1f;
        SceneManager.LoadScene("TitleScene");
    }
}