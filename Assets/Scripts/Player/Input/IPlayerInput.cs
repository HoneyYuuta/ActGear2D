using UnityEngine;

//プレイヤー入力の窓口（インターフェース）
//これにより、キーボードでもパッドでもAIでも同じように扱える

public interface IPlayerInput
{
    float MoveInput { get; }      //左右の入力 (-1.0f ~ 1.0f)
    bool JumpPressed { get; }     //ジャンプボタンを押した瞬間
    bool JumpHeld { get; }        //ジャンプボタンを押し続けているか（可変ジャンプ用）
    bool DashPressed { get; }   //ダッシュボタンを押した瞬間
    bool DashHeld { get; }      //ダッシュボタンを押し続けているか
    bool AttackPressed { get; }

    bool SwapGearPressed { get; }

    //今後ここに追加していく
    //bool MainAttackPressed { get; }
    //bool SubAbilityPressed { get; }
}