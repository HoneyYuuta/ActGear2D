using UnityEngine;

/// <summary>
/// すべてのプレイヤー状態の親クラス（抽象クラス）
/// </summary>
public abstract class PlayerState
{
    protected PlayerController player;
    protected PlayerStateMachine stateMachine;
    protected PlayerMover mover;
    protected IPlayerInput input;

    public PlayerState(PlayerController player, PlayerStateMachine stateMachine, PlayerMover mover, IPlayerInput input)
    {
        this.player = player;
        this.stateMachine = stateMachine;
        this.mover = mover;
        this.input = input;
    }

    public virtual void Enter() { }
    public virtual void Exit() { }
    public virtual void LogicUpdate() { }
    public virtual void PhysicsUpdate() { }
}