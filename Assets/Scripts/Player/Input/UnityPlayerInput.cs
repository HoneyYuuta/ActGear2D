using UnityEngine;
using UnityEngine.InputSystem;

public class UnityPlayerInput : MonoBehaviour, IPlayerInput
{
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

    // スペースキー OR Bボタン（南ボタン/東ボタン両対応）
    public bool JumpPressed =>
        (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.buttonEast.wasPressedThisFrame));

    public bool JumpHeld =>
        (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.buttonEast.isPressed));

    // Shift / Cキー OR L1ボタン（左ショルダー）
    public bool DashPressed =>
        (Keyboard.current != null && (Keyboard.current.leftShiftKey.wasPressedThisFrame || Keyboard.current.cKey.wasPressedThisFrame)) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);

    public bool DashHeld =>
        (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.cKey.isPressed)) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed);

    // Qキー または Lトリガー（L2 / LT）でギア切り替え
    public bool SwapGearPressed =>
        (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame);

    // Jキー / Xキー / マウス左クリック OR SwitchのYボタン（西ボタン/左ボタン）
    public bool AttackPressed =>
        (Keyboard.current != null && (Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.xKey.wasPressedThisFrame)) ||
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);
}