using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// タイトル画面のSTARTボタンでステージ本編を読み込む
/// </summary>
public class TitleUI : MonoBehaviour
{
    [SerializeField] private string stageSceneName = "SampleScene"; // 現在のステージシーン名

    public void OnClickStart()
    {
        GameSessionData.ResetData();
        SceneManager.LoadScene(stageSceneName);
    }
}