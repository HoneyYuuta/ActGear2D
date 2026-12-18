using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ステージ本編からリザルト画面・中間リトライ時へデータを引き継ぐ静的データ管理クラス。
/// 
/// 主な担当機能：
/// 1. クリアタイム・被ダメージ・撃破数・スコア・ランクの保持と集計
/// 2. E缶所持数および一度拾ったユニークアイテムIDの保持（リトライ時の増殖防止）
/// 3. 中間チェックポイントの座標・通過済みIDの記録とリセット制御
/// =========================================================================================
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
    public static string CheckpointId = string.Empty;

    private static readonly HashSet<string> collectedUniqueIds = new HashSet<string>();

    // ステージ開始・最初からやり直し時にすべてリセット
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
        CheckpointId = string.Empty;
        collectedUniqueIds.Clear();
    }

    // 中間チェックポイントを登録
    public static void SetCheckpoint(Vector3 position, string checkpointId = "")
    {
        HasCheckpoint = true;
        CheckpointPosition = position;
        CheckpointId = checkpointId ?? string.Empty;
    }

    // 一度拾ったステージ配置アイテム（E缶など）を記録
    public static void MarkItemCollected(string uniqueId)
    {
        if (!string.IsNullOrEmpty(uniqueId))
        {
            collectedUniqueIds.Add(uniqueId);
        }
    }

    // 指定アイテムIDが既に取得済みか判定
    public static bool IsItemCollected(string uniqueId)
    {
        return !string.IsNullOrEmpty(uniqueId) && collectedUniqueIds.Contains(uniqueId);
    }

    // スコアとランク計算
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