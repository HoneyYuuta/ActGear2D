using UnityEngine;

/// <summary>
/// プレイヤー入力の窓口（インターフェース）
/// </summary>
public interface IPlayerInput
{
    float MoveInput { get; }      // 左右入力 (-1.0f ~ 1.0f)
    float VerticalInput { get; }  // 上下入力 (-1.0f ~ 1.0f)
    bool JumpPressed { get; }     // ジャンプを押した瞬間
    bool JumpHeld { get; }        // ジャンプ長押し
    bool DashPressed { get; }     // ダッシュを押した瞬間
    bool DashHeld { get; }        // ダッシュ長押し
    bool SwapGearPressed { get; } // ギア切り替えを押した瞬間
    bool AttackPressed { get; }   // 攻撃を押した瞬間
    bool AttackHeld { get; }      // ★攻撃を長押ししているか
}