using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー内の各ボタン・スライダーにアタッチし、選択/ホバー時の視覚強調と
/// 下部説明帯への自動ID通知を担当するコンポーネント。
/// =========================================================================================
/// </summary>
public class PauseMenuSelectableItem : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [Header("下部説明テーブル用のID")]
    [SerializeField] private string descriptionId;
    [Header("選択時に表示するカーソル・枠（任意）")]
    [SerializeField] private GameObject highlightObject;

    public string DescriptionId => descriptionId;

    private Action<PauseMenuSelectableItem> onSelectedCallback;
    private Selectable selectable;

    // Selectable参照の取得と初期ハイライトOFF
    void Awake()
    {
        selectable = GetComponent<Selectable>();
        if (highlightObject != null) highlightObject.SetActive(false);
    }

    // 親メニューから通知先コールバックを登録
    public void Bind(Action<PauseMenuSelectableItem> onSelected)
    {
        onSelectedCallback = onSelected;
    }

    // ゲームパッド・キーボードで選択された時
    public void OnSelect(BaseEventData eventData)
    {
        if (highlightObject != null) highlightObject.SetActive(true);
        transform.DOKill(complete: true);
        transform.DOPunchScale(Vector3.one * 0.05f, 0.1f, vibrato: 1).SetUpdate(true);
        onSelectedCallback?.Invoke(this);
    }

    // 選択が外れた時
    public void OnDeselect(BaseEventData eventData)
    {
        if (highlightObject != null) highlightObject.SetActive(false);
    }

    // マウスカーソルが乗った時は即フォーカスを合わせて統一感を保つ
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (selectable != null && selectable.interactable && EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }

    // 有効化直後のハイライトリセット
    void OnDisable()
    {
        if (highlightObject != null) highlightObject.SetActive(false);
    }
}