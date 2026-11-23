using UnityEngine;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 敵キャラクターに装備した「銃（子オブジェクト）」の照準回転・突き出し・発砲反動・収納を統括するクラス。
/// 
/// 主な担当機能：
/// 1. 親オブジェクトの左右反転を前提に、ローカル前方（0°）基準で上下方向へターゲットを追従
/// 2. 発射前の銃の突き出しモーション（DOLocalMoveX）
/// 3. 発砲時の反動と引きモーション（単発用／連射用）
/// 4. 索敵範囲外への離脱時、銃を引っ込めつつ角度を真横（0°）へ滑らかに戻す収納制御
/// =========================================================================================
/// </summary>
public class EnemyGunController : MonoBehaviour
{
    [Header("銃パーツ参照")]
    [Tooltip("回転の軸になるオブジェクト（GunPivot）")]
    [SerializeField] private Transform gunPivot;
    [Tooltip("銃の画像が付いた突き出し対象（GunVisual）")]
    [SerializeField] private Transform gunVisual;
    [Tooltip("弾を生成する銃口位置（FirePoint）")]
    [SerializeField] private Transform firePoint;

    [Header("DOTweenモーション設定")]
    [Tooltip("構え時に前へ突き出す距離")]
    [SerializeField] private float thrustDistance = 0.35f;
    [Tooltip("突き出しにかかる時間（秒）")]
    [SerializeField] private float thrustDuration = 0.14f;
    [Tooltip("発砲時の反動で後ろに下がる距離")]
    [SerializeField] private float recoilDistance = 0.14f;
    [Tooltip("収納・引戻しにかかる時間（秒）")]
    [SerializeField] private float retractDuration = 0.18f;
    [Tooltip("銃口の追従回転スピード（度/秒）")]
    [SerializeField] private float aimRotateSpeed = 540f;

    private Vector3 defaultVisualLocalPos;
    private bool isThrustOut = false;

    public Transform FirePoint => firePoint != null ? firePoint : (gunVisual != null ? gunVisual : transform);
    public Transform PivotTransform => gunPivot != null ? gunPivot : transform;

    // 初期の銃の位置を記録
    void Awake()
    {
        if (gunPivot == null) gunPivot = transform;
        if (gunVisual != null)
        {
            defaultVisualLocalPos = gunVisual.localPosition;
        }
    }

    // 破棄時にTweenを安全に停止
    void OnDestroy()
    {
        if (gunVisual != null) gunVisual.DOKill();
    }

    // 索敵範囲内：親の向きを基準にターゲット方向へ銃口を回転追従させる
    public void TrackTarget(Vector2 worldDirection)
    {
        if (worldDirection.sqrMagnitude < 0.0001f) return;

        Transform pivot = PivotTransform;
        float targetLocalAngle = Mathf.Atan2(worldDirection.y, Mathf.Abs(worldDirection.x)) * Mathf.Rad2Deg;
        float currentAngle = pivot.localEulerAngles.z;
        float nextAngle = Mathf.MoveTowardsAngle(currentAngle, targetLocalAngle, aimRotateSpeed * Time.deltaTime);

        pivot.localRotation = Quaternion.Euler(0f, 0f, nextAngle);
    }

    // 発射前モーション：銃を前方へ突き出す
    public void ThrustOut()
    {
        if (isThrustOut || gunVisual == null) return;

        isThrustOut = true;
        gunVisual.DOKill();
        gunVisual.DOLocalMoveX(defaultVisualLocalPos.x + thrustDistance, thrustDuration).SetEase(Ease.OutBack);
    }

    // 単発発砲時：反動で後ろに引いてから待機位置へ戻す（角度は維持）
    public void PlayShootRecoilAndRetract()
    {
        isThrustOut = false;
        if (gunVisual == null) return;

        gunVisual.DOKill();
        float recoilX = defaultVisualLocalPos.x + thrustDistance - recoilDistance;
        Sequence seq = DOTween.Sequence();
        seq.Append(gunVisual.DOLocalMoveX(recoilX, 0.05f).SetEase(Ease.OutQuad))
           .Append(gunVisual.DOLocalMoveX(defaultVisualLocalPos.x, retractDuration).SetEase(Ease.OutQuad));
    }

    // 連射時（ShieldEnemy等）：突き出した状態を保ったまま小反動を入れる
    public void PlayBurstRecoil()
    {
        if (gunVisual == null) return;

        gunVisual.DOKill();
        float extendedX = defaultVisualLocalPos.x + thrustDistance;
        Sequence seq = DOTween.Sequence();
        seq.Append(gunVisual.DOLocalMoveX(extendedX - recoilDistance, 0.04f).SetEase(Ease.OutQuad))
           .Append(gunVisual.DOLocalMoveX(extendedX, 0.08f).SetEase(Ease.OutQuad));
    }

    // 索敵範囲外・待機時：銃を元の位置へ引きつつ、角度も真横（0°）へ戻す
    public void RetractToIdle()
    {
        if (isThrustOut && gunVisual != null)
        {
            isThrustOut = false;
            gunVisual.DOKill();
            gunVisual.DOLocalMoveX(defaultVisualLocalPos.x, retractDuration).SetEase(Ease.OutQuad);
        }

        Transform pivot = PivotTransform;
        float currentAngle = pivot.localEulerAngles.z;
        if (Mathf.Abs(Mathf.DeltaAngle(currentAngle, 0f)) > 0.1f)
        {
            float nextAngle = Mathf.MoveTowardsAngle(currentAngle, 0f, aimRotateSpeed * Time.deltaTime);
            pivot.localRotation = Quaternion.Euler(0f, 0f, nextAngle);
        }
    }

    // 現在の銃口がワールド空間で向いている正規化方向ベクトルを返す
    public Vector2 GetFireDirection()
    {
        Transform pivot = PivotTransform;
        Vector3 worldRight = pivot.TransformVector(Vector3.right);
        return ((Vector2)worldRight).normalized;
    }
}