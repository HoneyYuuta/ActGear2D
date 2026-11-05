using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤー全体の司令塔（Context / Facade）。
/// ステートマシンを保持し、新ステート（AirDash, AirBoost）を完全統合してループを回す。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(PlayerMover))]
[RequireComponent(typeof(UnityPlayerInput))]
public class PlayerController : MonoBehaviour
{
    private PlayerMover mover;
    private IPlayerInput playerInput;

    public PlayerStateMachine StateMachine { get; private set; }
    public PlayerGroundedState GroundedState { get; private set; }
    public PlayerAirborneState AirborneState { get; private set; }
    public PlayerDashState DashState { get; private set; }
    public PlayerWallSlideState WallSlideState { get; private set; }
    public PlayerHoverState HoverState { get; private set; }
    public PlayerAirDashState AirDashState { get; private set; }   // ★空中ダッシュステート
    public PlayerAirBoostState AirBoostState { get; private set; } // ★空中8方向ブーストステート

    // 残像エフェクト条件：ダッシュ中、ダッシュジャンプ中、ホバー中、空中ダッシュ中、ブースト中
    public bool ShouldEmitTrail =>
        mover.IsDashing ||
        (AirborneState != null && AirborneState.IsDashJumping && Mathf.Abs(mover.GetComponent<Rigidbody2D>().linearVelocity.x) > mover.MoveSpeed) ||
        (StateMachine != null && (StateMachine.CurrentState == HoverState || StateMachine.CurrentState == AirDashState || StateMachine.CurrentState == AirBoostState));

    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        playerInput = GetComponent<UnityPlayerInput>();

        StateMachine = new PlayerStateMachine();
        GroundedState = new PlayerGroundedState(this, StateMachine, mover, playerInput);
        AirborneState = new PlayerAirborneState(this, StateMachine, mover, playerInput);
        DashState = new PlayerDashState(this, StateMachine, mover, playerInput);
        WallSlideState = new PlayerWallSlideState(this, StateMachine, mover, playerInput);
        HoverState = new PlayerHoverState(this, StateMachine, mover, playerInput);
        AirDashState = new PlayerAirDashState(this, StateMachine, mover, playerInput);   // ★生成
        AirBoostState = new PlayerAirBoostState(this, StateMachine, mover, playerInput); // ★生成
    }

    void Start()
    {
        StateMachine.Initialize(GroundedState);
    }

    void Update()
    {
        mover.UpdateTimers(Time.deltaTime);
        StateMachine.CurrentState.LogicUpdate();
    }

    void FixedUpdate()
    {
        mover.CheckCollisions(playerInput.MoveInput);
        StateMachine.CurrentState.PhysicsUpdate();
    }
}