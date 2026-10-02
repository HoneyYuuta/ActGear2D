using UnityEngine;
using System;

/// <summary>
/// 残像1個のフェードアウトと再利用を担当するクラス
/// </summary>
public class GhostInstance : MonoBehaviour
{
    private SpriteRenderer sr;
    private Color initialColor;
    private float duration;
    private float timer;
    private Action<GhostInstance> onComplete;

    void Awake()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
    }

    /// <summary>
    /// 残像の初期化（その瞬間のプレイヤーの姿をコピー）
    /// </summary>
    public void Activate(Sprite sprite, Vector3 position, Quaternion rotation, Vector3 scale, Color color, Material mat, int sortingOrder, float duration, Action<GhostInstance> onComplete)
    {
        transform.position = position;
        transform.rotation = rotation;
        transform.localScale = scale;

        sr.sprite = sprite;
        sr.material = mat;
        sr.sortingLayerID = 0;
        sr.sortingOrder = sortingOrder; // プレイヤーの少し後ろに表示

        this.initialColor = color;
        this.duration = duration;
        this.onComplete = onComplete;
        this.timer = 0f;

        sr.color = color;
        gameObject.SetActive(true);
    }

    void Update()
    {
        timer += Time.deltaTime;
        float progress = timer / duration;

        // 徐々に透明にする
        float alpha = Mathf.Lerp(initialColor.a, 0f, progress);
        sr.color = new Color(initialColor.r, initialColor.g, initialColor.b, alpha);

        // 時間が来たら非表示にしてプールに返却
        if (progress >= 1f)
        {
            gameObject.SetActive(false);
            onComplete?.Invoke(this);
        }
    }
}