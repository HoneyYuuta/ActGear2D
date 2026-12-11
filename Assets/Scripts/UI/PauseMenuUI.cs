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
/// ポーズメニュー全体の4タブ切り替え・スロット式ギア選択・ライフタンクアイコン表示・
/// ESCAPEサブメニュー・確認ダイアログ・オプション画面・フォーカス維持を統括するUIクラス。
/// =========================================================================================
/// </summary>
public class PauseMenuUI : MonoBehaviour
{
    [Header("背景・説明データ")]
    [SerializeField] private DiagonalGradientBackground gradientBackground;
    [SerializeField] private PauseDescriptionTable descriptionTable;
    [SerializeField] private TextMeshProUGUI footerDescriptionText;

    [Header("上部タブ設定（0:STATUS 1:GUIDE 2:KEY CONFIG 3:OPTION）")]
    [SerializeField] private GameObject[] tabPanels = new GameObject[4];
    [SerializeField] private Button[] tabHeaderButtons = new Button[4];
    [SerializeField] private Selectable[] tabFirstSelectables = new Selectable[4];
    [SerializeField] private Color activeTabColor = new Color(0.2f, 0.9f, 1f);
    [SerializeField] private Color inactiveTabColor = new Color(0.6f, 0.65f, 0.75f);

    [Header("① デフォルトメニュー：ボタン＆スロットUI")]
    [SerializeField] private Button mainGearButton;
    [SerializeField] private Button mainSlotPrevButton;
    [SerializeField] private Button mainSlotCurrentButton;
    [SerializeField] private Button mainSlotNextButton;

    [SerializeField] private Button subGearButton;
    [SerializeField] private Button subSlotPrevButton;
    [SerializeField] private Button subSlotCurrentButton;
    [SerializeField] private Button subSlotNextButton;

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

    [Header("③ キーコンフィグ画面")]
    [SerializeField] private KeyConfigPanelUI keyConfigPanelUI;

    private enum ConfirmActionType { None, Retry, Restart, Title }
    private enum GearSlotTarget { None, Main, Sub }

    private int currentTabIndex = 0;
    private GameObject lastValidSelectedObject;
    private ConfirmActionType pendingConfirmAction = ConfirmActionType.None;
    private GearSlotTarget activeSlotTarget = GearSlotTarget.None;
    private float slotInputCooldown = 0f;

    private readonly List<GameObject> spawnedLifeTankIcons = new List<GameObject>();

    private GearManager gearManager;
    private PlayerHealth playerHealth;

    public bool IsCapturingInput { get; set; } = false;

    // 初期イベントバインドとテンプレート非表示化
    void Awake()
    {
        if (lifeTankIconTemplate != null) lifeTankIconTemplate.SetActive(false);
        if (keyConfigPanelUI == null) keyConfigPanelUI = GetComponentInChildren<KeyConfigPanelUI>(true);
        SetupButtonListeners();
        SetupHeaderHoverHooks();
        BindSelectableItems();
    }

    // 各種ボタン・スロット・スライダーのイベント接続
    private void SetupButtonListeners()
    {
        for (int i = 0; i < tabHeaderButtons.Length; i++)
        {
            int tabIdx = i;
            if (tabHeaderButtons[i] != null)
            {
                tabHeaderButtons[i].onClick.AddListener(() => SwitchTab(tabIdx));
            }
        }

        if (mainGearButton != null) mainGearButton.onClick.AddListener(() => ToggleGearSlot(GearSlotTarget.Main));
        if (mainSlotPrevButton != null) mainSlotPrevButton.onClick.AddListener(() => RotateActiveGear(-1));
        if (mainSlotCurrentButton != null) mainSlotCurrentButton.onClick.AddListener(CloseGearSlot);
        if (mainSlotNextButton != null) mainSlotNextButton.onClick.AddListener(() => RotateActiveGear(1));

        if (subGearButton != null) subGearButton.onClick.AddListener(() => ToggleGearSlot(GearSlotTarget.Sub));
        if (subSlotPrevButton != null) subSlotPrevButton.onClick.AddListener(() => RotateActiveGear(-1));
        if (subSlotCurrentButton != null) subSlotCurrentButton.onClick.AddListener(CloseGearSlot);
        if (subSlotNextButton != null) subSlotNextButton.onClick.AddListener(() => RotateActiveGear(1));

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
            item.Bind(OnItemSelected);
        }
    }

    // ポーズを開いた瞬間の初期化（スロット閉じ・最新ステータス反映）
    public void OnPauseOpened()
    {
        if (gearManager == null) gearManager = FindAnyObjectByType<GearManager>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();

        activeSlotTarget = GearSlotTarget.None;
        if (escapeSubPanel != null) escapeSubPanel.SetActive(false);
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(false);
        pendingConfirmAction = ConfirmActionType.None;

        UpdateSlotVisibility();
        RefreshStatusAndGearView();
        RefreshOptionSliders();
        SwitchTab(0, playSound: false);
    }

    // ポーズ終了時のクリーンアップ
    public void OnPauseClosed()
    {
        activeSlotTarget = GearSlotTarget.None;
        UpdateSlotVisibility();
        if (keyConfigPanelUI != null) keyConfigPanelUI.OnTabClosed();
        if (escapeSubPanel != null) escapeSubPanel.SetActive(false);
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(false);
        pendingConfirmAction = ConfirmActionType.None;
    }

    // ポーズ中のタブ切替・ギアスロット操作・キャンセル・フォーカス維持を処理
    void Update()
    {
        if (!PauseManager.IsPaused || IsCapturingInput) return;

        if (slotInputCooldown > 0f) slotInputCooldown -= Time.unscaledDeltaTime;

        MaintainEventSystemFocus();

        // キャンセル（ゲームパッドB / ○）でスロットやサブ画面を閉じる
        if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
        {
            if (HandleCancelOrBack()) return;
            PauseManager.Instance?.ClosePause();
            return;
        }

        // ギアスロット展開中は左右入力でギア切り替え、上下での意図しない離脱を抑止
        if (activeSlotTarget != GearSlotTarget.None)
        {
            if (slotInputCooldown <= 0f)
            {
                int dir = ReadHorizontalStepDirection();
                if (dir != 0)
                {
                    slotInputCooldown = 0.16f;
                    RotateActiveGear(dir);
                }
            }
            return;
        }

        // ダイアログ／ESCAPEメニューが開いている間はタブ切替を行わない
        bool isModalOpen = (confirmDialogPanel != null && confirmDialogPanel.activeSelf) ||
                           (escapeSubPanel != null && escapeSubPanel.activeSelf);
        if (isModalOpen) return;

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

    // Esc等から呼ばれる「1つ戻る」処理（スロットやサブ画面を閉じたならtrueを返す）
    public bool HandleCancelOrBack()
    {
        if (activeSlotTarget != GearSlotTarget.None)
        {
            CloseGearSlot();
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

        if (activeSlotTarget != GearSlotTarget.None) CloseGearSlot();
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

        if (currentTabIndex == 2 && keyConfigPanelUI != null)
        {
            keyConfigPanelUI.OnTabOpened();
        }

        if (playSound && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }

        if (tabIndex < tabFirstSelectables.Length && tabFirstSelectables[tabIndex] != null)
        {
            SelectObject(tabFirstSelectables[tabIndex].gameObject);
        }
    }

    // メイン／サブギアのスロット展開・閉じる切り替え
    private void ToggleGearSlot(GearSlotTarget target)
    {
        if (activeSlotTarget == target)
        {
            CloseGearSlot();
            return;
        }

        activeSlotTarget = target;
        UpdateSlotVisibility();
        RefreshStatusAndGearView();

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        if (target == GearSlotTarget.Main && mainSlotCurrentButton != null)
        {
            mainSlotCurrentButton.transform.parent.DOKill(complete: true);
            mainSlotCurrentButton.transform.parent.DOPunchScale(Vector3.one * 0.08f, 0.12f, vibrato: 1).SetUpdate(true);
            SelectObject(mainSlotCurrentButton.gameObject);
        }
        else if (target == GearSlotTarget.Sub && subSlotCurrentButton != null)
        {
            subSlotCurrentButton.transform.parent.DOKill(complete: true);
            subSlotCurrentButton.transform.parent.DOPunchScale(Vector3.one * 0.08f, 0.12f, vibrato: 1).SetUpdate(true);
            SelectObject(subSlotCurrentButton.gameObject);
        }
    }

    // スロットを閉じて確定し、元のギアボタンへフォーカスを戻す
    private void CloseGearSlot()
    {
        GearSlotTarget prev = activeSlotTarget;
        activeSlotTarget = GearSlotTarget.None;
        UpdateSlotVisibility();

        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        if (prev == GearSlotTarget.Main && mainGearButton != null) SelectObject(mainGearButton.gameObject);
        else if (prev == GearSlotTarget.Sub && subGearButton != null) SelectObject(subGearButton.gameObject);
    }

    // 展開中スロットのギアを左右へ回す
    private void RotateActiveGear(int dir)
    {
        if (gearManager == null) return;

        if (activeSlotTarget == GearSlotTarget.Main) gearManager.RotateMainGear(dir);
        else if (activeSlotTarget == GearSlotTarget.Sub) gearManager.RotateSubGear(dir);

        RefreshStatusAndGearView();
    }

    // スロット左右枠の表示・非表示更新（閉時はCurrentのみ表示）
    private void UpdateSlotVisibility()
    {
        bool showMainSides = (activeSlotTarget == GearSlotTarget.Main);
        if (mainSlotPrevButton != null) mainSlotPrevButton.gameObject.SetActive(showMainSides);
        if (mainSlotNextButton != null) mainSlotNextButton.gameObject.SetActive(showMainSides);
        if (mainSlotCurrentButton != null) mainSlotCurrentButton.interactable = showMainSides;

        bool showSubSides = (activeSlotTarget == GearSlotTarget.Sub);
        if (subSlotPrevButton != null) subSlotPrevButton.gameObject.SetActive(showSubSides);
        if (subSlotNextButton != null) subSlotNextButton.gameObject.SetActive(showSubSides);
        if (subSlotCurrentButton != null) subSlotCurrentButton.interactable = showSubSides;
    }

    // キーボード・ゲームパッドの左右1ステップ入力取得
    private int ReadHorizontalStepDirection()
    {
        if (Keyboard.current != null)
        {
            if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame) return -1;
            if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame) return 1;
        }
        if (Gamepad.current != null)
        {
            if (Gamepad.current.dpad.left.wasPressedThisFrame) return -1;
            if (Gamepad.current.dpad.right.wasPressedThisFrame) return 1;
            float stickX = Gamepad.current.leftStick.x.ReadValue();
            if (stickX < -0.5f) return -1;
            if (stickX > 0.5f) return 1;
        }
        return 0;
    }

    // ギア表示・スロット3枠・ライフタンクアイコン・シナジー・背景グラデーションを最新状態へ更新
    public void RefreshStatusAndGearView()
    {
        RefreshLifeTankIcons();

        if (gearManager != null && gearManager.CurrentMainGear != null && gearManager.CurrentSubGear != null)
        {
            GearType mainType = gearManager.CurrentMainGear.gearType;
            GearType subType = gearManager.CurrentSubGear.gearType;

            UpdateThreeGearSlots(mainType, mainSlotPrevButton, mainSlotCurrentButton, mainSlotNextButton);
            UpdateThreeGearSlots(subType, subSlotPrevButton, subSlotCurrentButton, subSlotNextButton);

            if (gradientBackground != null)
            {
                gradientBackground.UpdateColors(GetGearThemeColor(mainType), GetGearThemeColor(subType));
            }

            if (descriptionTable != null)
            {
                descriptionTable.GetSynergyInfo(mainType, subType, out string sTitle, out string sDetail);
                if (synergyTitleText != null) synergyTitleText.text = sTitle;
                if (synergyDetailText != null) synergyDetailText.text = sDetail;
            }
        }
    }

    // 3枠スロット（前・現在・次）のテキストと色を反映
    private void UpdateThreeGearSlots(GearType current, Button prevBtn, Button curBtn, Button nextBtn)
    {
        int idx = (int)current;
        GearType prevGear = (GearType)((idx + 2) % 3);
        GearType nextGear = (GearType)((idx + 1) % 3);

        SetSlotButtonText(prevBtn, GetGearLabel(prevGear), GetGearThemeColor(prevGear) * 0.75f);
        SetSlotButtonText(curBtn, GetGearLabel(current), GetGearThemeColor(current));
        SetSlotButtonText(nextBtn, GetGearLabel(nextGear), GetGearThemeColor(nextGear) * 0.75f);
    }

    private void SetSlotButtonText(Button btn, string label, Color color)
    {
        if (btn == null) return;
        var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp != null)
        {
            tmp.text = label;
            tmp.color = color;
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
    }

    // ライフタンク（E缶）使用ボタン押下
    private void OnClickLifeTank()
    {
        if (PauseManager.Instance != null && PauseManager.Instance.TryUseETank())
        {
            RefreshStatusAndGearView();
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

    // 項目が選択された時に下部説明帯を更新（ID未設定の項目は上書きしない）
    private void OnItemSelected(PauseMenuSelectableItem item)
    {
        if (string.IsNullOrEmpty(item.DescriptionId)) return;
        if (footerDescriptionText == null || descriptionTable == null) return;
        footerDescriptionText.text = descriptionTable.GetDescription(item.DescriptionId);
    }

    // 上部ヘッダータブへマウスホバー即切替フックを登録
    private void SetupHeaderHoverHooks()
    {
        for (int i = 0; i < tabHeaderButtons.Length; i++)
        {
            if (tabHeaderButtons[i] == null) continue;
            int tabIdx = i;
            HeaderTabHoverHook hook = tabHeaderButtons[i].GetComponent<HeaderTabHoverHook>();
            if (hook == null) hook = tabHeaderButtons[i].gameObject.AddComponent<HeaderTabHoverHook>();
            hook.Initialize(this, tabIdx);
        }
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

    // マウスホバーで上部ヘッダータブを即切り替えできる状態か判定
    public void OnHeaderTabHovered(int tabIndex)
    {
        if (!PauseManager.IsPaused || IsCapturingInput) return;
        if (confirmDialogPanel != null && confirmDialogPanel.activeSelf) return;
        if (escapeSubPanel != null && escapeSubPanel.activeSelf) return;
        if (tabIndex == currentTabIndex) return;

        SwitchTab(tabIndex);
    }

    // 上部ヘッダータブ用のマウスホバー検知フック
    private class HeaderTabHoverHook : MonoBehaviour, IPointerEnterHandler
    {
        private PauseMenuUI owner;
        private int index;

        // 所有者とタブ番号を設定
        public void Initialize(PauseMenuUI pauseMenu, int tabIndex)
        {
            owner = pauseMenu;
            index = tabIndex;
        }

        // マウスカーソルが乗ったら即ページ切り替えを依頼
        public void OnPointerEnter(PointerEventData eventData)
        {
            owner?.OnHeaderTabHovered(index);
        }
    }

    // 下部説明帯へ直接テキストをセット（ステップ4の操作説明連携用）
    public void SetFooterDescriptionText(string text)
    {
        if (footerDescriptionText != null) footerDescriptionText.text = text;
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