using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// EffectManagerのオブジェクトプールで管理されるパーティクルエフェクト1個分の制御クラス。
/// 
/// 主な担当機能：
/// 1. 再生時の座標・スケール適用およびUnscaled Timeでの全パーティクル再生
/// 2. パーティクル再生完了時（OnParticleSystemStopped）のEffectManagerへの自動返却
/// =========================================================================================
/// </summary>
public class PooledEffect : MonoBehaviour
{
    private EffectType effectType;
    private EffectManager manager;
    private Vector3 baseScale;
    private ParticleSystem rootParticle;
    private ParticleSystem[] allParticles;

    // プール生成時の初期化（UnscaledTimeと終了コールバックを強制適用）
    public void Initialize(EffectType type, EffectManager effectManager)
    {
        effectType = type;
        manager = effectManager;
        baseScale = transform.localScale;

        allParticles = GetComponentsInChildren<ParticleSystem>(true);
        rootParticle = GetComponent<ParticleSystem>();

        foreach (var ps in allParticles)
        {
            var main = ps.main;
            main.useUnscaledTime = true;
            main.playOnAwake = false;
        }

        if (rootParticle != null)
        {
            var rootMain = rootParticle.main;
            rootMain.stopAction = ParticleSystemStopAction.Callback;
        }
    }

    // 指定位置・指定倍率でエフェクトを再生
    public void Play(Vector3 position, float scaleMultiplier)
    {
        transform.position = position;
        transform.localScale = baseScale * scaleMultiplier;
        gameObject.SetActive(true);

        if (allParticles != null)
        {
            foreach (var ps in allParticles)
            {
                ps.Clear(true);
                ps.Play(true);
            }
        }
    }

    // ルートパーティクルの再生終了時にプールへ自動返却
    void OnParticleSystemStopped()
    {
        gameObject.SetActive(false);
        if (manager != null)
        {
            manager.ReturnToPool(effectType, this);
        }
    }
}