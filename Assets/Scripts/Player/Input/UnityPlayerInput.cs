using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// Unity 6 Input Systemから移動・上下エイム入力（固定）を取得し、
/// 各アクション入力はKeyConfigManagerの設定を参照してIPlayerInput経由で提供するクラス。
/// 
/// 主な担当機能：
/// 1. 固定の左右・上下エイム入力（WASD / 矢印キー / 左スティック / 十字キー）の取得
/// 2. KeyConfigManager（キーマウ・キーボードのみ・コントローラー）に基づく全8アクション判定
/// 3. ポーズ中の入力安全ブロック
/// =========================================================================================
/// </summary>
public class UnityPlayerInput : MonoBehaviour, IPlayerInput
{
    private KeyConfigManager keyConfig;

    // 起動時にKeyConfigManager参照を自動確保
    void Awake()
    {
        keyConfig = KeyConfigManager.EnsureInstance();
    }

    // ゲームプレイ入力をブロックすべき状態か判定
    private bool IsGameplayInputBlocked => PauseManager.IsPaused || GearManager.IsQuickSwapOpen;

    // 水平方向入力（-1.0f ～ 1.0f、固定）
    public float MoveInput
    {
        get
        {
            if (IsGameplayInputBlocked) return 0f;

            float move = 0f;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move += 1f;
            }

            var pad = Gamepad.current;
            if (pad != null)
            {
                float stickX = pad.leftStick.x.ReadValue();
                if (Mathf.Abs(stickX) > 0.2f) move = Mathf.Sign(stickX);

                if (pad.dpad.left.isPressed) move = -1f;
                if (pad.dpad.right.isPressed) move = 1f;
            }

            return Mathf.Clamp(move, -1f, 1f);
        }
    }

    // 垂直方向入力（-1.0f ～ 1.0f、固定）
    public float VerticalInput
    {
        get
        {
            if (IsGameplayInputBlocked) return 0f;

            float v = 0f;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) v += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) v -= 1f;
            }

            var pad = Gamepad.current;
            if (pad != null)
            {
                float stickY = pad.leftStick.y.ReadValue();
                if (Mathf.Abs(stickY) > 0.2f) v = Mathf.Sign(stickY);

                if (pad.dpad.up.isPressed) v = 1f;
                if (pad.dpad.down.isPressed) v = -1f;
            }

            return Mathf.Clamp(v, -1f, 1f);
        }
    }

    // キーコンフィグ参照の取得
    private KeyConfigManager Config
    {
        get
        {
            if (keyConfig == null) keyConfig = KeyConfigManager.EnsureInstance();
            return keyConfig;
        }
    }

    public bool JumpPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.Jump);
    public bool JumpHeld => !IsGameplayInputBlocked && Config.IsActionHeld(GameAction.Jump);

    public bool DashPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.Dash);
    public bool DashHeld => !IsGameplayInputBlocked && Config.IsActionHeld(GameAction.Dash);

    public bool SwapGearPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.SwapMainNext);
    public bool SwapMainPrevPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.SwapMainPrev);
    public bool SwapMainNextHeld => !PauseManager.IsPaused && Config.IsActionHeld(GameAction.SwapMainNext);
    public bool SwapMainPrevHeld => !PauseManager.IsPaused && Config.IsActionHeld(GameAction.SwapMainPrev);

    public bool SwapSubGearPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.SwapSubNext);
    public bool SwapSubPrevPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.SwapSubPrev);
    public bool SwapSubNextHeld => !PauseManager.IsPaused && Config.IsActionHeld(GameAction.SwapSubNext);
    public bool SwapSubPrevHeld => !PauseManager.IsPaused && Config.IsActionHeld(GameAction.SwapSubPrev);

    public bool AttackPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.Attack);
    public bool AttackHeld => !IsGameplayInputBlocked && Config.IsActionHeld(GameAction.Attack);

    public bool SubAttackPressed => !IsGameplayInputBlocked && Config.WasActionPressed(GameAction.SubAttack);
    public bool SubAttackHeld => !IsGameplayInputBlocked && Config.IsActionHeld(GameAction.SubAttack);
}