using UnityEngine;

/// <summary>
/// プレイヤー全体の司令塔（Context）
/// ステートマシンを回す責任を持つ
/// </summary>
[RequireComponent(typeof(PlayerMover))]
[RequireComponent(typeof(UnityPlayerInput))]
public class PlayerController : MonoBehaviour
{
    private PlayerMover mover;
    private IPlayerInput playerInput;

    // ステートマシンと各ステート
    public PlayerStateMachine StateMachine { get; private set; }
    public PlayerGroundedState GroundedState { get; private set; }
    public PlayerAirborneState AirborneState { get; private set; }
    public PlayerDashState DashState { get; private set; }
    public PlayerWallSlideState WallSlideState { get; private set; }

    // 残像エフェクト用の公開フラグ
    public bool ShouldEmitTrail =>
        mover.IsDashing || (AirborneState != null && AirborneState.IsDashJumping && Mathf.Abs(mover.GetComponent<Rigidbody2D>().linearVelocity.x) > mover.MoveSpeed);

    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        playerInput = GetComponent<UnityPlayerInput>();

        // ステートマシンの構築
        StateMachine = new PlayerStateMachine();
        GroundedState = new PlayerGroundedState(this, StateMachine, mover, playerInput);
        AirborneState = new PlayerAirborneState(this, StateMachine, mover, playerInput);
        DashState = new PlayerDashState(this, StateMachine, mover, playerInput);
        WallSlideState = new PlayerWallSlideState(this, StateMachine, mover, playerInput);
    }

    void Start()
    {
        // 最初は地上ステートから開始
        StateMachine.Initialize(GroundedState);
    }

    void Update()
    {
        // タイマー更新
        mover.UpdateTimers(Time.deltaTime);

        // 現在のステートのロジック更新（入力検知や状態遷移）
        StateMachine.CurrentState.LogicUpdate();
    }

    void FixedUpdate()
    {
        // 判定更新
        mover.CheckCollisions(playerInput.MoveInput);

        // 現在のステートの物理更新
        StateMachine.CurrentState.PhysicsUpdate();
    }
}