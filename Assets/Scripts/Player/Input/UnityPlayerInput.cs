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

    public bool JumpPressed =>
        (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.buttonEast.wasPressedThisFrame));

    public bool JumpHeld =>
        (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
        (Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.buttonEast.isPressed));

    public bool DashPressed =>
        (Keyboard.current != null && (Keyboard.current.leftShiftKey.wasPressedThisFrame || Keyboard.current.cKey.wasPressedThisFrame)) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);

    public bool DashHeld =>
        (Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.cKey.isPressed)) ||
        (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed);

    // メインギア切り替え (Qキー OR Lトリガー)
    public bool SwapGearPressed =>
        (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame);

    // メインギア逆送り (Zキー)
    public bool SwapMainPrevPressed =>
        Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame;

    // ★サブギア切り替え (Eキー OR Rトリガー/ZR)
    public bool SwapSubGearPressed =>
        (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame);

    // ★サブギア逆送り (Cキー)
    public bool SwapSubPrevPressed =>
        Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;

    // メイン攻撃 (Yボタン / J / X / 左クリック)
    public bool AttackPressed =>
        (Keyboard.current != null && (Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.xKey.wasPressedThisFrame)) ||
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);

    public bool AttackHeld =>
        (Keyboard.current != null && (Keyboard.current.jKey.isPressed || Keyboard.current.xKey.isPressed)) ||
        (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
        (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);

    // サブ攻撃 (R1/右バンパー / 右クリック / K)
    public bool SubAttackPressed =>
        (Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame) ||
        (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame);

    public bool SubAttackHeld =>
        (Keyboard.current != null && Keyboard.current.kKey.isPressed) ||
        (Mouse.current != null && Mouse.current.rightButton.isPressed) ||
        (Gamepad.current != null && Gamepad.current.rightShoulder.isPressed);
}