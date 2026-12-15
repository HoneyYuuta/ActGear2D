using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー全体の4タブ切り替え・ギア展開＆収納選択・ライフタンクアイコン表示・
/// ESCAPEサブメニュー・確認ダイアログ・オプション画面・長文横スクロール説明帯・
/// フォーカス維持を統括するUIクラス。
/// =========================================================================================
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    [Header("背景・説明データ")]
    [SerializeField] private DiagonalGradientBackground gradientBackground;
    [SerializeField] private PauseDescriptionTable descriptionTable;
    [SerializeField] private TextMeshProUGUI footerDescriptionText;
    [SerializeField] private float footerMarqueeWaitTime = 1.2f;
    [SerializeField] private float footerMarqueeSpeed = 140f;
    [SerializeField] private float footerMarqueePadding = 32f;

    [Header("上部タブ設定（0:STATUS 1:GUIDE 2:KEY CONFIG 3:OPTION）")]
    [SerializeField] private GameObject[] tabPanels = new GameObject[4];
    [SerializeField] private Button[] tabHeaderButtons = new Button[4];
    [SerializeField] private Selectable[] tabFirstSelectables = new Selectable[4];
    [SerializeField] private Color activeTabColor = new Color(0.2f, 0.9f, 1f);
    [SerializeField] private Color inactiveTabColor = new Color(0.6f, 0.65f, 0.75f);

    [Header("① デフォルトメニュー：ボタン＆ギア展開UI（左:Balance / 中:Fighter / 右:Armor）")]
    [SerializeField] private Button mainGearButton;
    [SerializeField] private Button mainSlotPrevButton;
    [SerializeField] private Button mainSlotCurrentButton;
    [SerializeField] private Button mainSlotNextButton;

    [SerializeField] private Button subGearButton;
    [SerializeField] private Button subSlotPrevButton;
    [SerializeField] private Button subSlotCurrentButton;
    [SerializeField] private Button subSlotNextButton;

    [SerializeField] private float slotTweenDuration = 0.2f;
    [SerializeField] private float gearExpandSpacing = 135f;
    [SerializeField] private float closedGearFontScale = 1.5f;

    [SerializeField] private Button lifeTankButton;
    [SerializeField] private Transform lifeTankIconContainer;
    [SerializeField] private GameObject lifeTankIconTemplate;
    [SerializeField] private GameObject lifeTankEmptyLabel;

    [SerializeField] private Button escapeMenuButton;
    [SerializeField] private Button resumeButton;

    [Header("① 右側シナジー解説カード")]
    [SerializeField] private TextMeshProUGUI synergyTitleText;
    [SerializeField] private TextMeshProUGUI synergyDetailText;

    [Header("① ESCAPEサブメニュー ＆ 確認ダイアログ")]
    [SerializeField] private GameObject escapeSubPanel;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button titleButton;
    [SerializeField] private Button escapeBackButton;

    [SerializeField] private GameObject confirmDialogPanel;
    [SerializeField] private TextMeshProUGUI confirmMessageText;
    [SerializeField] private Button confirmYesButton;
    [SerializeField] private Button confirmNoButton;

    [Header("④ オプション画面（スライダー）")]
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private TextMeshProUGUI masterVolumeText;
    [SerializeField] private Slider bgmVolumeSlider;
    [SerializeField] private TextMeshProUGUI bgmVolumeText;
    [SerializeField] private Slider seVolumeSlider;
    [SerializeField] private TextMeshProUGUI seVolumeText;

    [Header("② ガイド画面")]
    [SerializeField] private GuidePanelUI guidePanelUI;

    [Header("③ キーコンフィグ画面")]
    [SerializeField] private KeyConfigPanelUI keyConfigPanelUI;

    private enum ConfirmActionType { None, Retry, Restart, Title }
    private enum GearSlotTarget { None, Main, Sub }

    private int currentTabIndex = 0;
    private GameObject lastValidSelectedObject;
    private ConfirmActionType pendingConfirmAction = ConfirmActionType.None;
    private GearSlotTarget activeSlotTarget = GearSlotTarget.None;

    private readonly List<GameObject> spawnedLifeTankIcons = new List<GameObject>();

    private Button[] mainGearButtons;
    private Button[] subGearButtons;
    private Vector2[] mainSlotPositions = new Vector2[3];
    private Vector2[] subSlotPositions = new Vector2[3];
    private bool isMainLayoutCaptured = false;
    private bool isSubLayoutCaptured = false;
    private float mainExpandedFontSize = 24f;
    private float mainClosedFontSize = 36f;
    private float subExpandedFontSize = 24f;
    private float subClosedFontSize = 36f;
    private Sequence slotAnimSequence;

    private GearManager gearManager;
    private PlayerHealth playerHealth;

    private RectTransform footerTextRect;
    private RectTransform footerBarRect;
    private Vector3 footerDefaultLocalPos;
    private TextAlignmentOptions footerDefaultAlignment;
    private TextWrappingModes footerDefaultWrapping;
    private TextOverflowModes footerDefaultOverflow;
    private bool isFooterInitialized = false;
    private bool isFooterMarqueeActive = false;
    private float footerMarqueeStartX = 0f;
    private float footerMarqueeEndX = 0f;
    private float footerMarqueeTimer = 0f;
    private float footerMarqueeScrollDuration = 0f;
    private string lastFooterText = string.Empty;

    public bool IsCapturingInput { get; set; } = false;
    public bool IsGearSlotOpen => activeSlotTarget != GearSlotTarget.None;

    // 指定オブジェクトが現在展開中の3ギアボタンのいずれかか判定
    public bool IsActiveSlotButton(GameObject obj)
    {
        if (obj == null || activeSlotTarget == GearSlotTarget.None) return false;
        Button[] buttons = (activeSlotTarget == GearSlotTarget.Main) ? mainGearButtons : subGearButtons;
        if (buttons == null) return false;

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] != null && buttons[i].gameObject == obj) return true;
        }
        return false;
    }

    // 初期イベントバインドとテンプレート非表示化
    void Awake()
    {
        if (lifeTankIconTemplate != null) lifeTankIconTemplate.SetActive(false);
        if (guidePanelUI == null) guidePanelUI = GetComponentInChildren<GuidePanelUI>(true);
        if (keyConfigPanelUI == null) keyConfigPanelUI = GetComponentInChildren<KeyConfigPanelUI>(true);

        mainGearButtons = new Button[] { mainSlotPrevButton, mainSlotCurrentButton, mainSlotNextButton };
        subGearButtons = new Button[] { subSlotPrevButton, subSlotCurrentButton, subSlotNextButton };

        InitializeFooterMarquee();
        SetupButtonListeners();
        ApplyAllGearButtonLabels();
        BindSelectableItems();
    }

    // 各種ボタン・ギアスロット・スライダーのイベント接続
    private void SetupButtonListeners()
    {
        for (int i = 0; i < tabHeaderButtons.Length; i++)
        {
            int tabIdx = i;
            if (tabHeaderButtons[i] != null)
            {
                tabHeaderButtons[i].onClick.AddListener(() => OnHeaderTabClicked(tabIdx));
            }
        }

        if (mainGearButton != null) mainGearButton.onClick.AddListener(() => ToggleGearSlot(GearSlotTarget.Main));
        if (subGearButton != null) subGearButton.onClick.AddListener(() => ToggleGearSlot(GearSlotTarget.Sub));

        for (int i = 0; i < 3; i++)
        {
            GearType gear = (GearType)i;
            if (mainGearButtons[i] != null)
            {
                mainGearButtons[i].onClick.AddListener(() => OnGearOptionChosen(GearSlotTarget.Main, gear));
            }
            if (subGearButtons[i] != null)
            {
                subGearButtons[i].onClick.AddListener(() => OnGearOptionChosen(GearSlotTarget.Sub, gear));
            }
        }

        if (lifeTankButton != null) lifeTankButton.onClick.AddListener(OnClickLifeTank);
        if (escapeMenuButton != null) escapeMenuButton.onClick.AddListener(OpenEscapeSubMenu);
        if (resumeButton != null) resumeButton.onClick.AddListener(() => PauseManager.Instance?.ClosePause());

        if (retryButton != null) retryButton.onClick.AddListener(() => OpenConfirmDialog(ConfirmActionType.Retry, "直前の中間ポイントからリトライしますか？"));
        if (restartButton != null) restartButton.onClick.AddListener(() => OpenConfirmDialog(ConfirmActionType.Restart, "ステージを最初からやり直しますか？"));
        if (titleButton != null) titleButton.onClick.AddListener(() => OpenConfirmDialog(ConfirmActionType.Title, "タイトル画面へ戻りますか？"));
        if (escapeBackButton != null) escapeBackButton.onClick.AddListener(CloseEscapeSubMenu);

        if (confirmYesButton != null) confirmYesButton.onClick.AddListener(ExecutePendingConfirmAction);
        if (confirmNoButton != null) confirmNoButton.onClick.AddListener(CloseConfirmDialog);

        if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
        if (bgmVolumeSlider != null) bgmVolumeSlider.onValueChanged.AddListener(OnBgmVolumeChanged);
        if (seVolumeSlider != null) seVolumeSlider.onValueChanged.AddListener(OnSeVolumeChanged);
    }

    // 子孫の全Selectableへ統一ハイライトを自動付与し説明更新コールバックを紐づけ
    private void BindSelectableItems()
    {
        Selectable[] allSelectables = GetComponentsInChildren<Selectable>(true);
        foreach (var sel in allSelectables)
        {
            if (sel == null || IsHeaderTabButton(sel)) continue;

            PauseMenuSelectableItem item = sel.GetComponent<PauseMenuSelectableItem>();
            if (item == null)
            {
                item = sel.gameObject.AddComponent<PauseMenuSelectableItem>();
            }
            if (IsAnyGearOptionButton(sel.gameObject))
            {
                item.SetPulseToWhite(true);
            }
            item.Bind(OnItemSelected);
        }
    }

    // メイン・サブの3ギア選択肢ボタンのいずれかか判定
    private bool IsAnyGearOptionButton(GameObject obj)
    {
        if (obj == null) return false;
        if (mainGearButtons != null)
        {
            for (int i = 0; i < mainGearButtons.Length; i++)
            {
                if (mainGearButtons[i] != null && mainGearButtons[i].gameObject == obj) return true;
            }
        }
        if (subGearButtons != null)
        {
            for (int i = 0; i < subGearButtons.Length; i++)
            {
                if (subGearButtons[i] != null && subGearButtons[i].gameObject == obj) return true;
            }
        }
        return false;
    }

    // ポーズを開いた瞬間の初期化（スロット収納・最新ステータス反映・背景演出再生）
    public void OnPauseOpened()
    {
        if (gearManager == null) gearManager = FindAnyObjectByType<GearManager>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();

        activeSlotTarget = GearSlotTarget.None;
        lastFooterText = string.Empty;
        if (escapeSubPanel != null) escapeSubPanel.SetActive(false);
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(false);
        pendingConfirmAction = ConfirmActionType.None;

        SwitchTab(0, playSound: false);
        EnsureSlotLayoutsCaptured();
        ApplyAllGearButtonLabels();
        SnapAllSlotsClosedImmediate();
        RefreshStatusAndGearView();
        RefreshOptionSliders();

        if (gradientBackground != null) gradientBackground.PlayOpenTransition();
    }

    // ポーズ終了時のクリーンアップ
    public void OnPauseClosed()
    {
        slotAnimSequence?.Kill();
        activeSlotTarget = GearSlotTarget.None;
        SnapAllSlotsClosedImmediate();
        if (guidePanelUI != null) guidePanelUI.OnTabClosed();
        if (keyConfigPanelUI != null) keyConfigPanelUI.OnTabClosed();
        if (escapeSubPanel != null) escapeSubPanel.SetActive(false);
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(false);
        pendingConfirmAction = ConfirmActionType.None;
    }

    // ポーズ中のタブ切替・キャンセル・フォーカス維持・説明文スクロールを処理
    void Update()
    {
        if (!PauseManager.IsPaused) return;

        UpdateFooterMarquee();

        if (IsCapturingInput) return;

        MaintainEventSystemFocus();

        // キャンセル（ゲームパッドB / ○）でスロットやサブ画面を閉じる
        if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
        {
            if (HandleCancelOrBack()) return;
            PauseManager.Instance?.ClosePause();
            return;
        }

        // ギア展開中・モーダル表示中は上部タブ切り替えを行わない
        bool isLockedBySubFlow = (activeSlotTarget != GearSlotTarget.None) ||
                                 (confirmDialogPanel != null && confirmDialogPanel.activeSelf) ||
                                 (escapeSubPanel != null && escapeSubPanel.activeSelf);
        if (isLockedBySubFlow) return;

        // タブ切り替え（LB/RB または Q/E）
        bool prevTab =
            (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);
        bool nextTab =
            (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);

        if (prevTab)
        {
            SwitchTab((currentTabIndex + tabPanels.Length - 1) % tabPanels.Length);
            return;
        }
        if (nextTab)
        {
            SwitchTab((currentTabIndex + 1) % tabPanels.Length);
            return;
        }
    }

    // Esc / Start / B等から呼ばれる「1つ戻る」処理（戻ったならtrueを返す）
    public bool HandleCancelOrBack()
    {
        if (activeSlotTarget != GearSlotTarget.None)
        {
            CloseGearSlotWithoutChange();
            return true;
        }
        if (confirmDialogPanel != null && confirmDialogPanel.activeSelf)
        {
            CloseConfirmDialog();
            return true;
        }
        if (escapeSubPanel != null && escapeSubPanel.activeSelf)
        {
            CloseEscapeSubMenu();
            return true;
        }
        if (currentTabIndex == 2 && keyConfigPanelUI != null && keyConfigPanelUI.HandleBackToLeftTab())
        {
            return true;
        }
        return false;
    }

    // タブ切り替え
    public void SwitchTab(int tabIndex, bool playSound = true)
    {
        if (tabPanels == null || tabIndex < 0 || tabIndex >= tabPanels.Length) return;

        if (activeSlotTarget != GearSlotTarget.None)
        {
            slotAnimSequence?.Kill();
            activeSlotTarget = GearSlotTarget.None;
            SnapAllSlotsClosedImmediate();
        }
        if (currentTabIndex == 1 && tabIndex != 1 && guidePanelUI != null)
        {
            guidePanelUI.OnTabClosed();
        }
        if (currentTabIndex == 2 && tabIndex != 2 && keyConfigPanelUI != null)
        {
            keyConfigPanelUI.OnTabClosed();
        }

        currentTabIndex = tabIndex;
        for (int i = 0; i < tabPanels.Length; i++)
        {
            if (tabPanels[i] != null) tabPanels[i].SetActive(i == currentTabIndex);

            if (i < tabHeaderButtons.Length && tabHeaderButtons[i] != null)
            {
                var label = tabHeaderButtons[i].GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.color = (i == currentTabIndex) ? activeTabColor : inactiveTabColor;
            }
        }

        if (playSound && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }

        if (tabIndex < tabFirstSelectables.Length && tabFirstSelectables[tabIndex] != null)
        {
            SelectObject(tabFirstSelectables[tabIndex].gameObject);
        }

        if (currentTabIndex == 0)
        {
            EnsureSlotLayoutsCaptured();
            SnapAllSlotsClosedImmediate();
        }
        else if (currentTabIndex == 1 && guidePanelUI != null)
        {
            guidePanelUI.OnTabOpened();
        }
        else if (currentTabIndex == 2 && keyConfigPanelUI != null)
        {
            keyConfigPanelUI.OnTabOpened();
        }
    }

    // 初回アクティブ時にHorizontalLayoutGroupから座標を取得し展開幅・文字サイズを設定
    private void EnsureSlotLayoutsCaptured()
    {
        if (!isMainLayoutCaptured)
        {
            isMainLayoutCaptured = CaptureSingleSlotLayout(mainGearButtons, mainSlotPositions, out mainExpandedFontSize, out mainClosedFontSize);
        }
        if (!isSubLayoutCaptured)
        {
            isSubLayoutCaptured = CaptureSingleSlotLayout(subGearButtons, subSlotPositions, out subExpandedFontSize, out subClosedFontSize);
        }
    }

    // 3つのギアボタンの配置座標・サイズを記憶しHorizontalLayoutGroupを停止
    private bool CaptureSingleSlotLayout(Button[] buttons, Vector2[] positions, out float expandedSize, out float closedSize)
    {
        expandedSize = 24f;
        closedSize = 36f;

        if (buttons == null || buttons.Length < 3 || buttons[0] == null || buttons[1] == null || buttons[2] == null)
        {
            return false;
        }

        var prevTmp = buttons[0].GetComponentInChildren<TextMeshProUGUI>(true);
        var curTmp = buttons[1].GetComponentInChildren<TextMeshProUGUI>(true);
        if (prevTmp != null) expandedSize = prevTmp.fontSize;
        float curFontSize = (curTmp != null) ? curTmp.fontSize : expandedSize;
        closedSize = Mathf.Max(curFontSize, expandedSize * closedGearFontScale);

        Transform parent = buttons[0].transform.parent;
        if (parent == null || !parent.gameObject.activeInHierarchy) return false;

        for (int i = 0; i < 3; i++) buttons[i].gameObject.SetActive(true);

        RectTransform parentRect = parent as RectTransform;
        HorizontalLayoutGroup hlg = parent.GetComponent<HorizontalLayoutGroup>();
        if (hlg != null && parentRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(parentRect);

            Vector2[] capturedSizes = new Vector2[3];
            for (int i = 0; i < 3; i++)
            {
                RectTransform rt = buttons[i].GetComponent<RectTransform>();
                positions[i] = rt.anchoredPosition;
                capturedSizes[i] = rt.rect.size;
            }

            hlg.enabled = false;

            for (int i = 0; i < 3; i++)
            {
                RectTransform rt = buttons[i].GetComponent<RectTransform>();
                rt.sizeDelta = capturedSizes[i];
            }
        }
        else
        {
            for (int i = 0; i < 3; i++)
            {
                RectTransform rt = buttons[i].GetComponent<RectTransform>();
                positions[i] = rt.anchoredPosition;
            }
        }

        // 重なりを防ぐため、中央座標を基準に十分な間隔で左・中・右の位置を確定する
        Vector2 center = positions[1];
        float actualSpacing = Mathf.Max(Mathf.Abs(positions[2].x - positions[1].x), gearExpandSpacing);
        positions[0] = new Vector2(center.x - actualSpacing, center.y);
        positions[1] = center;
        positions[2] = new Vector2(center.x + actualSpacing, center.y);

        for (int i = 0; i < 3; i++)
        {
            RectTransform rt = buttons[i].GetComponent<RectTransform>();
            rt.anchoredPosition = positions[i];
        }

        return true;
    }

    // 全ギアボタンの固定ラベル（BALANCE / FIGHTER / ARMOR）と折り返し無効を設定
    private void ApplyAllGearButtonLabels()
    {
        for (int i = 0; i < 3; i++)
        {
            GearType gear = (GearType)i;
            string label = GetGearLabel(gear);
            Color color = GetGearThemeColor(gear);
            SetSlotButtonText(mainGearButtons[i], label, color);
            SetSlotButtonText(subGearButtons[i], label, color);
        }
    }

    // グループ内の全ボタンへ指定フォントサイズを適用
    private void ApplyGearGroupFontSize(Button[] buttons, float fontSize)
    {
        if (buttons == null) return;
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;
            var tmp = buttons[i].GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.enableAutoSizing = false;
                tmp.fontSize = fontSize;
            }
        }
    }

    // 全ギアスロットを即座に収納済み状態（現在装備ギアのみ大きく中央表示）へ戻す
    private void SnapAllSlotsClosedImmediate()
    {
        GearType currentMain = (gearManager != null && gearManager.CurrentMainGear != null) ? gearManager.CurrentMainGear.gearType : GearType.Balance;
        GearType currentSub = (gearManager != null && gearManager.CurrentSubGear != null) ? gearManager.CurrentSubGear.gearType : GearType.Balance;

        SnapSingleSlotClosed(mainGearButtons, mainSlotPositions, isMainLayoutCaptured, currentMain, mainExpandedFontSize, mainClosedFontSize);
        SnapSingleSlotClosed(subGearButtons, subSlotPositions, isSubLayoutCaptured, currentSub, subExpandedFontSize, subClosedFontSize);
    }

    // 1グループのスロットを即座に中央収納状態へ整える
    private void SnapSingleSlotClosed(Button[] buttons, Vector2[] positions, bool layoutReady, GearType equippedGear, float expandedSize, float closedSize)
    {
        if (buttons == null || buttons.Length < 3) return;
        int equippedIdx = (int)equippedGear;

        for (int i = 0; i < 3; i++)
        {
            if (buttons[i] == null) continue;
            RectTransform rt = buttons[i].GetComponent<RectTransform>();
            rt.DOKill();
            if (layoutReady) rt.anchoredPosition = positions[1];
            buttons[i].interactable = false;

            var tmp = buttons[i].GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
            {
                tmp.enableAutoSizing = false;
                tmp.fontSize = (i == equippedIdx) ? closedSize : expandedSize;
            }

            buttons[i].gameObject.SetActive(i == equippedIdx);
        }

        if (buttons[equippedIdx] != null)
        {
            buttons[equippedIdx].transform.SetAsLastSibling();
        }
    }

    // メイン／サブギアの展開トグル
    private void ToggleGearSlot(GearSlotTarget target)
    {
        if (activeSlotTarget == target)
        {
            CloseGearSlotWithoutChange();
            return;
        }

        if (activeSlotTarget != GearSlotTarget.None)
        {
            slotAnimSequence?.Kill();
            SnapAllSlotsClosedImmediate();
        }

        OpenGearSlot(target);
    }

    // 指定ギアグループを現在装備中のギアが中央から押し出すように左右へ展開する
    private void OpenGearSlot(GearSlotTarget target)
    {
        EnsureSlotLayoutsCaptured();
        activeSlotTarget = target;

        bool isMain = (target == GearSlotTarget.Main);
        Button[] buttons = isMain ? mainGearButtons : subGearButtons;
        Vector2[] positions = isMain ? mainSlotPositions : subSlotPositions;
        bool layoutReady = isMain ? isMainLayoutCaptured : isSubLayoutCaptured;
        float expandedSize = isMain ? mainExpandedFontSize : subExpandedFontSize;

        GearType equippedGear = GetEquippedGearType(target);
        int equippedIdx = (int)equippedGear;

        // 展開中は3つとも同じサイズ・本来のギアカラーへ整える
        ApplyAllGearButtonLabels();
        ApplyGearGroupFontSize(buttons, expandedSize);

        slotAnimSequence?.Kill();
        slotAnimSequence = DOTween.Sequence().SetUpdate(true);

        for (int i = 0; i < 3; i++)
        {
            if (buttons[i] == null) continue;
            RectTransform rt = buttons[i].GetComponent<RectTransform>();
            rt.DOKill();
            if (layoutReady) rt.anchoredPosition = positions[1];
            buttons[i].gameObject.SetActive(true);
            buttons[i].interactable = true;

            var selectableItem = buttons[i].GetComponent<PauseMenuSelectableItem>();
            if (selectableItem != null) selectableItem.RefreshBaseColors();
        }

        // 現在装備ギアを最前面に配置してから、裏のギアと合わせて左・中・右へ展開
        if (buttons[equippedIdx] != null)
        {
            buttons[equippedIdx].transform.SetAsLastSibling();
        }

        SetupExpandedGearNavigation(buttons);

        if (layoutReady)
        {
            for (int i = 0; i < 3; i++)
            {
                if (buttons[i] == null) continue;
                RectTransform rt = buttons[i].GetComponent<RectTransform>();
                slotAnimSequence.Join(rt.DOAnchorPos(positions[i], slotTweenDuration).SetEase(Ease.OutBack));
            }
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        if (buttons[equippedIdx] != null)
        {
            SelectObject(buttons[equippedIdx].gameObject);
            UpdateFooterForGearConcept(equippedGear);
        }
    }

    // 展開中の3ギアボタンへ「上下完全無効・左右ループ」のNavigationを設定
    private void SetupExpandedGearNavigation(Button[] buttons)
    {
        if (buttons == null || buttons.Length < 3) return;

        for (int i = 0; i < 3; i++)
        {
            if (buttons[i] == null) continue;
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnLeft = buttons[(i + 2) % 3];
            nav.selectOnRight = buttons[(i + 1) % 3];
            nav.selectOnUp = null;
            nav.selectOnDown = null;
            buttons[i].navigation = nav;
        }
    }

    // 展開中のギアボタンが決定された時の切り替え・収納処理
    private void OnGearOptionChosen(GearSlotTarget target, GearType chosenGear)
    {
        if (activeSlotTarget != target) return;

        if (gearManager != null)
        {
            if (target == GearSlotTarget.Main) gearManager.SetMainGear((int)chosenGear);
            else gearManager.SetSubGear((int)chosenGear);
        }

        RefreshStatusAndGearView(playBackgroundWave: true, waveFromTopLeft: target == GearSlotTarget.Main);
        CloseGearSlotWithAnimation(target, chosenGear);
    }

    // キャンセル時：ギア変更せず現在の装備ギアを前面にして収納
    private void CloseGearSlotWithoutChange()
    {
        if (activeSlotTarget == GearSlotTarget.None) return;
        GearType currentEquipped = GetEquippedGearType(activeSlotTarget);
        CloseGearSlotWithAnimation(activeSlotTarget, currentEquipped);
    }

    // 選択されたギアを最前面にして左右のギアを中央へ重ねて収納する
    private void CloseGearSlotWithAnimation(GearSlotTarget target, GearType frontGear)
    {
        activeSlotTarget = GearSlotTarget.None;

        bool isMain = (target == GearSlotTarget.Main);
        Button[] buttons = isMain ? mainGearButtons : subGearButtons;
        Vector2[] positions = isMain ? mainSlotPositions : subSlotPositions;
        bool layoutReady = isMain ? isMainLayoutCaptured : isSubLayoutCaptured;
        float closedSize = isMain ? mainClosedFontSize : subClosedFontSize;
        int frontIdx = (int)frontGear;

        // フォーカスを元のギアボタンへ戻してからボタン群を操作不可にする
        Button returnBtn = isMain ? mainGearButton : subGearButton;
        if (returnBtn != null) SelectObject(returnBtn.gameObject);

        for (int i = 0; i < 3; i++)
        {
            if (buttons[i] != null) buttons[i].interactable = false;
        }

        if (buttons[frontIdx] != null)
        {
            buttons[frontIdx].transform.SetAsLastSibling();
        }

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        slotAnimSequence?.Kill();
        slotAnimSequence = DOTween.Sequence().SetUpdate(true);

        if (layoutReady)
        {
            for (int i = 0; i < 3; i++)
            {
                if (buttons[i] == null) continue;
                RectTransform rt = buttons[i].GetComponent<RectTransform>();
                rt.DOKill();
                slotAnimSequence.Join(rt.DOAnchorPos(positions[1], slotTweenDuration * 0.85f).SetEase(Ease.InQuad));
            }
        }

        slotAnimSequence.OnComplete(() =>
        {
            for (int i = 0; i < 3; i++)
            {
                if (buttons[i] == null) continue;
                bool isFront = (i == frontIdx);
                buttons[i].gameObject.SetActive(isFront);
                if (isFront)
                {
                    var tmp = buttons[i].GetComponentInChildren<TextMeshProUGUI>(true);
                    if (tmp != null)
                    {
                        tmp.enableAutoSizing = false;
                        tmp.fontSize = closedSize;
                    }
                }
            }
        });
    }

    // 指定グループの現在装備中のGearTypeを取得
    private GearType GetEquippedGearType(GearSlotTarget target)
    {
        if (gearManager == null) return GearType.Balance;
        if (target == GearSlotTarget.Main && gearManager.CurrentMainGear != null)
        {
            return gearManager.CurrentMainGear.gearType;
        }
        if (target == GearSlotTarget.Sub && gearManager.CurrentSubGear != null)
        {
            return gearManager.CurrentSubGear.gearType;
        }
        return GearType.Balance;
    }

    // ライフタンク・シナジー・背景グラデーションを最新状態へ更新
    public void RefreshStatusAndGearView()
    {
        RefreshStatusAndGearView(playBackgroundWave: false, waveFromTopLeft: true);
    }

    // ライフタンク・シナジー・背景グラデーション更新（ギア変更時は方向付き波演出を実行）
    private void RefreshStatusAndGearView(bool playBackgroundWave, bool waveFromTopLeft)
    {
        RefreshLifeTankIcons();

        if (gearManager != null && gearManager.CurrentMainGear != null && gearManager.CurrentSubGear != null)
        {
            GearType mainType = gearManager.CurrentMainGear.gearType;
            GearType subType = gearManager.CurrentSubGear.gearType;

            if (gradientBackground != null)
            {
                Color mainColor = GetGearThemeColor(mainType);
                Color subColor = GetGearThemeColor(subType);

                if (playBackgroundWave)
                {
                    gradientBackground.UpdateColorsWithWave(mainColor, subColor, waveFromTopLeft);
                }
                else
                {
                    gradientBackground.UpdateColors(mainColor, subColor);
                }
            }

            if (descriptionTable != null)
            {
                descriptionTable.GetSynergyInfo(mainType, subType, out string sTitle, out string sDetail);
                if (synergyTitleText != null) synergyTitleText.text = sTitle;
                if (synergyDetailText != null) synergyDetailText.text = sDetail;
            }
        }
    }

    // スロットボタンテキスト・テーマカラー・改行無効を設定
    private void SetSlotButtonText(Button btn, string label, Color color)
    {
        if (btn == null) return;
        var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp != null)
        {
            tmp.text = label;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.alignment = TextAlignmentOptions.Center;
        }
    }

    // ライフタンクの所持数に応じてアイコンを並べて更新
    private void RefreshLifeTankIcons()
    {
        int count = GameSessionData.ETankCount;

        if (lifeTankButton != null)
        {
            bool canUse = count > 0 && playerHealth != null && playerHealth.CurrentHp < playerHealth.MaxHp;
            lifeTankButton.interactable = canUse;
        }

        if (lifeTankEmptyLabel != null)
        {
            lifeTankEmptyLabel.SetActive(count <= 0);
        }

        if (lifeTankIconContainer != null && lifeTankIconTemplate != null)
        {
            while (spawnedLifeTankIcons.Count < count)
            {
                GameObject icon = Instantiate(lifeTankIconTemplate, lifeTankIconContainer);
                spawnedLifeTankIcons.Add(icon);
            }

            for (int i = 0; i < spawnedLifeTankIcons.Count; i++)
            {
                if (spawnedLifeTankIcons[i] != null)
                {
                    spawnedLifeTankIcons[i].SetActive(i < count);
                }
            }
        }

        SetupStatusNavigation();
    }

    // STATUS画面左列の縦ループおよびESCAPE・RESUME間の横ループナビゲーションを設定
    private void SetupStatusNavigation()
    {
        bool canUseLifeTank = (lifeTankButton != null && lifeTankButton.interactable);
        Selectable bottomEntry = (escapeMenuButton != null) ? (Selectable)escapeMenuButton : resumeButton;
        Selectable aboveBottom = canUseLifeTank ? (Selectable)lifeTankButton : subGearButton;

        if (mainGearButton != null)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = bottomEntry;
            nav.selectOnDown = subGearButton;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            mainGearButton.navigation = nav;
        }

        if (subGearButton != null)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = mainGearButton;
            nav.selectOnDown = canUseLifeTank ? (Selectable)lifeTankButton : bottomEntry;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            subGearButton.navigation = nav;
        }

        if (lifeTankButton != null)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = subGearButton;
            nav.selectOnDown = bottomEntry;
            nav.selectOnLeft = null;
            nav.selectOnRight = null;
            lifeTankButton.navigation = nav;
        }

        if (escapeMenuButton != null)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = aboveBottom;
            nav.selectOnDown = mainGearButton;
            nav.selectOnLeft = resumeButton;
            nav.selectOnRight = resumeButton;
            escapeMenuButton.navigation = nav;
        }

        if (resumeButton != null)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = aboveBottom;
            nav.selectOnDown = mainGearButton;
            nav.selectOnLeft = escapeMenuButton;
            nav.selectOnRight = escapeMenuButton;
            resumeButton.navigation = nav;
        }
    }

    // ライフタンク（E缶）使用ボタン押下
    private void OnClickLifeTank()
    {
        if (PauseManager.Instance != null && PauseManager.Instance.TryUseETank())
        {
            RefreshStatusAndGearView();
            if (lifeTankButton != null && !lifeTankButton.interactable && subGearButton != null)
            {
                SelectObject(subGearButton.gameObject);
            }
        }
    }

    // ESCAPEサブメニューを開く
    private void OpenEscapeSubMenu()
    {
        if (escapeSubPanel != null) escapeSubPanel.SetActive(true);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        if (retryButton != null) SelectObject(retryButton.gameObject);
    }

    // ESCAPEサブメニューを閉じてデフォルトメニューへ戻る
    private void CloseEscapeSubMenu()
    {
        if (escapeSubPanel != null) escapeSubPanel.SetActive(false);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        if (escapeMenuButton != null) SelectObject(escapeMenuButton.gameObject);
    }

    // 確認ダイアログを開く（安全のため初期選択はNO）
    private void OpenConfirmDialog(ConfirmActionType actionType, string message)
    {
        pendingConfirmAction = actionType;
        if (confirmMessageText != null) confirmMessageText.text = message;
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(true);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        if (confirmNoButton != null) SelectObject(confirmNoButton.gameObject);
    }

    // 確認ダイアログを閉じる
    private void CloseConfirmDialog()
    {
        pendingConfirmAction = ConfirmActionType.None;
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(false);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        if (retryButton != null && escapeSubPanel != null && escapeSubPanel.activeSelf)
        {
            SelectObject(retryButton.gameObject);
        }
    }

    // 確認ダイアログでYESが押された時の実行処理
    private void ExecutePendingConfirmAction()
    {
        ConfirmActionType action = pendingConfirmAction;
        pendingConfirmAction = ConfirmActionType.None;
        if (PauseManager.Instance == null) return;

        switch (action)
        {
            case ConfirmActionType.Retry:
                PauseManager.Instance.RetryFromCheckpoint();
                break;
            case ConfirmActionType.Restart:
                PauseManager.Instance.RestartFromBeginning();
                break;
            case ConfirmActionType.Title:
                PauseManager.Instance.ReturnToTitle();
                break;
        }
    }

    // オプションスライダーの現在値反映
    private void RefreshOptionSliders()
    {
        if (SoundManager.Instance == null) return;

        if (masterVolumeSlider != null)
        {
            masterVolumeSlider.SetValueWithoutNotify(SoundManager.Instance.GlobalMasterVolume);
            UpdateVolumeLabel(masterVolumeText, SoundManager.Instance.GlobalMasterVolume);
        }
        if (bgmVolumeSlider != null)
        {
            bgmVolumeSlider.SetValueWithoutNotify(SoundManager.Instance.MasterBgmVolume);
            UpdateVolumeLabel(bgmVolumeText, SoundManager.Instance.MasterBgmVolume);
        }
        if (seVolumeSlider != null)
        {
            seVolumeSlider.SetValueWithoutNotify(SoundManager.Instance.MasterSeVolume);
            UpdateVolumeLabel(seVolumeText, SoundManager.Instance.MasterSeVolume);
        }
    }

    private void OnMasterVolumeChanged(float val)
    {
        SoundManager.Instance?.SetGlobalMasterVolume(val);
        UpdateVolumeLabel(masterVolumeText, val);
    }

    private void OnBgmVolumeChanged(float val)
    {
        SoundManager.Instance?.SetBgmVolume(val);
        UpdateVolumeLabel(bgmVolumeText, val);
    }

    private void OnSeVolumeChanged(float val)
    {
        SoundManager.Instance?.SetSeVolume(val);
        UpdateVolumeLabel(seVolumeText, val);
        SoundManager.Instance?.PlaySE(SoundType.ButtonClick);
    }

    private void UpdateVolumeLabel(TextMeshProUGUI label, float value)
    {
        if (label != null) label.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }

    // 項目が選択された時に下部説明帯を更新（ギア展開中ボタンはコンセプト説明を表示）
    private void OnItemSelected(PauseMenuSelectableItem item)
    {
        if (TryUpdateGearConceptFooter(item.gameObject)) return;
        if (string.IsNullOrEmpty(item.DescriptionId)) return;
        if (descriptionTable == null) return;
        SetFooterDescriptionText(descriptionTable.GetDescription(item.DescriptionId));
    }

    // 展開中のギアボタンが選択された場合に該当ギアのコンセプト説明を表示
    private bool TryUpdateGearConceptFooter(GameObject selectedObj)
    {
        if (activeSlotTarget == GearSlotTarget.None) return false;
        Button[] buttons = (activeSlotTarget == GearSlotTarget.Main) ? mainGearButtons : subGearButtons;
        if (buttons == null) return false;

        for (int i = 0; i < 3; i++)
        {
            if (buttons[i] != null && buttons[i].gameObject == selectedObj)
            {
                UpdateFooterForGearConcept((GearType)i);
                return true;
            }
        }
        return false;
    }

    // ギア単体のコンセプト説明（メイン／サブ別）を下部説明帯へセット
    private void UpdateFooterForGearConcept(GearType gear)
    {
        if (descriptionTable == null) return;
        bool isMain = (activeSlotTarget == GearSlotTarget.Main);
        SetFooterDescriptionText(descriptionTable.GetGearConceptDescription(gear, isMain));
    }

    // 下部説明帯へテキストをセットし、横幅を超える長文なら横スクロールを開始
    public void SetFooterDescriptionText(string text)
    {
        if (footerDescriptionText == null) return;
        InitializeFooterMarquee();

        string safeText = text ?? string.Empty;
        if (safeText == lastFooterText) return;
        lastFooterText = safeText;

        footerDescriptionText.text = safeText;
        ConfigureFooterMarquee(safeText);
    }

    // 下部説明帯の初期状態記憶とクリップ用RectMask2Dセットアップ
    private void InitializeFooterMarquee()
    {
        if (isFooterInitialized || footerDescriptionText == null) return;
        isFooterInitialized = true;

        footerTextRect = footerDescriptionText.GetComponent<RectTransform>();
        footerBarRect = footerDescriptionText.transform.parent as RectTransform;
        footerDefaultLocalPos = footerTextRect.localPosition;
        footerDefaultAlignment = footerDescriptionText.alignment;
        footerDefaultWrapping = footerDescriptionText.textWrappingMode;
        footerDefaultOverflow = footerDescriptionText.overflowMode;

        if (footerBarRect != null && footerBarRect.GetComponent<RectMask2D>() == null)
        {
            footerBarRect.gameObject.AddComponent<RectMask2D>();
        }
    }

    // テキストの横幅を計測し、枠に収まるなら静止・はみ出るなら横スクロール設定を適用
    private void ConfigureFooterMarquee(string text)
    {
        if (footerTextRect == null || footerBarRect == null) return;

        Canvas.ForceUpdateCanvases();
        footerDescriptionText.textWrappingMode = TextWrappingModes.NoWrap;
        float preferredWidth = footerDescriptionText.GetPreferredValues(text, Mathf.Infinity, Mathf.Infinity).x;
        float availableWidth = footerBarRect.rect.width - (footerMarqueePadding * 2f);

        if (availableWidth <= 10f || preferredWidth <= availableWidth)
        {
            isFooterMarqueeActive = false;
            footerDescriptionText.textWrappingMode = footerDefaultWrapping;
            footerDescriptionText.overflowMode = footerDefaultOverflow;
            footerDescriptionText.alignment = footerDefaultAlignment;
            footerTextRect.localPosition = footerDefaultLocalPos;
            return;
        }

        isFooterMarqueeActive = true;
        footerDescriptionText.overflowMode = TextOverflowModes.Overflow;
        footerDescriptionText.alignment = TextAlignmentOptions.MidlineLeft;

        footerMarqueeStartX = (footerBarRect.rect.xMin + footerMarqueePadding) - footerTextRect.rect.xMin;
        footerMarqueeEndX = (footerBarRect.rect.xMax - footerMarqueePadding) - (footerTextRect.rect.xMin + preferredWidth);

        float distance = Mathf.Max(1f, footerMarqueeStartX - footerMarqueeEndX);
        footerMarqueeScrollDuration = distance / Mathf.Max(20f, footerMarqueeSpeed);
        footerMarqueeTimer = 0f;

        footerTextRect.localPosition = new Vector3(footerMarqueeStartX, footerDefaultLocalPos.y, footerDefaultLocalPos.z);
    }

    // 長文説明の待機 ➔ 横スクロール ➔ 末尾待機 ➔ ループ更新
    private void UpdateFooterMarquee()
    {
        if (!isFooterMarqueeActive || footerTextRect == null) return;

        footerMarqueeTimer += Time.unscaledDeltaTime;

        float tScrollStart = footerMarqueeWaitTime;
        float tScrollEnd = tScrollStart + footerMarqueeScrollDuration;
        float tCycleEnd = tScrollEnd + footerMarqueeWaitTime;

        float currentX;
        if (footerMarqueeTimer < tScrollStart)
        {
            currentX = footerMarqueeStartX;
        }
        else if (footerMarqueeTimer < tScrollEnd)
        {
            float progress = (footerMarqueeTimer - tScrollStart) / footerMarqueeScrollDuration;
            currentX = Mathf.Lerp(footerMarqueeStartX, footerMarqueeEndX, progress);
        }
        else if (footerMarqueeTimer < tCycleEnd)
        {
            currentX = footerMarqueeEndX;
        }
        else
        {
            footerMarqueeTimer = 0f;
            currentX = footerMarqueeStartX;
        }

        footerTextRect.localPosition = new Vector3(currentX, footerDefaultLocalPos.y, footerDefaultLocalPos.z);
    }

    // 指定Selectableが上部ヘッダータブに含まれるか判定
    private bool IsHeaderTabButton(Selectable sel)
    {
        if (tabHeaderButtons == null) return false;
        for (int i = 0; i < tabHeaderButtons.Length; i++)
        {
            if (tabHeaderButtons[i] == sel) return true;
        }
        return false;
    }

    // 上部ヘッダータブがクリックされた時の安全ガード付きタブ切り替え
    private void OnHeaderTabClicked(int tabIndex)
    {
        if (!PauseManager.IsPaused || IsCapturingInput) return;
        if (activeSlotTarget != GearSlotTarget.None) return;
        if (confirmDialogPanel != null && confirmDialogPanel.activeSelf) return;
        if (escapeSubPanel != null && escapeSubPanel.activeSelf) return;
        if (tabIndex == currentTabIndex) return;

        SwitchTab(tabIndex);
    }

    // フォーカス外れを検知して最後に有効だったUIへ自動復帰
    private void MaintainEventSystemFocus()
    {
        if (EventSystem.current == null) return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current != null && current.activeInHierarchy)
        {
            lastValidSelectedObject = current;
        }
        else if (lastValidSelectedObject != null && lastValidSelectedObject.activeInHierarchy)
        {
            EventSystem.current.SetSelectedGameObject(lastValidSelectedObject);
        }
    }

    // 指定UIオブジェクトへ確実にフォーカスを合わせる
    public void SelectObject(GameObject target)
    {
        if (target == null || EventSystem.current == null) return;
        lastValidSelectedObject = target;
        EventSystem.current.SetSelectedGameObject(null);
        EventSystem.current.SetSelectedGameObject(target);
    }

    private string GetGearLabel(GearType gear)
    {
        return gear switch
        {
            GearType.Balance => "BALANCE",
            GearType.Fighter => "FIGHTER",
            GearType.Armor => "ARMOR",
            _ => "NONE"
        };
    }

    private Color GetGearThemeColor(GearType gear)
    {
        return gear switch
        {
            GearType.Balance => new Color(0.15f, 0.75f, 1f),
            GearType.Fighter => new Color(1f, 0.28f, 0.2f),
            GearType.Armor => new Color(1f, 0.8f, 0.15f),
            _ => Color.white
        };
    }
}