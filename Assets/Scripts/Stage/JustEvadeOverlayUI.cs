using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ファイター×ファイターのジャスト回避・瞬動カウンター演出用UIクラス。
/// 
/// 主な担当機能：
/// 1. ジャスト回避成立時：画面全体を半透明の赤（オレンジレッド）で瞬時に覆う
/// 2. ★斜めスリット＆高さ完全一致演出：
///    プレイヤーと敵の中点座標を計算し、Rotatorをその位置へ自動配置！
///    画面の下にいようが空中にいようが、寸分の狂いもなく2人を挟むスリットが「にゅっ」と開く！
/// 3. カウンター攻撃が終わるまで幅を維持し、攻撃終了時にサッとフェードアウト
/// =========================================================================================
/// </summary>
public class JustEvadeOverlayUI : MonoBehaviour
{
    [Header("スリットパーツ（回転コンテナと上下の幕）")]
    [Tooltip("角度と位置を合わせるコンテナ（Rotator）")]
    [SerializeField] private RectTransform rotator;
    [Tooltip("上の赤い幕")]
    [SerializeField] private RectTransform topCurtain;
    [Tooltip("下の赤い幕")]
    [SerializeField] private RectTransform bottomCurtain;

    [Header("カラー＆サイズ設定")]
    [Tooltip("スタイリッシュな半透明オレンジレッド")]
    [SerializeField] private Color overlayColor = new Color(1f, 0.22f, 0.1f, 0.45f);
    [Tooltip("切り抜くスリットの隙間（高さ）。プレイヤーと敵のサイズに合わせて広げます")]
    [SerializeField] private float slitGapHeight = 240f;

    private Image topImage;
    private Image bottomImage;
    private CanvasGroup canvasGroup;
    private RectTransform canvasRect;
    private static JustEvadeOverlayUI instance;

    public static JustEvadeOverlayUI Instance => instance;

    void Awake()
    {
        instance = this;
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();

        Canvas rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null) canvasRect = rootCanvas.GetComponent<RectTransform>();

        if (topCurtain != null) topImage = topCurtain.GetComponent<Image>();
        if (bottomCurtain != null) bottomImage = bottomCurtain.GetComponent<Image>();

        if (topImage != null) topImage.color = overlayColor;
        if (bottomImage != null) bottomImage.color = overlayColor;

        ResetCurtainsToCenter();
        canvasGroup.alpha = 0f;
        gameObject.SetActive(false);
    }

    private void ResetCurtainsToCenter()
    {
        if (topCurtain != null) topCurtain.anchoredPosition = new Vector2(0f, 1000f);
        if (bottomCurtain != null) bottomCurtain.anchoredPosition = new Vector2(0f, -1000f);
        if (rotator != null)
        {
            rotator.anchoredPosition = Vector2.zero;
            rotator.localRotation = Quaternion.identity;
        }
    }

    public void ShowJustEvadeOverlay()
    {
        gameObject.SetActive(true);
        canvasGroup.DOKill();
        if (rotator != null) rotator.DOKill();
        if (topCurtain != null) topCurtain.DOKill();
        if (bottomCurtain != null) bottomCurtain.DOKill();

        ResetCurtainsToCenter();
        canvasGroup.alpha = 1f;
    }

    /// <summary>
    /// ★プレイヤーと敵の中点の位置と斜め角度を計算し、ピッタリの位置でスリットを開く！
    /// </summary>
    public void OpenSlitTowardsTarget(Vector3 playerWorldPos, Vector3 targetWorldPos, float duration = 0.2f)
    {
        Camera cam = Camera.main;
        if (cam == null || canvasRect == null || rotator == null) return;

        // 1. プレイヤーと敵のスクリーン座標を取得
        Vector3 screenP = cam.WorldToScreenPoint(playerWorldPos);
        Vector3 screenT = cam.WorldToScreenPoint(targetWorldPos);

        // 2. プレイヤーと敵の「中点」のスクリーン座標
        Vector3 screenCenter = (screenP + screenT) * 0.5f;

        // ★3. 中点のスクリーン座標を、Canvas内のローカル座標に変換してRotatorをその位置へ移動！
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenCenter, null, out Vector2 localCenterPoint))
        {
            rotator.anchoredPosition = localCenterPoint; // 2人の高さにピッタリ合わせる！
        }

        // 4. 2点間の角度（斜め角度）を計算して回転
        Vector2 diff = screenT - screenP;
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
        rotator.localRotation = Quaternion.Euler(0f, 0f, angle);

        // ★5. 2人の体を挟むように、上下の幕が「にゅっ」と開く！
        float openOffset = slitGapHeight * 0.5f;
        if (topCurtain != null)
        {
            topCurtain.DOAnchorPosY(1000f + openOffset, duration).SetEase(Ease.OutQuad).SetUpdate(true);
        }
        if (bottomCurtain != null)
        {
            bottomCurtain.DOAnchorPosY(-1000f - openOffset, duration).SetEase(Ease.OutQuad).SetUpdate(true);
        }
    }

    public void FadeOutAndHide(float duration = 0.15f)
    {
        canvasGroup.DOKill();
        canvasGroup.DOFade(0f, duration).SetEase(Ease.InQuad).SetUpdate(true)
                   .OnComplete(() =>
                   {
                       gameObject.SetActive(false);
                       ResetCurtainsToCenter();
                   });
    }

    public void HideOverlay() => FadeOutAndHide(0.1f);
}