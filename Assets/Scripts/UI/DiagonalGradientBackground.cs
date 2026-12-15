using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

/// <summary>
/// =========================================================================================
/// 【クラスの役割・担当】
/// ポーズメニュー背景用：半透明の黒ベース＋隙間なし正六角形ハニカム（対角グラデーション）、
/// ポーズ起動時の左上展開、およびメイン(左上)・サブ(右下)ギア変更時の白波塗り替え演出を制御するクラス。
/// =========================================================================================
/// </summary>
[RequireComponent(typeof(RawImage))]
public class DiagonalGradientBackground : MonoBehaviour
{
    [Header("シェーダー参照（空なら自動検索）")]
    [SerializeField] private Shader pentagonShader;

    [Header("背景ベース・六角形ハニカム設定")]
    [SerializeField] private Color darkBaseColor = new Color(0.02f, 0.03f, 0.06f, 0.58f);
    [SerializeField][Range(0.2f, 2.0f)] private float lineIntensity = 0.95f;
    [SerializeField][Range(4f, 20f)] private float tileDensity = 9.0f;
    [SerializeField][Range(0.35f, 0.50f)] private float hexRadius = 0.50f;
    [SerializeField][Range(0.005f, 0.08f)] private float lineThickness = 0.028f;

    [Header("トランジション設定")]
    [SerializeField] private float openTransitionDuration = 0.32f;
    [SerializeField] private float gearSwapWaveDuration = 0.32f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int MainGearColorId = Shader.PropertyToID("_MainGearColor");
    private static readonly int SubGearColorId = Shader.PropertyToID("_SubGearColor");
    private static readonly int PrevMainGearColorId = Shader.PropertyToID("_PrevMainGearColor");
    private static readonly int PrevSubGearColorId = Shader.PropertyToID("_PrevSubGearColor");
    private static readonly int LineIntensityId = Shader.PropertyToID("_LineIntensity");
    private static readonly int AspectRatioId = Shader.PropertyToID("_AspectRatio");
    private static readonly int TileDensityId = Shader.PropertyToID("_TileDensity");
    private static readonly int HexRadiusId = Shader.PropertyToID("_HexRadius");
    private static readonly int LineThicknessId = Shader.PropertyToID("_LineThickness");
    private static readonly int TransitionId = Shader.PropertyToID("_Transition");
    private static readonly int WaveModeId = Shader.PropertyToID("_WaveMode");
    private static readonly int WaveDirectionId = Shader.PropertyToID("_WaveDirection");

    private RawImage rawImage;
    private RectTransform rectTransform;
    private Material runtimeMaterial;
    private Tween transitionTween;
    private float currentTransition = 1f;

    private Color currentMainColor = Color.cyan;
    private Color currentSubColor = Color.red;
    private bool hasInitializedColors = false;

    // 初期化と専用シェーダーマテリアルの生成
    void Awake()
    {
        rawImage = GetComponent<RawImage>();
        rectTransform = GetComponent<RectTransform>();

        if (pentagonShader == null)
        {
            pentagonShader = Shader.Find("ActGear/UI/PausePentagonBackground");
        }

        if (pentagonShader != null)
        {
            runtimeMaterial = new Material(pentagonShader);
            rawImage.texture = Texture2D.whiteTexture;
            rawImage.color = Color.white;
            rawImage.material = runtimeMaterial;
            ApplyStaticParameters();
        }
    }

    // 破棄時の動的マテリアルおよびTween解放
    void OnDestroy()
    {
        transitionTween?.Kill();
        if (runtimeMaterial != null)
        {
            Destroy(runtimeMaterial);
        }
    }

    // 画面サイズやアスペクト比変化時に縦横比を即反映
    void OnRectTransformDimensionsChange()
    {
        UpdateAspectRatio();
    }

    // 波なしで即座にギアカラーを適用（初期設定・開く直前用）
    public void UpdateColors(Color mainGearColor, Color subGearColor)
    {
        currentMainColor = mainGearColor;
        currentSubColor = subGearColor;
        hasInitializedColors = true;

        if (runtimeMaterial == null) return;

        ApplyStaticParameters();
        runtimeMaterial.SetColor(PrevMainGearColorId, mainGearColor);
        runtimeMaterial.SetColor(PrevSubGearColorId, subGearColor);
        runtimeMaterial.SetColor(MainGearColorId, mainGearColor);
        runtimeMaterial.SetColor(SubGearColorId, subGearColor);
    }

    // メイン変更は左上(true)・サブ変更は右下(false)から白い六角形の波で新カラーへ塗り替え
    public void UpdateColorsWithWave(Color newMainColor, Color newSubColor, bool fromTopLeft)
    {
        if (runtimeMaterial == null) return;

        Color oldMain = hasInitializedColors ? currentMainColor : newMainColor;
        Color oldSub = hasInitializedColors ? currentSubColor : newSubColor;

        currentMainColor = newMainColor;
        currentSubColor = newSubColor;
        hasInitializedColors = true;

        ApplyStaticParameters();
        runtimeMaterial.SetColor(PrevMainGearColorId, oldMain);
        runtimeMaterial.SetColor(PrevSubGearColorId, oldSub);
        runtimeMaterial.SetColor(MainGearColorId, newMainColor);
        runtimeMaterial.SetColor(SubGearColorId, newSubColor);

        PlayWaveAnimation(waveMode: 1f, waveDir: fromTopLeft ? 1f : -1f, duration: gearSwapWaveDuration);
    }

    // ポーズを開いた瞬間に「左上から真っ白な六角形が埋まっていく」演出を再生
    public void PlayOpenTransition()
    {
        if (runtimeMaterial == null) return;

        ApplyStaticParameters();
        PlayWaveAnimation(waveMode: 0f, waveDir: 1f, duration: openTransitionDuration);
    }

    // 指定モード・方向で白六角形波アニメーションを実行
    private void PlayWaveAnimation(float waveMode, float waveDir, float duration)
    {
        transitionTween?.Kill();
        UpdateAspectRatio();

        currentTransition = 0f;
        runtimeMaterial.SetFloat(WaveModeId, waveMode);
        runtimeMaterial.SetFloat(WaveDirectionId, waveDir);
        runtimeMaterial.SetFloat(TransitionId, 0f);

        transitionTween = DOTween.To(
            () => currentTransition,
            val =>
            {
                currentTransition = val;
                if (runtimeMaterial != null) runtimeMaterial.SetFloat(TransitionId, val);
            },
            1f,
            Mathf.Max(0.05f, duration)
        ).SetEase(Ease.OutCubic).SetUpdate(true);
    }

    // マテリアルの模様パラメータ一式を反映
    private void ApplyStaticParameters()
    {
        if (runtimeMaterial == null) return;

        runtimeMaterial.SetColor(BaseColorId, darkBaseColor);
        runtimeMaterial.SetFloat(LineIntensityId, lineIntensity);
        runtimeMaterial.SetFloat(TileDensityId, tileDensity);
        runtimeMaterial.SetFloat(HexRadiusId, hexRadius);
        runtimeMaterial.SetFloat(LineThicknessId, lineThickness);
        UpdateAspectRatio();
    }

    // RawImageの現在のアスペクト比を計算して六角形が歪まないよう補正
    private void UpdateAspectRatio()
    {
        if (runtimeMaterial == null || rectTransform == null) return;

        float w = rectTransform.rect.width;
        float h = rectTransform.rect.height;
        float aspect = (h > 1f) ? (w / h) : ((float)Screen.width / Mathf.Max(1, Screen.height));
        runtimeMaterial.SetFloat(AspectRatioId, aspect);
    }
}