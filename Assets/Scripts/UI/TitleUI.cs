using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// タイトル画面のBGM再生とSTARTボタンでステージ本編を読み込むクラス
/// </summary>
public class TitleUI : MonoBehaviour
{
    [SerializeField] private string stageSceneName = "SampleScene";

    // タイトルBGM再生
    void Start()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayBGM(BGMType.Title);
        }
    }

    // スタートボタン押下時のSE再生とシーン遷移
    public void OnClickStart()
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }
        GameSessionData.ResetData();
        SceneManager.LoadScene(stageSceneName);
    }
}