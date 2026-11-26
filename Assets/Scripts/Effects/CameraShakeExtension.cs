using UnityEngine;
using Unity.Cinemachine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// Cinemachine 3.xのパイプライン最終段階（Finalize）でカメラ位置へ振動オフセットを加算する拡張クラス。
/// 
/// 主な担当機能：
/// 1. シーン内のCinemachineCameraへの自動アタッチ（EnsureAttached）
/// 2. 継続振動（ビーム照射中等）および時間減衰型の単発衝撃振動の制御
/// 3. CinemachineConfiner2Dに打ち消されないFinalizeステージでの確実な画面揺れ出力
/// =========================================================================================
/// </summary>
public class CameraShakeExtension : CinemachineExtension
{
    private static CameraShakeExtension instance;

    private float continuousAmplitude = 0f;
    private float burstAmplitude = 0f;
    private float burstDuration = 0f;
    private float burstTimer = 0f;
    private float sampleTimer = 0f;
    private Vector2 currentOffset = Vector2.zero;

    private const float ShakeSampleInterval = 0.025f;

    // シーン内のCinemachineCameraを取得して本拡張を自動アタッチし返す
    public static CameraShakeExtension EnsureAttached()
    {
        if (instance != null) return instance;

        var cam = FindAnyObjectByType<CinemachineCamera>();
        if (cam == null) return null;

        instance = cam.GetComponent<CameraShakeExtension>();
        if (instance == null)
        {
            instance = cam.gameObject.AddComponent<CameraShakeExtension>();
        }
        return instance;
    }

    // 破棄時に静的参照をクリア
    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (instance == this)
        {
            instance = null;
        }
    }

    // 単発の減衰振動を開始
    public void PlayBurst(float amplitude, float duration)
    {
        burstAmplitude = Mathf.Max(burstAmplitude, amplitude);
        burstDuration = Mathf.Max(0.01f, duration);
        burstTimer = burstDuration;
    }

    // 照射中などの継続振動を設定（0で停止）
    public void SetContinuous(float amplitude)
    {
        continuousAmplitude = Mathf.Max(0f, amplitude);
        if (continuousAmplitude <= 0f && burstTimer <= 0f)
        {
            currentOffset = Vector2.zero;
        }
    }

    // すべての振動を即時停止
    public void StopAll()
    {
        continuousAmplitude = 0f;
        burstAmplitude = 0f;
        burstTimer = 0f;
        currentOffset = Vector2.zero;
    }

    // 毎フレームのランダム振動ベクトル更新
    void Update()
    {
        float activeAmplitude = continuousAmplitude;

        if (burstTimer > 0f)
        {
            burstTimer -= Time.deltaTime;
            float decay = Mathf.Clamp01(burstTimer / burstDuration);
            activeAmplitude = Mathf.Max(activeAmplitude, burstAmplitude * decay);
            if (burstTimer <= 0f) burstAmplitude = 0f;
        }

        if (activeAmplitude <= 0.001f)
        {
            currentOffset = Vector2.zero;
            return;
        }

        sampleTimer -= Time.deltaTime;
        if (sampleTimer <= 0f)
        {
            sampleTimer = ShakeSampleInterval;
            currentOffset = Random.insideUnitCircle * activeAmplitude;
        }
    }

    // Cinemachineパイプラインの最終ステージ(Finalize)後に画面振動オフセットを適用
    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam,
        CinemachineCore.Stage stage,
        ref CameraState state,
        float deltaTime)
    {
        if (enabled && stage == CinemachineCore.Stage.Finalize && currentOffset.sqrMagnitude > 0f)
        {
            state.PositionCorrection += (Vector3)currentOffset;
        }
    }
}