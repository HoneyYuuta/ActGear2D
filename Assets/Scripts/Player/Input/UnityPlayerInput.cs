using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// Unity 6 Input Systemから直接キーボード・マウス・パッド入力を取得し、
/// IPlayerInputインターフェースを実装してゲーム全体へ入力情報を提供するクラス。
/// 
/// 主な担当機能：
/// 1. 左右・上下エイム入力の統合取得
/// 2. 各種アクションボタン（ジャンプ・ダッシュ・攻撃・サブ攻撃）の押下・ホールド検知
/// 3. メインギア（Q/Z）およびサブギア（E/C）の順送り・逆送り入力の個別管理
/// =========================================================================================
/// </summary>
public class UnityPlayerInput : MonoBehaviour, IPlayerInput
{
    // 水平方向入力（-1.0f ～ 1.0f）
    public float MoveInput
    {
        get
        {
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

    // 垂直方向入力（-1.0f ～ 1.0f）
    public float VerticalInput
    {
        get
        {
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

    // ジャンプ押下
    public bool JumpPressed =>
        (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.buttonEast.wasPressedThisFrame));

    // ジャンプ長押し
    public bool JumpHeld =>
        (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.buttonEast.isPressed));

    // ダッシュ押下（LeftShiftに一本化）
    public bool DashPressed =>
        (Keyboard.current != null && Keyboard.current.leftShiftKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);

    // ダッシュ長押し（LeftShiftに一本化）
    public bool DashHeld =>
        (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed);

    // メインギア切り替え順送り (Qキー / Lトリガー)
    public bool SwapGearPressed =>
        (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame);

    // メインギア逆送り (Zキー)
    public bool SwapMainPrevPressed =>
        Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame;

    // サブギア切り替え順送り (Eキー / Rトリガー)
    public bool SwapSubGearPressed =>
        (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame);

    // サブギア逆送り (Cキー専用)
    public bool SwapSubPrevPressed =>
        Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;

    // メイン攻撃押下 (J / X / 左クリック / 西ボタン)
    public bool AttackPressed =>
        (Keyboard.current != null && (Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.xKey.wasPressedThisFrame)) ||
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);

    // メイン攻撃長押し
    public bool AttackHeld =>
        (Keyboard.current != null && (Keyboard.current.jKey.isPressed || Keyboard.current.xKey.isPressed)) ||
        (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
        (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);

    // サブ攻撃押下 (K / 右クリック / R1)
    public bool SubAttackPressed =>
        (Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame) ||
        (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);

    // サブ攻撃長押し
    public bool SubAttackHeld =>
        (Keyboard.current != null && Keyboard.current.kKey.isPressed) ||
        (Mouse.current != null && Mouse.current.rightButton.isPressed) ||
        (Gamepad.current != null && Gamepad.current.rightShoulder.isPressed);
}