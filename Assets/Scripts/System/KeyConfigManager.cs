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

// 3つの独立操作プロファイル種別
public enum KeyConfigProfileType
{
    KeyboardMouse = 0,
    KeyboardOnly = 1,
    Gamepad = 2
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

    // UI表示用のわかりやすいボタン名を取得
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
    public KeyConfigProfileType activeKeyboardProfile = KeyConfigProfileType.KeyboardOnly;
    public InputBindingCode[] kbMouseBindings = new InputBindingCode[8];
    public InputBindingCode[] kbOnlyBindings = new InputBindingCode[8];
    public InputBindingCode[] gamepadBindings = new InputBindingCode[8];
}

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ゲーム全体のキーコンフィグ設定（キーマウ・キーボードのみ・コントローラーの3モード）を
/// 保持・判定・スワップ・リセット・PlayerPrefs自動保存する管理クラス。
/// 
/// 主な担当機能：
/// 1. 選択中のキーボードモード（キーマウ or キーボードのみ）＋ コントローラーの入力判定提供
/// 2. 同一プロファイル内での重複時自動スワップ付きリバインド
/// 3. リバインド待ち中のキーボード・マウス・ゲームパッド入力のリアルタイムキャプチャ
/// 4. PlayerPrefsへの自動保存・読み込み・初期設定へのリセット機能
/// =========================================================================================
/// </summary>
public class KeyConfigManager : MonoBehaviour
{
    private const string SaveKey = "ActGear2D_KeyConfig_v1";

    [Header("初期選択キーボードモード")]
    [SerializeField] private KeyConfigProfileType defaultKeyboardProfile = KeyConfigProfileType.KeyboardOnly;

    public static KeyConfigManager Instance { get; private set; }

    public KeyConfigProfileType ActiveKeyboardProfile => saveData.activeKeyboardProfile;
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

    // 指定アクションが今フレーム押されたか（有効なキーボードモード＋ゲームパッド）
    public bool WasActionPressed(GameAction action)
    {
        int idx = (int)action;
        InputBindingCode[] activeKb = GetProfileArray(saveData.activeKeyboardProfile);
        if (activeKb != null && activeKb[idx].WasPressedThisFrame()) return true;
        if (saveData.gamepadBindings[idx].WasPressedThisFrame()) return true;
        return false;
    }

    // 指定アクションが長押しされているか（有効なキーボードモード＋ゲームパッド）
    public bool IsActionHeld(GameAction action)
    {
        int idx = (int)action;
        InputBindingCode[] activeKb = GetProfileArray(saveData.activeKeyboardProfile);
        if (activeKb != null && activeKb[idx].IsPressed()) return true;
        if (saveData.gamepadBindings[idx].IsPressed()) return true;
        return false;
    }

    // 使用するキーボードモード（キーマウ or キーボードのみ）を切り替え保存
    public void SetActiveKeyboardProfile(KeyConfigProfileType profile)
    {
        if (profile != KeyConfigProfileType.KeyboardMouse && profile != KeyConfigProfileType.KeyboardOnly) return;

        saveData.activeKeyboardProfile = profile;
        SaveConfig();
        OnConfigChanged?.Invoke();
    }

    // 指定プロファイル・アクションの現在割り当てを取得
    public InputBindingCode GetBinding(KeyConfigProfileType profile, GameAction action)
    {
        InputBindingCode[] arr = GetProfileArray(profile);
        return (arr != null) ? arr[(int)action] : InputBindingCode.None;
    }

    // 重複があれば互いに入れ替え（スワップ）して割り当てを変更・自動保存
    public void SetBindingWithSwap(KeyConfigProfileType profile, GameAction targetAction, InputBindingCode newCode)
    {
        InputBindingCode[] arr = GetProfileArray(profile);
        if (arr == null) return;

        int targetIdx = (int)targetAction;
        InputBindingCode oldCode = arr[targetIdx];

        if (newCode.device != BindingDevice.None)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                if (i != targetIdx && arr[i].Equals(newCode))
                {
                    arr[i] = oldCode;
                    break;
                }
            }
        }

        arr[targetIdx] = newCode;
        SaveConfig();
        OnConfigChanged?.Invoke();
    }

    // リバインド待ち中に新しい入力（またはキャンセル）を検知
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

        if (profile == KeyConfigProfileType.KeyboardMouse || profile == KeyConfigProfileType.KeyboardOnly)
        {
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

            if (profile == KeyConfigProfileType.KeyboardMouse && Mouse.current != null)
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

    // 移動固定キーおよびシステム固定キーをリバインド対象から除外
    private bool IsFixedMovementOrSystemKey(Key k)
    {
        return k == Key.None ||
               k == Key.Escape ||
               k == Key.W || k == Key.A || k == Key.S || k == Key.D ||
               k == Key.UpArrow || k == Key.DownArrow || k == Key.LeftArrow || k == Key.RightArrow;
    }

    // 指定したプロファイルのみ初期設定へ戻す
    public void ResetProfileToDefault(KeyConfigProfileType profile)
    {
        switch (profile)
        {
            case KeyConfigProfileType.KeyboardMouse:
                ApplyDefaultKeyboardMouse(saveData.kbMouseBindings);
                break;
            case KeyConfigProfileType.KeyboardOnly:
                ApplyDefaultKeyboardOnly(saveData.kbOnlyBindings);
                break;
            case KeyConfigProfileType.Gamepad:
                ApplyDefaultGamepad(saveData.gamepadBindings);
                break;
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

    // PlayerPrefsから読み込み（未保存時は初期値生成）
    private void LoadConfig()
    {
        if (PlayerPrefs.HasKey(SaveKey))
        {
            string json = PlayerPrefs.GetString(SaveKey);
            KeyConfigSaveData loaded = JsonUtility.FromJson<KeyConfigSaveData>(json);
            if (loaded != null &&
                loaded.kbMouseBindings != null && loaded.kbMouseBindings.Length == 8 &&
                loaded.kbOnlyBindings != null && loaded.kbOnlyBindings.Length == 8 &&
                loaded.gamepadBindings != null && loaded.gamepadBindings.Length == 8)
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

    // プロファイル種別に応じた配列取得
    private InputBindingCode[] GetProfileArray(KeyConfigProfileType profile)
    {
        return profile switch
        {
            KeyConfigProfileType.KeyboardMouse => saveData.kbMouseBindings,
            KeyConfigProfileType.KeyboardOnly => saveData.kbOnlyBindings,
            KeyConfigProfileType.Gamepad => saveData.gamepadBindings,
            _ => null
        };
    }

    // デフォルト一式を生成
    private KeyConfigSaveData CreateDefaultSaveData()
    {
        KeyConfigSaveData data = new KeyConfigSaveData();
        data.activeKeyboardProfile = defaultKeyboardProfile;
        ApplyDefaultKeyboardMouse(data.kbMouseBindings);
        ApplyDefaultKeyboardOnly(data.kbOnlyBindings);
        ApplyDefaultGamepad(data.gamepadBindings);
        return data;
    }

    // キーマウ初期割り当て
    private void ApplyDefaultKeyboardMouse(InputBindingCode[] arr)
    {
        arr[(int)GameAction.Jump] = InputBindingCode.FromKey(Key.Space);
        arr[(int)GameAction.Dash] = InputBindingCode.FromKey(Key.LeftShift);
        arr[(int)GameAction.Attack] = InputBindingCode.FromMouse(MouseButtonType.Left);
        arr[(int)GameAction.SubAttack] = InputBindingCode.FromMouse(MouseButtonType.Right);
        arr[(int)GameAction.SwapMainNext] = InputBindingCode.FromKey(Key.Q);
        arr[(int)GameAction.SwapMainPrev] = InputBindingCode.FromKey(Key.Z);
        arr[(int)GameAction.SwapSubNext] = InputBindingCode.FromKey(Key.E);
        arr[(int)GameAction.SwapSubPrev] = InputBindingCode.FromKey(Key.C);
    }

    // キーボードのみ初期割り当て
    private void ApplyDefaultKeyboardOnly(InputBindingCode[] arr)
    {
        arr[(int)GameAction.Jump] = InputBindingCode.FromKey(Key.Space);
        arr[(int)GameAction.Dash] = InputBindingCode.FromKey(Key.LeftShift);
        arr[(int)GameAction.Attack] = InputBindingCode.FromKey(Key.J);
        arr[(int)GameAction.SubAttack] = InputBindingCode.FromKey(Key.K);
        arr[(int)GameAction.SwapMainNext] = InputBindingCode.FromKey(Key.Q);
        arr[(int)GameAction.SwapMainPrev] = InputBindingCode.FromKey(Key.Z);
        arr[(int)GameAction.SwapSubNext] = InputBindingCode.FromKey(Key.E);
        arr[(int)GameAction.SwapSubPrev] = InputBindingCode.FromKey(Key.C);
    }

    // コントローラー初期割り当て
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