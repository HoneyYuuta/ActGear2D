using UnityEngine.Playables;

/// <summary>
/// 現在のプレイヤーの状態を保持・切り替えするステートマシン
/// </summary>
public class PlayerStateMachine
{
    public PlayerState CurrentState { get; private set; }

    // 最初の状態をセットして開始
    public void Initialize(PlayerState startingState)
    {
        CurrentState = startingState;
        CurrentState.Enter();
    }

    // 別の状態へ切り替え（前回の状態を抜けて、次の状態へ入る）
    public void ChangeState(PlayerState newState)
    {
        CurrentState.Exit();
        CurrentState = newState;
        CurrentState.Enter();
    }
}