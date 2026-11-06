using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイター×ファイターのジャスト回避・瞬動カウンター演出用UIクラス。
/// 
/// 主な担当機能：
/// 1. ジャスト回避成立時：画面全体をスタイリッシュな半透明の赤（オレンジレッド）で瞬時に覆う
/// 2. ★カウンター発動時：プレイヤーと敵を結ぶラインを中心に、上下の赤い幕が「にゅっ」と開いて
///    中央の空間が切り抜かれるスタイリッシュなスリット演出を実行する！
/// 3. カウンター終了時のフェードアウト
/// =========================================================================================
/// </summary>
public class JustEvadeOverlayUI : MonoBehaviour
{
    [Header("スリットカーテン（上下2枚のImage）")]
    [Tooltip("画面上半分を覆う赤い幕")]
    [SerializeField] private RectTransform topCurtain;
    [Tooltip("画面下半分を覆う赤い幕")]
    [SerializeField] private RectTransform bottomCurtain;

    [Header("カラー設定")]
    [Tooltip("怖くないスタイリッシュなファイターカラー（半透明オレンジレッド）")]
    [SerializeField] private Color overlayColor = new Color(1f, 0.22f, 0.1f, 0.45f);

    private Image topImage;
    private Image bottomImage;
    private CanvasGroup canvasGroup;
    private static JustEvadeOverlayUI instance;

    public static JustEvadeOverlayUI Instance => instance;

    void Awake()
    {
        instance = this;
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();

        if (topCurtain != null) topImage = topCurtain.GetComponent<Image>();
        if (bottomCurtain != null) bottomImage = bottomCurtain.GetComponent<Image>();

        // 初期カラー設定と非表示
        if (topImage != null) topImage.color = overlayColor;
        if (bottomImage != null) bottomImage.color = overlayColor;
        canvasGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    /// <summary>
    /// ★ジャスト回避成立時：画面全体を半透明の赤で瞬時に覆う（上下の幕が合わさった状態）
    /// </summary>
    public void ShowJustEvadeOverlay()
    {
        gameObject.SetActive(true);
        canvasGroup.DOKill();
        topCurtain.DOKill();
        bottomCurtain.DOKill();

        // 上下の幕を中央でピッタリ合わせた初期位置にする
        topCurtain.anchoredPosition = new Vector2(0f, 270f);
        bottomCurtain.anchoredPosition = new Vector2(0f, -270f);

        // 瞬時にパッとフェードイン（スロー中でも動くようにSetUpdate(true)）
        canvasGroup.alpha = 1f;
    }

    /// <summary>
    /// ★カウンター入力時：上下の幕が「にゅっ」と開いて中央のラインが切り抜かれる！
    /// </summary>
    public void OpenSlitAndDisappear(float duration = 0.25f)
    {
        topCurtain.DOKill();
        bottomCurtain.DOKill();
        canvasGroup.DOKill();

        // ★上下の幕が外側へスライドして「にゅっ」と隙間が開く！
        topCurtain.DOAnchorPosY(750f, duration).SetEase(Ease.OutQuad).SetUpdate(true);
        bottomCurtain.DOAnchorPosY(-750f, duration).SetEase(Ease.OutQuad).SetUpdate(true);

        // 同時にフッとフェードアウトして非表示へ
        canvasGroup.DOFade(0f, duration).SetEase(Ease.InQuad).SetUpdate(true)
                   .OnComplete(() => gameObject.SetActive(false));
    }

    /// <summary>
    /// カウンターを出さずに時間切れになった場合のフェード消滅
    /// </summary>
    public void HideOverlay()
    {
        canvasGroup.DOKill();
        canvasGroup.DOFade(0f, 0.15f).SetUpdate(true)
                   .OnComplete(() => gameObject.SetActive(false));
    }
}