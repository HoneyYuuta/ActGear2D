using UnityEngine;

/// <summary>
/// ステージ本編からリザルト画面・リトライ時へデータを引き継ぐ静的クラス
/// </summary>
public static class GameSessionData
{
    public static float ClearTime = 0f;
    public static int DamageTaken = 0;
    public static int EnemiesDefeated = 0;
    public static int TotalScore = 0;
    public static string ClearRank = "S";

    public static int ETankCount = 0;
    public static bool HasCheckpoint = false;
    public static Vector3 CheckpointPosition = Vector3.zero;

    // ステージ開始・最初からやり直し時にリセット
    public static void ResetData()
    {
        ClearTime = 0f;
        DamageTaken = 0;
        EnemiesDefeated = 0;
        TotalScore = 0;
        ClearRank = "S";

        ETankCount = 0;
        HasCheckpoint = false;
        CheckpointPosition = Vector3.zero;
    }

    // 中間チェックポイントを登録
    public static void SetCheckpoint(Vector3 position)
    {
        HasCheckpoint = true;
        CheckpointPosition = position;
    }

    // 仮のスコアとランク計算
    public static void CalculateResult()
    {
        int timePenalty = Mathf.RoundToInt(ClearTime * 50);
        int damagePenalty = DamageTaken * 500;
        int enemyBonus = EnemiesDefeated * 1000;

        TotalScore = Mathf.Max(0, 10000 - timePenalty - damagePenalty + enemyBonus);

        if (DamageTaken == 0 && ClearTime < 40f) ClearRank = "S";
        else if (TotalScore >= 8000) ClearRank = "A";
        else if (TotalScore >= 5000) ClearRank = "B";
        else ClearRank = "C";
    }
}