using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// テスト用サンドバッグ敵クラス。
/// EnemyBaseを継承し、テスト用に接触でのジャスト回避成立を許可。
/// =========================================================================================
/// </summary>
public class DummyEnemy : EnemyBase
{
    protected override bool AllowJustEvadeOnContact => true;
}