using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// 光弾（バスター・気功弾等）の「途切れないスプライト残像」の再生とプール管理を行うクラス。
/// 
/// 主な担当機能：
/// 1. 残像1個分のフェードアウト＆縮小アニメーション制御
/// 2. 前フレーム位置〜現在位置を距離補間し、高速移動中でも隙間のない連続残像を生成
/// 3. 軽量な静的オブジェクトプールによるインスタンス再利用とシーン切替時の安全管理
/// =========================================================================================
/// </summary>
public class BulletGhost : MonoBehaviour
{
    private static readonly Queue<BulletGhost> pool = new Queue<BulletGhost>();
    private static Transform poolContainer;

    private SpriteRenderer sr;
    private Vector3 startScale;
    private float endScaleRatio;
    private Color initialColor;
    private float duration;
    private float timer;

    // プールから残像を取得（破棄済み参照を除外しつつ不足時は自動生成）
    private static BulletGhost GetFromPool()
    {
        while (pool.Count > 0)
        {
            BulletGhost ghost = pool.Dequeue();
            if (ghost != null) return ghost;
        }

        if (poolContainer == null)
        {
            GameObject containerObj = new GameObject("BulletGhostPool");
            poolContainer = containerObj.transform;
        }

        GameObject obj = new GameObject("BulletGhost");
        obj.transform.SetParent(poolContainer);
        return obj.AddComponent<BulletGhost>();
    }

    // 2点間を一定距離ごとに補間し、途切れない連続残像を発生させる
    public static void EmitInterpolatedTrail(
        Vector3 fromPos,
        Vector3 toPos,
        Quaternion rotation,
        Vector3 scale,
        Sprite sprite,
        Color baseColor,
        Material mat,
        int sortingLayerID,
        int sortingOrder,
        float duration,
        float stepDistance,
        float startAlpha,
        float endScaleRatio)
    {
        if (sprite == null || duration <= 0f) return;

        float distance = Vector3.Distance(fromPos, toPos);
        if (distance < 0.001f) return;

        int steps = Mathf.Clamp(Mathf.CeilToInt(distance / Mathf.Max(0.02f, stepDistance)), 1, 18);
        Color ghostColor = new Color(baseColor.r, baseColor.g, baseColor.b, startAlpha);

        for (int i = 1; i <= steps; i++)
        {
            float t = (float)i / steps;
            Vector3 spawnPos = Vector3.Lerp(fromPos, toPos, t);
            // 後ろ側の粒ほど少し時間を進めておき、同一フレーム生成でも滑らかなグラデーションにする
            float ageOffset = (1f - t) * Time.deltaTime;

            BulletGhost ghost = GetFromPool();
            ghost.Activate(spawnPos, rotation, scale, sprite, ghostColor, mat, sortingLayerID, sortingOrder, duration, endScaleRatio, ageOffset);
        }
    }

    // 任意の座標・角度・スケールで残像を1個発生させる（ビームソードの軌跡用）
    public static void SpawnSingle(
        Vector3 position,
        Quaternion rotation,
        Vector3 scale,
        Sprite sprite,
        Color baseColor,
        Material mat,
        int sortingLayerID,
        int sortingOrder,
        float duration,
        float startAlpha,
        float endScaleRatio)
    {
        if (sprite == null || duration <= 0f) return;

        Color ghostColor = new Color(baseColor.r, baseColor.g, baseColor.b, startAlpha);
        BulletGhost ghost = GetFromPool();
        ghost.Activate(position, rotation, scale, sprite, ghostColor, mat, sortingLayerID, sortingOrder, duration, endScaleRatio, 0f);
    }

    // SpriteRenderer初期化
    void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
    }

    // 残像パラメータを適用して再生開始
    private void Activate(
        Vector3 position,
        Quaternion rotation,
        Vector3 scale,
        Sprite sprite,
        Color color,
        Material mat,
        int sortingLayerID,
        int sortingOrder,
        float lifeDuration,
        float targetEndScaleRatio,
        float initialAgeOffset)
    {
        transform.position = position;
        transform.rotation = rotation;
        transform.localScale = scale;

        sr.sprite = sprite;
        sr.material = mat;
        sr.sortingLayerID = sortingLayerID;
        sr.sortingOrder = sortingOrder;
        sr.color = color;

        startScale = scale;
        endScaleRatio = targetEndScaleRatio;
        initialColor = color;
        duration = lifeDuration;
        timer = initialAgeOffset;

        gameObject.SetActive(true);
    }

    // 毎フレーム徐々に縮小・透明化し、完了時にプールへ返却
    void Update()
    {
        timer += Time.deltaTime;
        float progress = Mathf.Clamp01(timer / duration);

        transform.localScale = Vector3.Lerp(startScale, startScale * endScaleRatio, progress);

        float alpha = Mathf.Lerp(initialColor.a, 0f, progress);
        sr.color = new Color(initialColor.r, initialColor.g, initialColor.b, alpha);

        if (progress >= 1f)
        {
            gameObject.SetActive(false);
            pool.Enqueue(this);
        }
    }
}