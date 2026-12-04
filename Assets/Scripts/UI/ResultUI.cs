using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// リザルト画面でスコア・タイム・ランクを表示し、タイトルへ戻るクラス
/// </summary>
public class ResultUI : MonoBehaviour
{
    [Header("表示テキスト")]
    [SerializeField] private TextMeshProUGUI timeText;
    [SerializeField] private TextMeshProUGUI damageText;
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI rankText;

    void Start()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayBGM(BGMType.Result);
        }

        // タイムのフォーマット (例: 01:23.45)
        float t = GameSessionData.ClearTime;
        int minutes = Mathf.FloorToInt(t / 60F);
        int seconds = Mathf.FloorToInt(t % 60F);
        int fraction = Mathf.FloorToInt((t * 100F) % 100F);

        if (timeText != null) timeText.text = $"TIME: {minutes:00}:{seconds:00}.{fraction:00}";
        if (damageText != null) damageText.text = $"DAMAGE TAKEN: {GameSessionData.DamageTaken}";
        if (scoreText != null) scoreText.text = $"SCORE: {GameSessionData.TotalScore:N0}";

        if (rankText != null)
        {
            rankText.text = GameSessionData.ClearRank;
            // ランクごとに色を変える
            rankText.color = GameSessionData.ClearRank switch
            {
                "S" => Color.yellow,
                "A" => Color.red,
                "B" => Color.cyan,
                _ => Color.white
            };
        }
    }

    /// <summary>
    /// タイトルへ戻るボタン用
    /// </summary>
    public void OnClickBackToTitle()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }
        GameSessionData.ResetData();
        SceneManager.LoadScene("TitleScene");
    }
}