using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー背景用：大部分がメインギアカラー、右下にサブギアカラーが滲む
/// 対角グラデーションテクスチャをRawImageへ生成・適用するクラス。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(RawImage))]
public class DiagonalGradientBackground : MonoBehaviour
{
    [Header("背景ベース設定")]
    [SerializeField] private Color darkBaseColor = new Color(0.05f, 0.07f, 0.12f, 1f);
    [SerializeField][Range(0f, 1f)] private float colorTintStrength = 0.42f;
    [SerializeField][Range(0f, 1f)] private float backgroundAlpha = 0.88f;

    private RawImage rawImage;
    private Texture2D gradientTex;

    // 初期化とテクスチャ生成
    void Awake()
    {
        rawImage = GetComponent<RawImage>();
        gradientTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        gradientTex.wrapMode = TextureWrapMode.Clamp;
        gradientTex.filterMode = FilterMode.Bilinear;
        rawImage.texture = gradientTex;
        rawImage.color = Color.white;
    }

    // 破棄時の動的テクスチャ解放
    void OnDestroy()
    {
        if (gradientTex != null)
        {
            Destroy(gradientTex);
        }
    }

    // メインギア（大部分）とサブギア（右下）の色で背景グラデーションを更新
    public void UpdateColors(Color mainGearColor, Color subGearColor)
    {
        if (rawImage == null || gradientTex == null) return;

        Color mainTone = Color.Lerp(darkBaseColor, mainGearColor, colorTintStrength);
        Color subTone = Color.Lerp(darkBaseColor, subGearColor, colorTintStrength * 1.15f);
        mainTone.a = backgroundAlpha;
        subTone.a = backgroundAlpha;

        int w = gradientTex.width;
        int h = gradientTex.height;

        for (int y = 0; y < h; y++)
        {
            float ny = (float)y / (h - 1); // 0が下、1が上
            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / (w - 1); // 0が左、1が右
                // 右下(x=1, y=0)への距離から、右下エリアだけサブカラーへ滑らかにグラデーション
                float bottomRightWeight = Mathf.Clamp01((nx + (1f - ny)) * 0.5f);
                float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.98f, bottomRightWeight));
                gradientTex.SetPixel(x, y, Color.Lerp(mainTone, subTone, blend));
            }
        }
        gradientTex.Apply();
    }
}