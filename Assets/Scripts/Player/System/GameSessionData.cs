using UnityEngine;

/// <summary>
/// ステージ本編からリザルト画面へデータを引き継ぐ静的クラス
/// </summary>
public static class GameSessionData
{
    public static float ClearTime = 0f;
    public static int DamageTaken = 0;
    public static int EnemiesDefeated = 0;
    public static int TotalScore = 0;
    public static string ClearRank = "S";

    /// <summary>
    /// ステージ開始時にリセット
    /// </summary>
    public static void ResetData()
    {
        ClearTime = 0f;
        DamageTaken = 0;
        EnemiesDefeated = 0;
        TotalScore = 0;
        ClearRank = "S";
    }

    /// <summary>
    /// 仮のスコアとランク計算（後でじっくり練り込めます！）
    /// </summary>
    public static void CalculateResult()
    {
        // 仮計算：基本点10000点から、タイムと被ダメで減点
        int timePenalty = Mathf.RoundToInt(ClearTime * 50);
        int damagePenalty = DamageTaken * 500;
        int enemyBonus = EnemiesDefeated * 1000;

        TotalScore = Mathf.Max(0, 10000 - timePenalty - damagePenalty + enemyBonus);

        // 仮のランク判定
        if (DamageTaken == 0 && ClearTime < 40f) ClearRank = "S";
        else if (TotalScore >= 8000) ClearRank = "A";
        else if (TotalScore >= 5000) ClearRank = "B";
        else ClearRank = "C";
    }
}