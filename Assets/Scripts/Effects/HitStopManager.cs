using UnityEngine;
using System.Threading.Tasks;

/// <summary>
/// 攻撃ヒット時のヒットストップを確実に実時間で管理するクラス
/// </summary>
public static class HitStopManager
{
    private static bool isStopping = false;

    // 指定秒数だけゲーム全体の時間をピタッと止める（ポーズ中干渉防止付き）
    public static async void Play(float duration = 0.08f)
    {
        if (isStopping || PauseManager.IsPaused) return;
        isStopping = true;

        Time.timeScale = 0f;

        int milliseconds = Mathf.RoundToInt(duration * 1000f);
        await Task.Delay(milliseconds);

        PauseManager.RestoreTimeScaleSafely(1f);
        isStopping = false;
    }
}