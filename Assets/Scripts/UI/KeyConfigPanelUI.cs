using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;

[Serializable]
public class KeyConfigActionRow
{
    public GameAction action;
    public Button bindButton;
    public TextMeshProUGUI bindingText;
    [Tooltip("将来ボタンアイコン画像を表示する場合の任意スロット")]
    public Image bindingIcon;
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー内の「KEY CONFIG」タブUIを統括するクラス。
/// 
/// 主な担当機能：
/// 1. 左側の縦タブ（KEYBOARD / MOUSE ・ GAMEPAD）のカーソル追従即時切り替え
/// 2. 左タブと右リスト間のスムーズなカーソル往来（決定・右入力で右へ、左入力・終了・Esc・Startで左へ）
/// 3. 8アクションのリバインド入力待ち演出と重複自動スワップの反映
/// 4. 現在選択中のプロファイルのみ初期設定へ戻すリセット制御
/// =========================================================================================
/// </summary>
public class KeyConfigPanelUI : MonoBehaviour
{
    [Header("親ポーズメニュー参照")]
    [SerializeField] private PauseMenuUI pauseMenuUI;

    [Header("左側：デバイス縦タブ")]
    [SerializeField] private Button kbMouseTabButton;
    [SerializeField] private Button gamepadTabButton;
    [SerializeField] private Color activeTabColor = new Color(0.2f, 0.9f, 1f);
    [SerializeField] private Color inactiveTabColor = new Color(0.65f, 0.7f, 0.8f);

    [Header("右側：8アクション一覧（上から順に登録）")]
    [SerializeField] private List<KeyConfigActionRow> actionRows = new List<KeyConfigActionRow>();

    [Header("右側下部：リセット ＆ 終了ボタン")]
    [SerializeField] private Button resetDefaultButton;
    [SerializeField] private Button exitListButton;

    [Header("入力待ち演出カラー")]
    [SerializeField] private Color normalBindingColor = Color.white;
    [SerializeField] private Color waitingBindingColor = new Color(1f, 0.85f, 0.2f);
    [SerializeField] private Color emptyBindingColor = new Color(0.55f, 0.6f, 0.68f);

    private KeyConfigManager keyConfig;
    private KeyConfigProfileType currentProfile = KeyConfigProfileType.KeyboardMouse;

    private bool isCapturing = false;
    private bool skipFirstCaptureFrame = false;
    private bool releaseCaptureLockNextFrame = false;
    private GameAction capturingAction;
    private KeyConfigActionRow capturingRow;

    private float navCooldown = 0f;

    // 選択イベントおよびマウスホバー検知用の内部フックコンポーネント
    private class FocusHook : MonoBehaviour, ISelectHandler, IPointerEnterHandler
    {
        public Action onSelected;
        public KeyConfigPanelUI owner;

        // 選択フォーカスが当たった時にコールバックを発火
        public void OnSelect(BaseEventData eventData)
        {
            onSelected?.Invoke();
        }

        // マウスホバー時に選択を移す（キー入力待ち中はブロック）
        public void OnPointerEnter(PointerEventData eventData)
        {
            if (owner != null && owner.isCapturing) return;
            Selectable sel = GetComponent<Selectable>();
            if (sel == null || !sel.IsInteractable() || EventSystem.current == null) return;

            if (EventSystem.current.currentSelectedGameObject != gameObject)
            {
                EventSystem.current.SetSelectedGameObject(gameObject);
            }
        }
    }

    // 初期化とボタン・ナビゲーション設定
    void Awake()
    {
        keyConfig = KeyConfigManager.EnsureInstance();
        if (pauseMenuUI == null) pauseMenuUI = GetComponentInParent<PauseMenuUI>();

        SetupButtonsAndHooks();
        SetupNavigation();
    }

    // 有効化時にキー設定変更イベント購読
    void OnEnable()
    {
        if (keyConfig == null) keyConfig = KeyConfigManager.EnsureInstance();
        keyConfig.OnConfigChanged += RefreshBindingsDisplay;
    }

    // 無効化時にイベント解除と入力待ち安全終了
    void OnDisable()
    {
        if (keyConfig != null) keyConfig.OnConfigChanged -= RefreshBindingsDisplay;
        CancelCaptureImmediate();
    }

    // ボタン押下イベントおよびフォーカスフックを登録
    private void SetupButtonsAndHooks()
    {
        if (kbMouseTabButton != null)
        {
            kbMouseTabButton.onClick.AddListener(() =>
            {
                SwitchProfile(KeyConfigProfileType.KeyboardMouse, playSound: false);
                MoveFocusToRightList();
            });
            AttachFocusHook(kbMouseTabButton.gameObject, () => OnLeftTabFocused(KeyConfigProfileType.KeyboardMouse));
        }

        if (gamepadTabButton != null)
        {
            gamepadTabButton.onClick.AddListener(() =>
            {
                SwitchProfile(KeyConfigProfileType.Gamepad, playSound: false);
                MoveFocusToRightList();
            });
            AttachFocusHook(gamepadTabButton.gameObject, () => OnLeftTabFocused(KeyConfigProfileType.Gamepad));
        }

        foreach (var row in actionRows)
        {
            if (row == null || row.bindButton == null) continue;
            KeyConfigActionRow capturedRow = row;

            if (capturedRow.bindingText == null)
            {
                capturedRow.bindingText = capturedRow.bindButton.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            capturedRow.bindButton.onClick.AddListener(() => StartCapture(capturedRow));
            AttachFocusHook(capturedRow.bindButton.gameObject, () => UpdateFooterGuideForAction(capturedRow.action));
        }

        if (resetDefaultButton != null)
        {
            resetDefaultButton.onClick.AddListener(OnClickResetCurrentProfile);
            AttachFocusHook(resetDefaultButton.gameObject, () =>
                pauseMenuUI?.SetFooterDescriptionText("現在開いているタブのボタン設定を初期状態に戻します。"));
        }

        if (exitListButton != null)
        {
            exitListButton.onClick.AddListener(ReturnFocusToLeftTab);
            AttachFocusHook(exitListButton.gameObject, () =>
                pauseMenuUI?.SetFooterDescriptionText("左側のデバイス選択タブへ戻ります。"));
        }
    }

    // 各ボタンへフォーカスフックおよび統一ハイライトコンポーネントを自動付与
    private void AttachFocusHook(GameObject target, Action callback)
    {
        if (target.GetComponent<PauseMenuSelectableItem>() == null)
        {
            target.AddComponent<PauseMenuSelectableItem>();
        }

        FocusHook hook = target.GetComponent<FocusHook>();
        if (hook == null) hook = target.AddComponent<FocusHook>();
        hook.owner = this;
        hook.onSelected = callback;
    }

    // 誤爆防止のため左タブと右リストの標準ナビゲーションを整理
    private void SetupNavigation()
    {
        if (kbMouseTabButton != null && gamepadTabButton != null)
        {
            Navigation kbNav = new Navigation { mode = Navigation.Mode.Explicit };
            kbNav.selectOnDown = gamepadTabButton;
            kbNav.selectOnUp = gamepadTabButton;
            kbMouseTabButton.navigation = kbNav;

            Navigation gpNav = new Navigation { mode = Navigation.Mode.Explicit };
            gpNav.selectOnUp = kbMouseTabButton;
            gpNav.selectOnDown = kbMouseTabButton;
            gamepadTabButton.navigation = gpNav;
        }

        List<Selectable> rightVerticalChain = new List<Selectable>();
        foreach (var row in actionRows)
        {
            if (row != null && row.bindButton != null) rightVerticalChain.Add(row.bindButton);
        }

        for (int i = 0; i < rightVerticalChain.Count; i++)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            if (i > 0) nav.selectOnUp = rightVerticalChain[i - 1];
            if (i < rightVerticalChain.Count - 1) nav.selectOnDown = rightVerticalChain[i + 1];
            else if (resetDefaultButton != null) nav.selectOnDown = resetDefaultButton;
            else if (exitListButton != null) nav.selectOnDown = exitListButton;

            rightVerticalChain[i].navigation = nav;
        }

        Selectable lastAction = (rightVerticalChain.Count > 0) ? rightVerticalChain[rightVerticalChain.Count - 1] : null;
        bool bottomSideBySide = AreBottomButtonsSideBySide();

        if (resetDefaultButton != null)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = lastAction;
            if (exitListButton != null)
            {
                if (bottomSideBySide) nav.selectOnRight = exitListButton;
                else nav.selectOnDown = exitListButton;
            }
            resetDefaultButton.navigation = nav;
        }

        if (exitListButton != null)
        {
            Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
            if (bottomSideBySide)
            {
                nav.selectOnUp = lastAction;
                nav.selectOnLeft = resetDefaultButton;
            }
            else
            {
                nav.selectOnUp = (resetDefaultButton != null) ? resetDefaultButton : lastAction;
            }
            exitListButton.navigation = nav;
        }
    }

    // リセットボタンと終了ボタンが横並びか縦並びかを配置座標から判定
    private bool AreBottomButtonsSideBySide()
    {
        if (resetDefaultButton == null || exitListButton == null) return false;
        Vector3 posA = resetDefaultButton.transform.localPosition;
        Vector3 posB = exitListButton.transform.localPosition;
        return Mathf.Abs(posA.x - posB.x) > Mathf.Abs(posA.y - posB.y);
    }

    // ポーズメニューからKEY CONFIGタブが開かれた時の初期化
    public void OnTabOpened()
    {
        CancelCaptureImmediate();
        SwitchProfile(currentProfile, playSound: false);
        RefreshBindingsDisplay();
    }

    // 他タブへ切り替わった時のクリーンアップ
    public void OnTabClosed()
    {
        CancelCaptureImmediate();
    }

    // Esc / Start / Bボタン押下時に右リスト選択中なら左タブへ戻す（戻した場合はtrue）
    public bool HandleBackToLeftTab()
    {
        if (isCapturing)
        {
            CancelCaptureImmediate();
            return true;
        }

        if (IsFocusInRightList())
        {
            ReturnFocusToLeftTab();
            return true;
        }

        return false;
    }

    // 毎フレームの入力待ち処理および左右カーソル往来制御
    void Update()
    {
        if (!PauseManager.IsPaused) return;

        // キャプチャ終了翌フレームにUIナビゲーションとポーズ入力ロックを安全復帰
        if (releaseCaptureLockNextFrame)
        {
            releaseCaptureLockNextFrame = false;
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;
            if (pauseMenuUI != null) pauseMenuUI.IsCapturingInput = false;
        }

        if (navCooldown > 0f) navCooldown -= Time.unscaledDeltaTime;

        if (isCapturing)
        {
            UpdateCapture();
            return;
        }

        HandleHorizontalRegionNavigation();
    }

    // 左タブと右リスト間の左右キー往来を処理
    private void HandleHorizontalRegionNavigation()
    {
        if (navCooldown > 0f || EventSystem.current == null) return;

        int hDir = ReadHorizontalStep();
        if (hDir == 0) return;

        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current == null) return;

        bool isLeftTab = (kbMouseTabButton != null && current == kbMouseTabButton.gameObject) ||
                         (gamepadTabButton != null && current == gamepadTabButton.gameObject);

        if (isLeftTab && hDir > 0)
        {
            navCooldown = 0.14f;
            MoveFocusToRightList();
            return;
        }

        if (!isLeftTab && IsFocusInRightList() && hDir < 0)
        {
            // 最下段が横並びで右側の終了ボタンに居る時はリセットボタンへ移る（EventSystem側で処理させる）
            if (AreBottomButtonsSideBySide() && exitListButton != null && current == exitListButton.gameObject)
            {
                return;
            }

            navCooldown = 0.14f;
            ReturnFocusToLeftTab();
        }
    }

    // リバインド入力待ち中の監視と反映
    private void UpdateCapture()
    {
        // 決定ボタンを押した同一フレームの入力誤爆を防ぐ
        if (skipFirstCaptureFrame)
        {
            skipFirstCaptureFrame = false;
            return;
        }

        if (capturingRow != null && capturingRow.bindingText != null)
        {
            float blink = Mathf.PingPong(Time.unscaledTime * 8f, 1f);
            capturingRow.bindingText.color = Color.Lerp(waitingBindingColor, Color.white, blink);
        }

        if (keyConfig.TryCaptureInputForProfile(currentProfile, out InputBindingCode captured, out bool cancelled))
        {
            bool changed = keyConfig.SetBindingWithSwap(currentProfile, capturingAction, captured);
            KeyConfigActionRow targetRow = capturingRow;
            EndCaptureWithNextFrameUnlock();

            if (changed)
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
                if (targetRow != null && targetRow.bindButton != null)
                {
                    targetRow.bindButton.transform.DOKill(complete: true);
                    targetRow.bindButton.transform.DOPunchScale(Vector3.one * 0.08f, 0.12f, vibrato: 1).SetUpdate(true);
                }
            }
            UpdateFooterGuideForAction(capturingAction);
        }
        else if (cancelled)
        {
            GameAction prevAction = capturingAction;
            EndCaptureWithNextFrameUnlock();
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
            UpdateFooterGuideForAction(prevAction);
        }
    }

    // 左タブにカーソルが合わさった瞬間に即切り替え
    private void OnLeftTabFocused(KeyConfigProfileType profile)
    {
        if (currentProfile != profile)
        {
            SwitchProfile(profile, playSound: true);
        }
        string desc = (profile == KeyConfigProfileType.KeyboardMouse)
            ? "キーボード＆マウスの操作設定を変更します。（決定または → でリストへ）"
            : "コントローラーの操作設定を変更します。（決定または → でリストへ）";
        pauseMenuUI?.SetFooterDescriptionText(desc);
    }

    // 表示プロファイル切り替えと左タブ文字色・右側一覧更新
    private void SwitchProfile(KeyConfigProfileType profile, bool playSound)
    {
        currentProfile = profile;
        RefreshBindingsDisplay();
        UpdateLeftTabVisuals();

        if (playSound && SoundManager.Instance != null)
        {
            SoundManager.Instance.PlaySE(SoundType.ButtonClick);
        }
    }

    // 左タブ文字色のハイライト更新
    private void UpdateLeftTabVisuals()
    {
        if (kbMouseTabButton != null)
        {
            var tmp = kbMouseTabButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.color = (currentProfile == KeyConfigProfileType.KeyboardMouse) ? activeTabColor : inactiveTabColor;
        }
        if (gamepadTabButton != null)
        {
            var tmp = gamepadTabButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.color = (currentProfile == KeyConfigProfileType.Gamepad) ? activeTabColor : inactiveTabColor;
        }
    }

    // 8アクションの割り当てテキスト表示を最新化
    public void RefreshBindingsDisplay()
    {
        if (keyConfig == null) return;

        foreach (var row in actionRows)
        {
            if (row == null || row.bindingText == null) continue;

            InputBindingCode code = keyConfig.GetBinding(currentProfile, row.action);
            row.bindingText.text = code.GetDisplayName();
            row.bindingText.color = (code.device == BindingDevice.None) ? emptyBindingColor : normalBindingColor;
        }
    }

    // 入力待ちモード開始
    private void StartCapture(KeyConfigActionRow row)
    {
        if (isCapturing || row == null) return;

        isCapturing = true;
        skipFirstCaptureFrame = true;
        releaseCaptureLockNextFrame = false;
        capturingAction = row.action;
        capturingRow = row;

        if (pauseMenuUI != null) pauseMenuUI.IsCapturingInput = true;
        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        if (row.bindingText != null)
        {
            row.bindingText.text = (currentProfile == KeyConfigProfileType.KeyboardMouse)
                ? "PRESS ANY KEY..."
                : "PRESS BUTTON...";
            row.bindingText.color = waitingBindingColor;
        }

        string guide = (currentProfile == KeyConfigProfileType.KeyboardMouse)
            ? "割り当てたいキー・マウスボタンを押してください。（Delete: 未設定 / Esc: キャンセル）"
            : "割り当てたいボタンを押してください。（Select: 未設定 / Start: キャンセル）";
        pauseMenuUI?.SetFooterDescriptionText(guide);
    }

    // キャプチャ終了（UIイベント再発火防止のためロック解除は翌フレームに遅延）
    private void EndCaptureWithNextFrameUnlock()
    {
        isCapturing = false;
        skipFirstCaptureFrame = false;
        capturingRow = null;
        releaseCaptureLockNextFrame = true;
        RefreshBindingsDisplay();
    }

    // タブ閉じ・無効化時の即時キャプチャ解除
    private void CancelCaptureImmediate()
    {
        isCapturing = false;
        skipFirstCaptureFrame = false;
        releaseCaptureLockNextFrame = false;
        capturingRow = null;

        if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;
        if (pauseMenuUI != null) pauseMenuUI.IsCapturingInput = false;

        RefreshBindingsDisplay();
    }

    // 現在開いているタブの設定のみ即リセット
    private void OnClickResetCurrentProfile()
    {
        keyConfig.ResetProfileToDefault(currentProfile);
        if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);

        if (resetDefaultButton != null)
        {
            resetDefaultButton.transform.DOKill(complete: true);
            resetDefaultButton.transform.DOPunchScale(Vector3.one * 0.08f, 0.12f, vibrato: 1).SetUpdate(true);
        }

        pauseMenuUI?.SetFooterDescriptionText("現在のタブのキー設定を初期状態に戻しました。");
    }

    // 右リスト先頭へカーソル移動
    private void MoveFocusToRightList()
    {
        if (actionRows.Count > 0 && actionRows[0] != null && actionRows[0].bindButton != null)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
            SelectUIObject(actionRows[0].bindButton.gameObject);
        }
    }

    // 現在選択中の左タブボタンへカーソルを戻す
    private void ReturnFocusToLeftTab()
    {
        Button targetTab = (currentProfile == KeyConfigProfileType.KeyboardMouse) ? kbMouseTabButton : gamepadTabButton;
        if (targetTab != null)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlaySE(SoundType.ButtonClick);
            SelectUIObject(targetTab.gameObject);
        }
    }

    // 現在フォーカスが右リスト内の要素にあるか判定
    private bool IsFocusInRightList()
    {
        if (EventSystem.current == null) return false;
        GameObject current = EventSystem.current.currentSelectedGameObject;
        if (current == null) return false;

        if (resetDefaultButton != null && current == resetDefaultButton.gameObject) return true;
        if (exitListButton != null && current == exitListButton.gameObject) return true;

        foreach (var row in actionRows)
        {
            if (row != null && row.bindButton != null && current == row.bindButton.gameObject)
            {
                return true;
            }
        }
        return false;
    }

    // 選択中アクションの操作説明を下部説明帯へ表示
    private void UpdateFooterGuideForAction(GameAction action)
    {
        if (pauseMenuUI == null) return;
        bool isRequired = (keyConfig != null) && keyConfig.IsRequiredAction(action);
        string suffix = isRequired ? "（決定: 変更 / ←: 左タブへ戻る）" : "（決定: 変更・Delete/Selectで解除可 / ←: 左タブへ戻る）";
        pauseMenuUI.SetFooterDescriptionText($"{GetActionDescription(action)} {suffix}");
    }

    // アクションごとの説明文を返す
    private string GetActionDescription(GameAction action)
    {
        return action switch
        {
            GameAction.Jump => "ジャンプ・壁蹴り",
            GameAction.Dash => "ダッシュ・ステップ",
            GameAction.Attack => "メイン武器攻撃・チャージ",
            GameAction.SubAttack => "サブ武器攻撃・チャージ",
            GameAction.SwapMainNext => "メインギア切り替え（順送り）",
            GameAction.SwapMainPrev => "メインギア切り替え（逆送り）",
            GameAction.SwapSubNext => "サブギア切り替え（順送り）",
            GameAction.SwapSubPrev => "サブギア切り替え（逆送り）",
            _ => "ボタン設定"
        };
    }

    // 指定UIオブジェクトへ確実にフォーカスを合わせる
    private void SelectUIObject(GameObject target)
    {
        if (pauseMenuUI != null)
        {
            pauseMenuUI.SelectObject(target);
        }
        else if (EventSystem.current != null && target != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(target);
        }
    }

    // キーボード・ゲームパッドの左右単発入力を取得
    private int ReadHorizontalStep()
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
            if (stickX < -0.6f) return -1;
            if (stickX > 0.6f) return 1;
        }
        return 0;
    }
}