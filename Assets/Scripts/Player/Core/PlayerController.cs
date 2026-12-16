using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// プレイヤー全体の司令塔（Context / Facade）。
/// ステートマシンを保持して更新ループを回し、各種武器参照のキャッシュと攻撃中フラグを提供する。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(PlayerMover))]
[RequireComponent(typeof(UnityPlayerInput))]
public class PlayerController : MonoBehaviour
{
    private PlayerMover mover;
    private IPlayerInput playerInput;

    // 武器コンポーネントのキャッシュ（非アクティブ子オブジェクトも含めて初回に1度だけ取得）
    public SwordCombat Sword { get; private set; }
    public FighterCombat Fighter { get; private set; }
    public ArmorCombat Armor { get; private set; }
    public BalanceSubWeapon BalanceSub { get; private set; }
    public FighterSubWeapon FighterSub { get; private set; }
    public ArmorSubWeapon ArmorSub { get; private set; }

    public PlayerStateMachine StateMachine { get; private set; }
    public PlayerGroundedState GroundedState { get; private set; }
    public PlayerAirborneState AirborneState { get; private set; }
    public PlayerDashState DashState { get; private set; }
    public PlayerWallSlideState WallSlideState { get; private set; }
    public PlayerHoverState HoverState { get; private set; }
    public PlayerAirDashState AirDashState { get; private set; }
    public PlayerAirBoostState AirBoostState { get; private set; }

    // メイン武器のいずれかが攻撃中・後隙中か
    public bool IsMainAttacking =>
        (Sword != null && Sword.gameObject.activeInHierarchy && Sword.IsAttacking) ||
        (Fighter != null && Fighter.gameObject.activeInHierarchy && Fighter.IsAttacking) ||
        (Armor != null && Armor.gameObject.activeInHierarchy && Armor.IsBusy);

    // サブ武器のいずれかが攻撃中・後隙中か
    public bool IsSubAttacking =>
        (FighterSub != null && FighterSub.gameObject.activeInHierarchy && FighterSub.IsAttacking) ||
        (ArmorSub != null && ArmorSub.gameObject.activeInHierarchy && ArmorSub.IsAttacking);

    // いずれかのメイン・サブ武器が現在攻撃中かどうか
    public bool IsAttacking => IsMainAttacking || IsSubAttacking;

    // 残像エフェクト発生条件の判定
    public bool ShouldEmitTrail =>
        mover.IsDashing ||
        (AirborneState != null && AirborneState.IsDashJumping && Mathf.Abs(mover.GetComponent<Rigidbody2D>().linearVelocity.x) > mover.MoveSpeed) ||
        (Sword != null && Sword.gameObject.activeInHierarchy && Sword.IsIssenMoving) ||
        (StateMachine != null && (StateMachine.CurrentState == HoverState || StateMachine.CurrentState == AirDashState || StateMachine.CurrentState == AirBoostState));

    // コンポーネント初期化とステートマシンの構築
    void Awake()
    {
        mover = GetComponent<PlayerMover>();
        playerInput = GetComponent<UnityPlayerInput>();

        // 非アクティブな武器もすべて含めてキャッシュ
        Sword = GetComponentInChildren<SwordCombat>(true);
        Fighter = GetComponentInChildren<FighterCombat>(true);
        Armor = GetComponentInChildren<ArmorCombat>(true);
        BalanceSub = GetComponentInChildren<BalanceSubWeapon>(true);
        FighterSub = GetComponentInChildren<FighterSubWeapon>(true);
        ArmorSub = GetComponentInChildren<ArmorSubWeapon>(true);

        StateMachine = new PlayerStateMachine();
        GroundedState = new PlayerGroundedState(this, StateMachine, mover, playerInput);
        AirborneState = new PlayerAirborneState(this, StateMachine, mover, playerInput);
        DashState = new PlayerDashState(this, StateMachine, mover, playerInput);
        WallSlideState = new PlayerWallSlideState(this, StateMachine, mover, playerInput);
        HoverState = new PlayerHoverState(this, StateMachine, mover, playerInput);
        AirDashState = new PlayerAirDashState(this, StateMachine, mover, playerInput);
        AirBoostState = new PlayerAirBoostState(this, StateMachine, mover, playerInput);
    }

    // 初期ステートの開始
    void Start()
    {
        StateMachine.Initialize(GroundedState);
    }

    // 毎フレームのロジック更新
    void Update()
    {
        if (PauseManager.IsPaused || GearManager.IsQuickSwapOpen) return;
        mover.UpdateTimers(Time.deltaTime);
        StateMachine.CurrentState.LogicUpdate();
    }

    // 固定フレームの物理更新
    void FixedUpdate()
    {
        mover.CheckCollisions(playerInput.MoveInput);
        StateMachine.CurrentState.PhysicsUpdate();
    }
}