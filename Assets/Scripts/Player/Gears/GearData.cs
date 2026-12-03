using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ギア（バランス・ファイター・アーマー）ごとの移動・ジャンプ・壁蹴り・タメ性能を定義するデータクラス。
/// =========================================================================================
/// </summary>
[CreateAssetMenu(fileName = "NewGear", menuName = "ActGear/GearData")]
public class GearData : ScriptableObject
{
    [Header("基本情報")]
    public GearType gearType;
    public string gearName;
    public Color trailColor = Color.cyan;

    [Header("基本移動パラメータ")]
    public float moveSpeed = 8f;
    public float jumpForce = 14f;
    public float gravityScale = 3f;
    [Tooltip("壁蹴り時の上方向ジャンプ力倍率（1.0が標準）")]
    public float wallKickUpMultiplier = 1.0f;

    [Header("ダッシュパラメータ")]
    public float dashSpeed = 16f;
    public float dashDuration = 0.35f;

    [Header("アーマー用：タメ演出設定")]
    public float jumpStartupDelay = 0f;
    public float dashStartupDelay = 0f;
}