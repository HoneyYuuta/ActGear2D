using UnityEngine;

[CreateAssetMenu(fileName = "NewGear", menuName = "ActGear/GearData")]
public class GearData : ScriptableObject
{
    [Header("基本情報")]
    public GearType gearType;
    public string gearName;
    public Color trailColor = Color.cyan; // このギア専用の残像色

    [Header("基本移動パラメータ")]
    public float moveSpeed = 8f;
    public float jumpForce = 14f;
    public float gravityScale = 3f;       // 重力（落下速度）

    [Header("ダッシュパラメータ")]
    public float dashSpeed = 16f;
    public float dashDuration = 0.35f;

    [Header("アーマー用：タメ演出設定")]
    public float jumpStartupDelay = 0f;   // ジャンプ前のタメ時間（アーマー用）
    public float dashStartupDelay = 0f;   // ダッシュ前のタメ時間（アーマー用）
}