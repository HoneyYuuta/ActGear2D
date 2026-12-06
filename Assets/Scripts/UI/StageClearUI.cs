using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using DG.Tweening;
using System.Threading.Tasks;

/// <summary>
/// ボス撃破時に「STAGE CLEAR!」を出し、リザルト画面へ遷移する
/// </summary>
public class StageClearUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI clearText;
    [SerializeField] private string resultSceneName = "ResultScene"; // 遷移先

    void Awake()
    {
        if (clearText == null) clearText = GetComponent<TextMeshProUGUI>();
        if (clearText != null) clearText.gameObject.SetActive(false);

        SimpleBoss.OnBossDefeated += ShowClearAnimation;
    }

    void OnDestroy()
    {
        SimpleBoss.OnBossDefeated -= ShowClearAnimation;
    }

    private async void ShowClearAnimation()
    {
        if (clearText == null) return;

        if (PauseManager.Instance != null) PauseManager.Instance.SetPauseLocked(true);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayJingle(BGMType.StageClearJingle);
        }

        // クリアタイムとリザルトを計算して記録
        GameSessionData.ClearTime = Time.timeSinceLevelLoad;
        GameSessionData.CalculateResult();

        clearText.gameObject.SetActive(true);
        clearText.transform.localScale = Vector3.zero;
        clearText.transform.DOScale(Vector3.one, 0.5f).SetEase(Ease.OutBack);

        // 2.5秒間クリアの余韻を味わってから、リザルトシーンへ
        await Task.Delay(2500);

        SceneManager.LoadScene(resultSceneName);
    }
}