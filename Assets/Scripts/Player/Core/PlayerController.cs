using UnityEngine;

[RequireComponent(typeof(PlayerMover))]
[RequireComponent(typeof(UnityPlayerInput))]
public class PlayerController : MonoBehaviour
{
    private PlayerMover mover;
    private IPlayerInput playerInput;

    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        playerInput = GetComponent<UnityPlayerInput>();
    }

    void Update()
    {
        // 1. ダッシュ開始
        if (playerInput.DashPressed)
        {
            mover.StartDash();
        }

        // ダッシュボタン離しで地上ダッシュ停止
        if (!playerInput.DashHeld && mover.IsDashing)
        {
            mover.StopDash();
        }

        // 2. ジャンプ / 壁蹴り判定
        if (playerInput.JumpPressed)
        {
            if (mover.IsGrounded)
            {
                mover.Jump();
            }
            else if (mover.CanWallJump)
            {
                // ダッシュボタンを押している時「だけ」ダッシュ壁蹴り！（自動継続は一切しない）
                bool isDashKick = playerInput.DashHeld;
                mover.WallJump(isDashKick);
            }
        }

        // 3. 可変ジャンプ（ボタン離しで上昇カット）
        if (!playerInput.JumpHeld)
        {
            mover.CutJump();
        }
    }

    void FixedUpdate()
    {
        // 入力方向を渡して壁判定・接地判定を更新
        mover.CheckCollisions(playerInput.MoveInput);
        mover.TickMovement(playerInput.MoveInput, Time.fixedDeltaTime);
    }
}