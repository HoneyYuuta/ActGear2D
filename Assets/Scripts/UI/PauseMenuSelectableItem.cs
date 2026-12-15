using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// メニュー内のボタン・スライダーにアタッチし、選択中の統一ハイライト（拡大＋シアン明滅）、
/// マウスホバーによる自動選択、および下部説明帯へのID通知を担当する汎用UIコンポーネント。
/// =========================================================================================
/// </summary>
public class PauseMenuSelectableItem : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [Header("下部説明テーブル用のID")]
    [SerializeField] private string descriptionId;
    [Header("選択時に表示するカーソル・枠（任意）")]
    [SerializeField] private GameObject highlightObject;

    [Header("選択ハイライト演出設定（案A：拡大＋明滅）")]
    [SerializeField] private float selectedScaleMultiplier = 1.06f;
    [SerializeField] private Color highlightColor = new Color(0.25f, 0.92f, 1f, 1f);
    [SerializeField] private float pulseSpeed = 5f;
    [SerializeField][Range(0f, 1f)] private float minBlend = 0.45f;
    [SerializeField][Range(0f, 1f)] private float maxBlend = 0.85f;
    [SerializeField] private bool expandFromLeftPivot = false;
    [SerializeField] private bool pulseToWhite = false;

    public string DescriptionId => descriptionId;

    private Action<PauseMenuSelectableItem> onSelectedCallback;
    private Selectable selectable;
    private Graphic targetGraphic;
    private TextMeshProUGUI fallbackLabel;
    private PauseMenuUI pauseMenuUI;

    private Vector3 baseScale = Vector3.one;
    private Color baseGraphicColor = Color.white;
    private Color baseLabelColor = Color.white;
    private bool useFallbackLabelColor = false;
    private bool isSelected = false;
    private bool isInitialized = false;

    // 初期スケール・グラフィック色の記録とColorTint競合防止設定
    void Awake()
    {
        EnsureInitialized();
    }

    // 左端基準で拡大するモードを設定
    public void SetExpandFromLeftPivot(bool enable)
    {
        expandFromLeftPivot = enable;
        if (enable && transform is RectTransform rt)
        {
            rt.pivot = new Vector2(0f, 0.5f);
        }
    }

    // 元の文字色・背景色を保ったまま白方向へ明るく明滅するモードを設定
    public void SetPulseToWhite(bool enable)
    {
        pulseToWhite = enable;
    }

    // 動的に塗り替えられた最新の背景色・文字色をベースカラーとして再記憶する
    public void RefreshBaseColors()
    {
        if (!isInitialized || isSelected) return;

        if (targetGraphic != null)
        {
            baseGraphicColor = targetGraphic.color;
            useFallbackLabelColor = (baseGraphicColor.a < 0.05f);
        }
        if (useFallbackLabelColor || targetGraphic == null)
        {
            if (fallbackLabel == null) fallbackLabel = GetComponentInChildren<TextMeshProUGUI>(true);
            if (fallbackLabel != null) baseLabelColor = fallbackLabel.color;
        }
    }

    // コンポーネント参照と初期視覚パラメータのキャッシュ
    private void EnsureInitialized()
    {
        if (isInitialized) return;
        isInitialized = true;

        if (expandFromLeftPivot && transform is RectTransform rt)
        {
            rt.pivot = new Vector2(0f, 0.5f);
        }

        selectable = GetComponent<Selectable>();
        pauseMenuUI = GetComponentInParent<PauseMenuUI>();
        baseScale = transform.localScale;

        if (highlightObject != null) highlightObject.SetActive(false);

        if (selectable != null)
        {
            targetGraphic = selectable.targetGraphic;
            if (targetGraphic != null)
            {
                baseGraphicColor = targetGraphic.color;
                useFallbackLabelColor = (baseGraphicColor.a < 0.05f);
            }

            // Unity標準のColorTintと自前ハイライトの乗算干渉を防ぎつつDisabled表現は維持
            if (selectable.transition == Selectable.Transition.ColorTint)
            {
                ColorBlock cb = selectable.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = Color.white;
                cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
                cb.selectedColor = Color.white;
                selectable.colors = cb;
            }
        }

        if (useFallbackLabelColor || targetGraphic == null)
        {
            fallbackLabel = GetComponentInChildren<TextMeshProUGUI>(true);
            if (fallbackLabel != null)
            {
                baseLabelColor = fallbackLabel.color;
            }
        }
    }

    // 親メニューから通知先コールバックを登録
    public void Bind(Action<PauseMenuSelectableItem> onSelected)
    {
        onSelectedCallback = onSelected;
    }

    // 選択中のみハイライトカラーをゆるやかに明滅させる
    void Update()
    {
        if (!isSelected) return;

        float t = Mathf.Lerp(minBlend, maxBlend, Mathf.PingPong(Time.unscaledTime * pulseSpeed, 1f));
        ApplyHighlightBlend(t);
    }

    // フォーカスが当たった時に最新色をベース記憶した上で拡大・ハイライト開始・説明通知
    public void OnSelect(BaseEventData eventData)
    {
        EnsureInitialized();
        if (!isSelected)
        {
            RefreshBaseColors();
        }
        isSelected = true;

        if (highlightObject != null) highlightObject.SetActive(true);

        transform.DOKill();
        transform.DOScale(baseScale * selectedScaleMultiplier, 0.1f).SetEase(Ease.OutQuad).SetUpdate(true);

        ApplyHighlightBlend(maxBlend);
        onSelectedCallback?.Invoke(this);
    }

    // フォーカスが外れた時に等倍・元の色へ戻す
    public void OnDeselect(BaseEventData eventData)
    {
        ResetVisualState();
    }

    // マウスカーソルが乗った時に即フォーカスを合わせる（入力待ち中やギア展開中の外項目はブロック）
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (pauseMenuUI != null)
        {
            if (pauseMenuUI.IsCapturingInput) return;
            if (pauseMenuUI.IsGearSlotOpen && !pauseMenuUI.IsActiveSlotButton(gameObject)) return;
        }
        if (selectable == null || !selectable.IsInteractable() || EventSystem.current == null) return;

        if (EventSystem.current.currentSelectedGameObject != gameObject)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }

    // 無効化時に選択状態・スケール・色を安全リセット
    void OnDisable()
    {
        ResetVisualState();
    }

    // スケールとカラーを非選択時の状態へ戻す
    private void ResetVisualState()
    {
        isSelected = false;
        if (highlightObject != null) highlightObject.SetActive(false);

        if (!isInitialized) return;

        transform.DOKill();
        transform.localScale = baseScale;

        if (useFallbackLabelColor)
        {
            if (fallbackLabel != null) fallbackLabel.color = baseLabelColor;
        }
        else if (targetGraphic != null)
        {
            targetGraphic.color = baseGraphicColor;
        }
    }

    // 指定したブレンド率でベース色とハイライト色（または白）を補間適用
    private void ApplyHighlightBlend(float blend)
    {
        Color targetHighlight = pulseToWhite ? Color.white : highlightColor;

        if (useFallbackLabelColor)
        {
            if (fallbackLabel != null)
            {
                fallbackLabel.color = Color.Lerp(baseLabelColor, targetHighlight, blend);
            }
        }
        else if (targetGraphic != null)
        {
            Color target = new Color(targetHighlight.r, targetHighlight.g, targetHighlight.b, Mathf.Max(baseGraphicColor.a, 0.75f));
            targetGraphic.color = Color.Lerp(baseGraphicColor, target, blend);
        }
    }
}