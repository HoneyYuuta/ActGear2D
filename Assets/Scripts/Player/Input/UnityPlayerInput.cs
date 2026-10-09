using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Unity 6 (New Input System) に対応した入力実装クラス
/// </summary>
public class UnityPlayerInput : MonoBehaviour, IPlayerInput
{
    // 左右移動（A/Dキー、左右矢印、スティック、十字キー左右）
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

    // 上下エイム（W/Sキー、上下矢印、スティック、十字キー上下）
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
                if (Mathf.Abs(stickY) > 0.2f) moveAimY(ref v, stickY);

                if (pad.dpad.up.isPressed) v = 1f;
                if (pad.dpad.down.isPressed) v = -1f;
            }

            return Mathf.Clamp(v, -1f, 1f);
        }
    }

    private void moveAimY(ref float v, float stickY)
    {
        v = Mathf.Sign(stickY);
    }

    // ジャンプ（スペースキー OR SwitchのBボタン）
    public bool JumpPressed =>
        (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.buttonEast.wasPressedThisFrame));

    public bool JumpHeld =>
        (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.buttonEast.isPressed));

    // ダッシュ（Shift / Cキー OR L1/LBボタン）
    public bool DashPressed =>
        (Keyboard.current != null && (Keyboard.current.leftShiftKey.wasPressedThisFrame || Keyboard.current.cKey.wasPressedThisFrame)) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);

    public bool DashHeld =>
        (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.cKey.isPressed)) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed);

    // ギア切り替え（Qキー OR Lトリガー / L2）
    public bool SwapGearPressed =>
        (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame);

    // 攻撃単発（Jキー / Xキー / マウス左クリック OR SwitchのYボタン）
    public bool AttackPressed =>
        (Keyboard.current != null && (Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.xKey.wasPressedThisFrame)) ||
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);

    // ★攻撃長押し（連射・チャージ用）
    public bool AttackHeld =>
        (Keyboard.current != null && (Keyboard.current.jKey.isPressed || Keyboard.current.xKey.isPressed)) ||
        (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
        (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);
}