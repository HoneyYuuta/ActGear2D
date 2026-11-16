using UnityEngine;
using System.Threading.Tasks;

/// <summary>
/// 攻撃ヒット時のヒットストップを確実に実時間で管理するクラス
/// </summary>
public static class HitStopManager
{
    private static bool isStopping = false;

    /// <summary>
    /// 指定秒数だけゲーム全体の時間をピタッと止める（実時間計測）
    /// </summary>
    public static async void Play(float duration = 0.08f)
    {
        if (isStopping) return;
        isStopping = true;

        Time.timeScale = 0f; // ゲーム時間を完全停止！

        // 実時間（ミリ秒）で確実に待機！(Time.timeScaleの影響を一切受けない)
        int milliseconds = Mathf.RoundToInt(duration * 1000f);
        await Task.Delay(milliseconds);

        Time.timeScale = 1f; // ゲーム時間を再開！
        isStopping = false;
    }
}