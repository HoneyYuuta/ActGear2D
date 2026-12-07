using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー全体の4タブ切り替え・デフォルトメニュー・オプション画面・確認ダイアログ・
/// ゲームパッド/キーボードのフォーカス維持を統括するメインUIクラス。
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

    [Header("① デフォルトメニュー：項目・ステータス表示")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button eTankButton;
    [SerializeField] private TextMeshProUGUI eTankCountText;
    [SerializeField] private Selectable mainGearRowSelectable;
    [SerializeField] private TextMeshProUGUI mainGearValueText;
    [SerializeField] private Selectable subGearRowSelectable;
    [SerializeField] private TextMeshProUGUI subGearValueText;
    [SerializeField] private Button escapeMenuButton;

    [SerializeField] private Image statusHpFillImage;
    [SerializeField] private TextMeshProUGUI statusHpValueText;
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

    private enum ConfirmActionType { None, Retry, Restart, Title }

    private int currentTabIndex = 0;
    private GameObject lastValidSelectedObject;
    private ConfirmActionType pendingConfirmAction = ConfirmActionType.None;
    private float gearInputCooldown = 0f;

    private GearManager gearManager;
    private PlayerHealth playerHealth;

    public bool IsCapturingInput { get; set; } = false;

    // 初期イベントバインド
    void Awake()
    {
        SetupButtonListeners();
        BindSelectableItems();
    }

    // 各種ボタン・スライダーのイベントをコード側で安全に接続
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

        if (resumeButton != null) resumeButton.onClick.AddListener(() => PauseManager.Instance?.ClosePause());
        if (eTankButton != null) eTankButton.onClick.AddListener(OnClickETank);
        if (escapeMenuButton != null) escapeMenuButton.onClick.AddListener(OpenEscapeSubMenu);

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

    // 子孫の全SelectableItemを拾って説明更新コールバックを紐づけ
    private void BindSelectableItems()
    {
        PauseMenuSelectableItem[] items = GetComponentsInChildren<PauseMenuSelectableItem>(true);
        foreach (var item in items)
        {
            item.Bind(OnItemSelected);
        }
    }

    // ポーズを開いた瞬間の初期化（0番タブ表示・最新ステータス反映）
    public void OnPauseOpened()
    {
        if (gearManager == null) gearManager = FindAnyObjectByType<GearManager>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (escapeSubPanel != null) escapeSubPanel.SetActive(false);
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(false);
        pendingConfirmAction = ConfirmActionType.None;

        RefreshStatusAndGearView();
        RefreshOptionSliders();
        SwitchTab(0, playSound: false);
    }

    // ポーズ終了時のクリーンアップ
    public void OnPauseClosed()
    {
        if (escapeSubPanel != null) escapeSubPanel.SetActive(false);
        if (confirmDialogPanel != null) confirmDialogPanel.SetActive(false);
        pendingConfirmAction = ConfirmActionType.None;
    }

    // ポーズ中のタブ切替（L/R・Q/E）・左右ギア変更・キャンセル・フォーカス維持を処理
    void Update()
    {
        if (!PauseManager.IsPaused || IsCapturingInput) return;

        if (gearInputCooldown > 0f) gearInputCooldown -= Time.unscaledDeltaTime;

        MaintainEventSystemFocus();

        // キャンセル（ゲームパッドB / ○）でサブ画面を閉じる
        if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
        {
            if (HandleCancelOrBack()) return;
            PauseManager.Instance?.ClosePause();
            return;
        }

        // ダイアログ／ESCAPEメニューが開いている間はタブ切替とギア左右切替を行わない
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

        // デフォルトメニューでMain/Subギア行を選択中の左右入力切替
        if (currentTabIndex == 0 && gearInputCooldown <= 0f)
        {
            HandleGearRowHorizontalInput();
        }
    }

    // Esc等から呼ばれる「1つ戻る」処理（サブ画面を閉じたならtrueを返す）
    public bool HandleCancelOrBack()
    {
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
        return false;
    }

    // タブ切り替え
    public void SwitchTab(int tabIndex, bool playSound = true)
    {
        if (tabPanels == null || tabIndex < 0 || tabIndex >= tabPanels.Length) return;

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
    }

    // 選択中ギア行での左右キー／スティック入力を処理
    private void HandleGearRowHorizontalInput()
    {
        if (EventSystem.current == null || gearManager == null) return;
        GameObject currentObj = EventSystem.current.currentSelectedGameObject;
        if (currentObj == null) return;

        bool isMainRow = (mainGearRowSelectable != null && currentObj == mainGearRowSelectable.gameObject);
        bool isSubRow = (subGearRowSelectable != null && currentObj == subGearRowSelectable.gameObject);
        if (!isMainRow && !isSubRow) return;

        int dir = ReadHorizontalStepDirection();
        if (dir == 0) return;

        gearInputCooldown = 0.18f;
        if (isMainRow) gearManager.RotateMainGear(dir);
        else gearManager.RotateSubGear(dir);

        RefreshStatusAndGearView();
    }

    // メニュー内ギア行クリック・ボタン押下用公開メソッド
    public void StepMainGear(int dir)
    {
        if (gearManager == null) return;
        gearManager.RotateMainGear(dir);
        RefreshStatusAndGearView();
    }

    public void StepSubGear(int dir)
    {
        if (gearManager == null) return;
        gearManager.RotateSubGear(dir);
        RefreshStatusAndGearView();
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

    // HP・E缶・ギア名・シナジー解説・背景グラデーションを最新状態へ更新
    public void RefreshStatusAndGearView()
    {
        if (playerHealth != null)
        {
            if (statusHpFillImage != null && playerHealth.MaxHp > 0)
            {
                statusHpFillImage.fillAmount = (float)playerHealth.CurrentHp / playerHealth.MaxHp;
            }
            if (statusHpValueText != null)
            {
                statusHpValueText.text = $"HP : {playerHealth.CurrentHp} / {playerHealth.MaxHp}";
            }
        }

        if (eTankCountText != null)
        {
            eTankCountText.text = $"E-TANK  x{GameSessionData.ETankCount}";
        }
        if (eTankButton != null)
        {
            bool canUseETank = GameSessionData.ETankCount > 0 && playerHealth != null && playerHealth.CurrentHp < playerHealth.MaxHp;
            eTankButton.interactable = canUseETank;
        }

        if (gearManager != null && gearManager.CurrentMainGear != null && gearManager.CurrentSubGear != null)
        {
            GearType mainType = gearManager.CurrentMainGear.gearType;
            GearType subType = gearManager.CurrentSubGear.gearType;

            if (mainGearValueText != null) mainGearValueText.text = $"◀  {GetGearLabel(mainType)}  ▶";
            if (subGearValueText != null) subGearValueText.text = $"◀  {GetGearLabel(subType)}  ▶";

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

    // E缶使用ボタン押下
    private void OnClickETank()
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

    // 項目が選択された時に下部説明帯を更新
    private void OnItemSelected(PauseMenuSelectableItem item)
    {
        if (footerDescriptionText == null || descriptionTable == null) return;
        footerDescriptionText.text = descriptionTable.GetDescription(item.DescriptionId);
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