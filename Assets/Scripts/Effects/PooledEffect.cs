using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// EffectManagerのオブジェクトプールで管理されるパーティクルエフェクト1個分の制御クラス。
/// 
/// 主な担当機能：
/// 1. 再生時の座標・角度・スケール・色の適用およびUnscaled Timeでの全パーティクル再生
/// 2. パーティクル本来の初期カラー保持と次回再生時のカラー復元
/// 3. ルートまたは子パーティクルの再生終了検知によるEffectManagerへの自動返却
/// =========================================================================================
/// </summary>
public class PooledEffect : MonoBehaviour
{
    private EffectType effectType;
    private EffectManager manager;
    private Vector3 baseScale;
    private ParticleSystem rootParticle;
    private ParticleSystem[] allParticles;
    private ParticleSystem.MinMaxGradient[] defaultStartColors;
    private bool isPlaying = false;

    // プール生成時の初期化（UnscaledTime・スケールモード・初期色を記録）
    public void Initialize(EffectType type, EffectManager effectManager)
    {
        effectType = type;
        manager = effectManager;
        baseScale = transform.localScale;

        allParticles = GetComponentsInChildren<ParticleSystem>(true);
        rootParticle = GetComponent<ParticleSystem>();
        defaultStartColors = new ParticleSystem.MinMaxGradient[allParticles.Length];

        for (int i = 0; i < allParticles.Length; i++)
        {
            var main = allParticles[i].main;
            defaultStartColors[i] = main.startColor;
            main.useUnscaledTime = true;
            main.playOnAwake = false;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        }

        if (rootParticle != null)
        {
            var rootMain = rootParticle.main;
            rootMain.stopAction = ParticleSystemStopAction.Callback;
        }
    }

    // 指定位置・スケール・角度・色でエフェクトを再生
    public void Play(Vector3 position, float scaleMultiplier, float angle = 0f, Color? colorOverride = null)
    {
        transform.position = position;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        transform.localScale = baseScale * scaleMultiplier;

        if (allParticles != null)
        {
            for (int i = 0; i < allParticles.Length; i++)
            {
                var main = allParticles[i].main;
                main.startColor = colorOverride.HasValue ? new ParticleSystem.MinMaxGradient(colorOverride.Value) : defaultStartColors[i];
            }
        }

        gameObject.SetActive(true);
        isPlaying = true;

        if (allParticles != null)
        {
            foreach (var ps in allParticles)
            {
                ps.Clear(true);
                ps.Play(true);
            }
        }
    }

    // ルートにParticleSystemがない複合プレハブ向けの終了監視
    void Update()
    {
        if (!isPlaying || rootParticle != null) return;

        bool anyAlive = false;
        if (allParticles != null)
        {
            foreach (var ps in allParticles)
            {
                if (ps.IsAlive(true))
                {
                    anyAlive = true;
                    break;
                }
            }
        }

        if (!anyAlive)
        {
            ReturnSelf();
        }
    }

    // ルートパーティクルの再生終了時にプールへ自動返却
    void OnParticleSystemStopped()
    {
        ReturnSelf();
    }

    // エフェクトを非表示化してプールへ返却
    private void ReturnSelf()
    {
        if (!isPlaying) return;
        isPlaying = false;
        gameObject.SetActive(false);

        if (manager != null)
        {
            manager.ReturnToPool(effectType, this);
        }
    }
}