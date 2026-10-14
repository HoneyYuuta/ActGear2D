using UnityEngine;
using TMPro;
using DG.Tweening;

/// <summary>
/// ボス撃破時に「STAGE CLEAR!」を画面中央にポップアップさせるUI
/// </summary>
public class StageClearUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI clearText;

    void Awake()
    {
        if (clearText == null) clearText = GetComponent<TextMeshProUGUI>();
        if (clearText != null) clearText.gameObject.SetActive(false);

        // ボス撃破イベントを購読
        SimpleBoss.OnBossDefeated += ShowClearAnimation;
    }

    void OnDestroy()
    {
        SimpleBoss.OnBossDefeated -= ShowClearAnimation;
    }

    private void ShowClearAnimation()
    {
        if (clearText == null) return;

        clearText.gameObject.SetActive(true);
        clearText.transform.localScale = Vector3.zero;

        // ★DOTweenで画面中央にドカーン！とポップアップ！
        clearText.transform.DOScale(Vector3.one, 0.5f).SetEase(Ease.OutBack);
    }
}