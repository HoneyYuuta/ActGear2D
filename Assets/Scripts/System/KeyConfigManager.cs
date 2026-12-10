using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

// リバインド対象のゲームプレイ操作
public enum GameAction
{
    Jump = 0,
    Dash = 1,
    Attack = 2,
    SubAttack = 3,
    SwapMainNext = 4,
    SwapMainPrev = 5,
    SwapSubNext = 6,
    SwapSubPrev = 7
}

// 2タブ操作プロファイル種別
public enum KeyConfigProfileType
{
    KeyboardMouse = 0,
    Gamepad = 1
}

// 割り当てデバイス種別
public enum BindingDevice
{
    None = 0,
    Keyboard = 1,
    Mouse = 2,
    Gamepad = 3
}

// マウスボタン種別
public enum MouseButtonType
{
    Left = 0,
    Right = 1,
    Middle = 2,
    Forward = 3,
    Back = 4
}

[Serializable]
public struct InputBindingCode : IEquatable<InputBindingCode>
{
    public BindingDevice device;
    public Key key;
    public MouseButtonType mouseButton;
    public GamepadButton gamepadButton;

    // キーボード単体用生成
    public static InputBindingCode FromKey(Key k) => new InputBindingCode
    {
        device = BindingDevice.Keyboard,
        key = k
    };

    // マウスボタン用生成
    public static InputBindingCode FromMouse(MouseButtonType btn) => new InputBindingCode
    {
        device = BindingDevice.Mouse,
        mouseButton = btn
    };

    // ゲームパッドボタン用生成
    public static InputBindingCode FromGamepad(GamepadButton btn) => new InputBindingCode
    {
        device = BindingDevice.Gamepad,
        gamepadButton = btn
    };

    // 未設定生成
    public static InputBindingCode None => new InputBindingCode { device = BindingDevice.None };

    // 今フレームに押された瞬間か判定
    public bool WasPressedThisFrame()
    {
        switch (device)
        {
            case BindingDevice.Keyboard:
                if (Keyboard.current == null || key == Key.None) return false;
                return Keyboard.current[key].wasPressedThisFrame;

            case BindingDevice.Mouse:
                if (Mouse.current == null) return false;
                ButtonControl mBtn = GetMouseControl(Mouse.current, mouseButton);
                return mBtn != null && mBtn.wasPressedThisFrame;

            case BindingDevice.Gamepad:
                if (Gamepad.current == null) return false;
                ButtonControl gBtn = Gamepad.current[gamepadButton];
                return gBtn != null && gBtn.wasPressedThisFrame;

            default:
                return false;
        }
    }

    // 長押し中か判定
    public bool IsPressed()
    {
        switch (device)
        {
            case BindingDevice.Keyboard:
                if (Keyboard.current == null || key == Key.None) return false;
                return Keyboard.current[key].isPressed;

            case BindingDevice.Mouse:
                if (Mouse.current == null) return false;
                ButtonControl mBtn = GetMouseControl(Mouse.current, mouseButton);
                return mBtn != null && mBtn.isPressed;

            case BindingDevice.Gamepad:
                if (Gamepad.current == null) return false;
                ButtonControl gBtn = Gamepad.current[gamepadButton];
                return gBtn != null && gBtn.isPressed;

            default:
                return false;
        }
    }

    // マウスボタンコントロールを取得
    private static ButtonControl GetMouseControl(Mouse mouse, MouseButtonType btn)
    {
        return btn switch
        {
            MouseButtonType.Left => mouse.leftButton,
            MouseButtonType.Right => mouse.rightButton,
            MouseButtonType.Middle => mouse.middleButton,
            MouseButtonType.Forward => mouse.forwardButton,
            MouseButtonType.Back => mouse.backButton,
            _ => null
        };
    }

    // UI表示用のボタン名を取得
    public string GetDisplayName()
    {
        switch (device)
        {
            case BindingDevice.Keyboard:
                return key == Key.None ? "---" : key.ToString();
            case BindingDevice.Mouse:
                return mouseButton switch
                {
                    MouseButtonType.Left => "Left Click",
                    MouseButtonType.Right => "Right Click",
                    MouseButtonType.Middle => "Middle Click",
                    MouseButtonType.Forward => "Mouse 4",
                    MouseButtonType.Back => "Mouse 5",
                    _ => "Mouse"
                };
            case BindingDevice.Gamepad:
                return gamepadButton switch
                {
                    GamepadButton.South => "A / Cross",
                    GamepadButton.East => "B / Circle",
                    GamepadButton.West => "X / Square",
                    GamepadButton.North => "Y / Triangle",
                    GamepadButton.LeftShoulder => "LB / L1",
                    GamepadButton.RightShoulder => "RB / R1",
                    GamepadButton.LeftTrigger => "LT / L2",
                    GamepadButton.RightTrigger => "RT / R2",
                    GamepadButton.LeftStick => "L-Stick Push",
                    GamepadButton.RightStick => "R-Stick Push",
                    _ => gamepadButton.ToString()
                };
            default:
                return "---";
        }
    }

    // 同一割り当てか比較
    public bool Equals(InputBindingCode other)
    {
        if (device != other.device) return false;
        return device switch
        {
            BindingDevice.Keyboard => key == other.key,
            BindingDevice.Mouse => mouseButton == other.mouseButton,
            BindingDevice.Gamepad => gamepadButton == other.gamepadButton,
            _ => true
        };
    }
}

[Serializable]
public class KeyConfigSaveData
{
    public InputBindingCode[] kbMouseBindings = new InputBindingCode[16];
    public InputBindingCode[] gamepadBindings = new InputBindingCode[8];
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム全体のキーコンフィグ設定（キーボード＆マウス2枠制 ＋ ゲームパッド1枠制の2タブ統合）を
/// 保持・判定・スワップ・消去保護・リセット・PlayerPrefs自動保存する管理クラス。
/// 
/// 主な担当機能：
/// 1. キーボード＆マウス（各アクション2枠とも同時有効）＋ ゲームパッド（1枠）の入力判定提供
/// 2. 同一プロファイル内での重複時自動スワップ付きリバインド（同一アクション内枠間スワップ含む）
/// 3. 必須アクションの最後の1枠を消滅させない消去・スワップ保護
/// 4. リバインド待ち中の入力キャプチャ（Delete / Selectで未設定解除、Esc / Startでキャンセル）
/// 5. PlayerPrefsへの自動保存・読み込み・初期設定へのリセット機能
/// =========================================================================================
/// </summary>
public class KeyConfigManager : MonoBehaviour
{
    private const string SaveKey = "ActGear2D_KeyConfig_v2";
    private const int ActionCount = 8;
    private const int KbMouseSlotsPerAction = 2;

    public static KeyConfigManager Instance { get; private set; }

    public event Action OnConfigChanged;

    private KeyConfigSaveData saveData;

    private static readonly GamepadButton[] RebindableGamepadButtons = new GamepadButton[]
    {
        GamepadButton.South,
        GamepadButton.East,
        GamepadButton.West,
        GamepadButton.North,
        GamepadButton.LeftShoulder,
        GamepadButton.RightShoulder,
        GamepadButton.LeftTrigger,
        GamepadButton.RightTrigger,
        GamepadButton.LeftStick,
        GamepadButton.RightStick
    };

    // インスタンスを確実に取得（未配置なら自動生成）
    public static KeyConfigManager EnsureInstance()
    {
        if (Instance != null) return Instance;

        KeyConfigManager found = FindAnyObjectByType<KeyConfigManager>();
        if (found != null) return found;

        GameObject obj = new GameObject("KeyConfigManager");
        return obj.AddComponent<KeyConfigManager>();
    }

    // シングルトン初期化と保存データの読み込み
    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadConfig();
    }

    // 破棄時の静的参照クリア
    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    // 指定アクションが今フレーム押されたか（キーボード/マウス2枠＋ゲームパッドを同時判定）
    public bool WasActionPressed(GameAction action)
    {
        int baseIdx = (int)action * KbMouseSlotsPerAction;
        if (saveData.kbMouseBindings[baseIdx].WasPressedThisFrame()) return true;
        if (saveData.kbMouseBindings[baseIdx + 1].WasPressedThisFrame()) return true;
        if (saveData.gamepadBindings[(int)action].WasPressedThisFrame()) return true;
        return false;
    }

    // 指定アクションが長押しされているか（キーボード/マウス2枠＋ゲームパッドを同時判定）
    public bool IsActionHeld(GameAction action)
    {
        int baseIdx = (int)action * KbMouseSlotsPerAction;
        if (saveData.kbMouseBindings[baseIdx].IsPressed()) return true;
        if (saveData.kbMouseBindings[baseIdx + 1].IsPressed()) return true;
        if (saveData.gamepadBindings[(int)action].IsPressed()) return true;
        return false;
    }

    // 指定プロファイルのスロット数を取得（KeyboardMouseは2、Gamepadは1）
    public int GetSlotCount(KeyConfigProfileType profile)
    {
        return profile == KeyConfigProfileType.KeyboardMouse ? KbMouseSlotsPerAction : 1;
    }

    // 最低1枠の割り当てが必須のアクションか判定（逆送り2種のみ全枠未設定を許可）
    public bool IsRequiredAction(GameAction action)
    {
        return action != GameAction.SwapMainPrev && action != GameAction.SwapSubPrev;
    }

    // 指定プロファイル・アクション・枠の現在割り当てを取得
    public InputBindingCode GetBinding(KeyConfigProfileType profile, GameAction action, int slotIndex = 0)
    {
        if (profile == KeyConfigProfileType.KeyboardMouse)
        {
            int clampedSlot = Mathf.Clamp(slotIndex, 0, KbMouseSlotsPerAction - 1);
            return saveData.kbMouseBindings[(int)action * KbMouseSlotsPerAction + clampedSlot];
        }
        return saveData.gamepadBindings[(int)action];
    }

    // 重複スワップおよび必須枠保護付きで割り当てを変更・自動保存（制限により拒否された場合はfalseを返す）
    public bool SetBindingWithSwap(KeyConfigProfileType profile, GameAction targetAction, int slotIndex, InputBindingCode newCode)
    {
        if (profile == KeyConfigProfileType.KeyboardMouse)
        {
            return SetKbMouseBindingWithSwap(targetAction, slotIndex, newCode);
        }
        return SetGamepadBindingWithSwap(targetAction, newCode);
    }

    // 1枠指定の簡易オーバーロード
    public bool SetBindingWithSwap(KeyConfigProfileType profile, GameAction targetAction, InputBindingCode newCode)
    {
        return SetBindingWithSwap(profile, targetAction, 0, newCode);
    }

    // キーボード＆マウス（2枠制）のスワップ・消去保護付き割り当て処理
    private bool SetKbMouseBindingWithSwap(GameAction targetAction, int slotIndex, InputBindingCode newCode)
    {
        int clampedSlot = Mathf.Clamp(slotIndex, 0, KbMouseSlotsPerAction - 1);
        int targetFlatIdx = (int)targetAction * KbMouseSlotsPerAction + clampedSlot;
        InputBindingCode[] arr = saveData.kbMouseBindings;
        InputBindingCode oldCode = arr[targetFlatIdx];

        if (oldCode.Equals(newCode)) return true;

        // 未設定への消去リクエスト時：必須アクションの最後の1枠は消去不可
        if (newCode.device == BindingDevice.None)
        {
            int otherSlotFlatIdx = (int)targetAction * KbMouseSlotsPerAction + (1 - clampedSlot);
            if (IsRequiredAction(targetAction) && arr[otherSlotFlatIdx].device == BindingDevice.None)
            {
                return false;
            }

            arr[targetFlatIdx] = InputBindingCode.None;
            SaveConfig();
            OnConfigChanged?.Invoke();
            return true;
        }

        // 重複キーが同プロファイル内の別枠にあるか探索
        int duplicateIdx = -1;
        for (int i = 0; i < arr.Length; i++)
        {
            if (i != targetFlatIdx && arr[i].Equals(newCode))
            {
                duplicateIdx = i;
                break;
            }
        }

        if (duplicateIdx >= 0)
        {
            GameAction dupAction = (GameAction)(duplicateIdx / KbMouseSlotsPerAction);
            int dupSlot = duplicateIdx % KbMouseSlotsPerAction;

            // 別アクションの最後の1枠を奪って空にしてしまうスワップは拒否
            if (dupAction != targetAction && oldCode.device == BindingDevice.None && IsRequiredAction(dupAction))
            {
                int dupOtherFlatIdx = (int)dupAction * KbMouseSlotsPerAction + (1 - dupSlot);
                if (arr[dupOtherFlatIdx].device == BindingDevice.None)
                {
                    return false;
                }
            }

            arr[duplicateIdx] = oldCode;
        }

        arr[targetFlatIdx] = newCode;
        SaveConfig();
        OnConfigChanged?.Invoke();
        return true;
    }

    // ゲームパッド（1枠制）のスワップ・消去保護付き割り当て処理
    private bool SetGamepadBindingWithSwap(GameAction targetAction, InputBindingCode newCode)
    {
        int targetIdx = (int)targetAction;
        InputBindingCode[] arr = saveData.gamepadBindings;
        InputBindingCode oldCode = arr[targetIdx];

        if (oldCode.Equals(newCode)) return true;

        // 未設定への消去リクエスト時：必須アクションは消去不可
        if (newCode.device == BindingDevice.None)
        {
            if (IsRequiredAction(targetAction))
            {
                return false;
            }

            arr[targetIdx] = InputBindingCode.None;
            SaveConfig();
            OnConfigChanged?.Invoke();
            return true;
        }

        // 重複ボタンが他アクションにあるか探索
        int duplicateIdx = -1;
        for (int i = 0; i < arr.Length; i++)
        {
            if (i != targetIdx && arr[i].Equals(newCode))
            {
                duplicateIdx = i;
                break;
            }
        }

        if (duplicateIdx >= 0)
        {
            GameAction dupAction = (GameAction)duplicateIdx;

            // 必須アクションの唯一のボタンを奪って未設定にしてしまうスワップは拒否
            if (oldCode.device == BindingDevice.None && IsRequiredAction(dupAction))
            {
                return false;
            }

            arr[duplicateIdx] = oldCode;
        }

        arr[targetIdx] = newCode;
        SaveConfig();
        OnConfigChanged?.Invoke();
        return true;
    }

    // リバインド待ち中に新しい入力（または消去・キャンセル）を検知
    public bool TryCaptureInputForProfile(KeyConfigProfileType profile, out InputBindingCode captured, out bool cancelled)
    {
        captured = InputBindingCode.None;
        cancelled = false;

        // 固定キャンセルキー（Esc / Start）
        if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame))
        {
            cancelled = true;
            return false;
        }

        if (profile == KeyConfigProfileType.KeyboardMouse)
        {
            // Deleteキーで未設定（None）へ消去
            if (Keyboard.current != null && Keyboard.current.deleteKey.wasPressedThisFrame)
            {
                captured = InputBindingCode.None;
                return true;
            }

            if (Keyboard.current != null)
            {
                foreach (KeyControl kc in Keyboard.current.allKeys)
                {
                    if (kc == null || !kc.wasPressedThisFrame) continue;
                    if (IsFixedMovementOrSystemKey(kc.keyCode)) continue;

                    captured = InputBindingCode.FromKey(kc.keyCode);
                    return true;
                }
            }

            if (Mouse.current != null)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame) { captured = InputBindingCode.FromMouse(MouseButtonType.Left); return true; }
                if (Mouse.current.rightButton.wasPressedThisFrame) { captured = InputBindingCode.FromMouse(MouseButtonType.Right); return true; }
                if (Mouse.current.middleButton.wasPressedThisFrame) { captured = InputBindingCode.FromMouse(MouseButtonType.Middle); return true; }
                if (Mouse.current.forwardButton.wasPressedThisFrame) { captured = InputBindingCode.FromMouse(MouseButtonType.Forward); return true; }
                if (Mouse.current.backButton.wasPressedThisFrame) { captured = InputBindingCode.FromMouse(MouseButtonType.Back); return true; }
            }
        }
        else if (profile == KeyConfigProfileType.Gamepad && Gamepad.current != null)
        {
            // Selectボタンで未設定（None）へ消去
            if (Gamepad.current.selectButton.wasPressedThisFrame)
            {
                captured = InputBindingCode.None;
                return true;
            }

            foreach (GamepadButton btn in RebindableGamepadButtons)
            {
                ButtonControl ctrl = Gamepad.current[btn];
                if (ctrl != null && ctrl.wasPressedThisFrame)
                {
                    captured = InputBindingCode.FromGamepad(btn);
                    return true;
                }
            }
        }

        return false;
    }

    // 移動固定キーおよびシステム・消去固定キーをリバインド対象から除外
    private bool IsFixedMovementOrSystemKey(Key k)
    {
        return k == Key.None ||
               k == Key.Escape ||
               k == Key.Delete ||
               k == Key.W || k == Key.A || k == Key.S || k == Key.D ||
               k == Key.UpArrow || k == Key.DownArrow || k == Key.LeftArrow || k == Key.RightArrow;
    }

    // 指定したプロファイルのみ初期設定へ戻す
    public void ResetProfileToDefault(KeyConfigProfileType profile)
    {
        if (profile == KeyConfigProfileType.KeyboardMouse)
        {
            ApplyDefaultKeyboardMouse(saveData.kbMouseBindings);
        }
        else
        {
            ApplyDefaultGamepad(saveData.gamepadBindings);
        }

        SaveConfig();
        OnConfigChanged?.Invoke();
    }

    // 全プロファイルを初期設定へ戻す
    public void ResetAllToDefault()
    {
        saveData = CreateDefaultSaveData();
        SaveConfig();
        OnConfigChanged?.Invoke();
    }

    // PlayerPrefsから読み込み（未保存時や不正サイズ時は初期値生成）
    private void LoadConfig()
    {
        if (PlayerPrefs.HasKey(SaveKey))
        {
            string json = PlayerPrefs.GetString(SaveKey);
            KeyConfigSaveData loaded = JsonUtility.FromJson<KeyConfigSaveData>(json);
            if (loaded != null &&
                loaded.kbMouseBindings != null && loaded.kbMouseBindings.Length == ActionCount * KbMouseSlotsPerAction &&
                loaded.gamepadBindings != null && loaded.gamepadBindings.Length == ActionCount)
            {
                saveData = loaded;
                return;
            }
        }

        saveData = CreateDefaultSaveData();
    }

    // PlayerPrefsへJSON形式で自動保存
    private void SaveConfig()
    {
        string json = JsonUtility.ToJson(saveData);
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();
    }

    // デフォルト一式を生成
    private KeyConfigSaveData CreateDefaultSaveData()
    {
        KeyConfigSaveData data = new KeyConfigSaveData();
        ApplyDefaultKeyboardMouse(data.kbMouseBindings);
        ApplyDefaultGamepad(data.gamepadBindings);
        return data;
    }

    // 指定アクションのキーボード＆マウス枠1・枠2へ初期値を設定
    private void SetKbMouseDefaultPair(InputBindingCode[] arr, GameAction action, InputBindingCode slot0, InputBindingCode slot1)
    {
        int baseIdx = (int)action * KbMouseSlotsPerAction;
        arr[baseIdx] = slot0;
        arr[baseIdx + 1] = slot1;
    }

    // キーボード＆マウス2枠制の初期割り当て
    private void ApplyDefaultKeyboardMouse(InputBindingCode[] arr)
    {
        SetKbMouseDefaultPair(arr, GameAction.Jump, InputBindingCode.FromKey(Key.Space), InputBindingCode.None);
        SetKbMouseDefaultPair(arr, GameAction.Dash, InputBindingCode.FromKey(Key.LeftShift), InputBindingCode.None);
        SetKbMouseDefaultPair(arr, GameAction.Attack, InputBindingCode.FromKey(Key.J), InputBindingCode.FromMouse(MouseButtonType.Left));
        SetKbMouseDefaultPair(arr, GameAction.SubAttack, InputBindingCode.FromKey(Key.K), InputBindingCode.FromMouse(MouseButtonType.Right));
        SetKbMouseDefaultPair(arr, GameAction.SwapMainNext, InputBindingCode.FromKey(Key.Q), InputBindingCode.None);
        SetKbMouseDefaultPair(arr, GameAction.SwapMainPrev, InputBindingCode.FromKey(Key.Z), InputBindingCode.None);
        SetKbMouseDefaultPair(arr, GameAction.SwapSubNext, InputBindingCode.FromKey(Key.E), InputBindingCode.None);
        SetKbMouseDefaultPair(arr, GameAction.SwapSubPrev, InputBindingCode.FromKey(Key.C), InputBindingCode.None);
    }

    // コントローラー1枠制の初期割り当て
    private void ApplyDefaultGamepad(InputBindingCode[] arr)
    {
        arr[(int)GameAction.Jump] = InputBindingCode.FromGamepad(GamepadButton.South);
        arr[(int)GameAction.Dash] = InputBindingCode.FromGamepad(GamepadButton.LeftShoulder);
        arr[(int)GameAction.Attack] = InputBindingCode.FromGamepad(GamepadButton.West);
        arr[(int)GameAction.SubAttack] = InputBindingCode.FromGamepad(GamepadButton.RightShoulder);
        arr[(int)GameAction.SwapMainNext] = InputBindingCode.FromGamepad(GamepadButton.LeftTrigger);
        arr[(int)GameAction.SwapMainPrev] = InputBindingCode.None;
        arr[(int)GameAction.SwapSubNext] = InputBindingCode.FromGamepad(GamepadButton.RightTrigger);
        arr[(int)GameAction.SwapSubPrev] = InputBindingCode.None;
    }
}