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

    // メインギア切り替え
    bool SwapGearPressed { get; }         // ギア切り替えを押した瞬間 / 順送り (L2 / Q)
    bool SwapMainPrevPressed { get; }     // 逆送り (Z)
    bool SwapMainNextHeld { get; }        // メイン順送り長押し
    bool SwapMainPrevHeld { get; }        // メイン逆送り長押し

    // サブギア切り替え
    bool SwapSubGearPressed { get; }      // 順送り (R2 / E)
    bool SwapSubPrevPressed { get; }      // 逆送り (C)
    bool SwapSubNextHeld { get; }         // サブ順送り長押し
    bool SwapSubPrevHeld { get; }         // サブ逆送り長押し

    // メイン攻撃 (Y / 左クリック / J)
    bool AttackPressed { get; }   // 攻撃を押した瞬間
    bool AttackHeld { get; }      // 攻撃を長押ししているか

    // サブ攻撃 (R1 / 右クリック / K)
    bool SubAttackPressed { get; }
    bool SubAttackHeld { get; }
}