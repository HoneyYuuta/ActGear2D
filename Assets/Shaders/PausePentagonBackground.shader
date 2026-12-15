Shader "ActGear/UI/PausePentagonBackground"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _BaseColor ("Dark Base Color", Color) = (0.02, 0.03, 0.06, 0.58)
        _MainGearColor ("Main Gear Color", Color) = (0.15, 0.75, 1.0, 1.0)
        _SubGearColor ("Sub Gear Color", Color) = (1.0, 0.28, 0.2, 1.0)
        _PrevMainGearColor ("Prev Main Gear Color", Color) = (0.15, 0.75, 1.0, 1.0)
        _PrevSubGearColor ("Prev Sub Gear Color", Color) = (1.0, 0.28, 0.2, 1.0)
        _LineIntensity ("Line Intensity", Range(0.0, 2.0)) = 0.95

        _AspectRatio ("Aspect Ratio", Float) = 1.7777
        _TileDensity ("Tile Density", Float) = 9.0
        _HexRadius ("Hexagon Radius", Range(0.35, 0.50)) = 0.50
        _LineThickness ("Line Thickness", Range(0.005, 0.1)) = 0.028
        _Transition ("Transition Progress", Range(0.0, 1.0)) = 1.0
        _WaveMode ("Wave Mode (0:Open, 1:GearSwap)", Float) = 0.0
        _WaveDirection ("Wave Direction (1:TopLeft, -1:BottomRight)", Float) = 1.0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _BaseColor;
            fixed4 _MainGearColor;
            fixed4 _SubGearColor;
            fixed4 _PrevMainGearColor;
            fixed4 _PrevSubGearColor;
            float _LineIntensity;
            float _AspectRatio;
            float _TileDensity;
            float _HexRadius;
            float _LineThickness;
            float _Transition;
            float _WaveMode;
            float _WaveDirection;
            float4 _ClipRect;

            // 負の値でも正しく繰り返す剰余演算
            float2 RepeatGrid(float2 p, float2 s)
            {
                return p - s * floor(p / s);
            }

            // 正六角形（左右が垂直辺・上下が頂点）の正確な距離関数
            float SdHexagon(float2 p, float r)
            {
                p = abs(p.yx);
                const float3 k = float3(-0.866025404, 0.5, 0.577350269);
                p -= 2.0 * min(dot(k.xy, p), 0.0) * k.xy;
                p -= float2(clamp(p.x, -k.z * r, k.z * r), r);
                return length(p) * sign(p.y);
            }

            // 頂点シェーダー
            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.worldPosition = IN.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            // フラグメントシェーダー：隙間なし正六角形ハニカム・半透明黒・両方向波塗り替え描画
            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float2 pos = float2((uv.x - 0.5) * _AspectRatio, uv.y - 0.5) * _TileDensity;

                // ハニカム格子で正六角形を画面端まで隙間なく敷き詰める
                float2 s = float2(1.0, 1.7320508);
                float2 a = RepeatGrid(pos, s) - s * 0.5;
                float2 b = RepeatGrid(pos - s * 0.5, s) - s * 0.5;
                float2 gv = (dot(a, a) < dot(b, b)) ? a : b;

                // この六角形セル中心の画面UV座標を逆算し、1個単位の波進行度を算出
                float2 cellCenterPos = pos - gv;
                float2 cellCenterUV = float2(
                    (cellCenterPos.x / (_TileDensity * max(_AspectRatio, 0.01))) + 0.5,
                    (cellCenterPos.y / _TileDensity) + 0.5
                );

                float cellDiag = (cellCenterUV.x + (1.0 - cellCenterUV.y)) * 0.5;
                float directionalPos = (_WaveDirection >= 0.0) ? cellDiag : (1.0 - cellDiag);
                float waveFront = lerp(-0.28, 1.42, _Transition);
                float localPhase = saturate((waveFront - directionalPos) / 0.34);

                float d = SdHexagon(gv, _HexRadius);
                float aa = max(fwidth(d), 0.003);

                // 白フラッシュ時は線幅手前まで塗りつぶし、境界線は隣同士が共有される1本線として描画
                float fillMask = 1.0 - smoothstep(-aa, aa, d + _LineThickness * 0.35);
                float outlineDist = abs(d) - (_LineThickness * 0.5);
                float lineMask = 1.0 - smoothstep(-aa, aa, outlineDist);

                // メインギア（大部分）からサブギア（右下）への対角グラデーション
                float pixelDiag = saturate((uv.x + (1.0 - uv.y)) * 0.5);
                float gearBlend = smoothstep(0.45, 0.98, pixelDiag);
                float3 newLineColor = lerp(_MainGearColor.rgb, _SubGearColor.rgb, gearBlend) * _LineIntensity;
                float3 oldLineColor = lerp(_PrevMainGearColor.rgb, _PrevSubGearColor.rgb, gearBlend) * _LineIntensity;

                fixed4 col;
                if (_WaveMode < 0.5)
                {
                    // ポーズ起動時：透明から白い六角形が埋まり、半透明黒＋ギア色ラインへ抜ける
                    float3 settledRgb = lerp(_BaseColor.rgb, newLineColor, lineMask);
                    float settledAlpha = lerp(_BaseColor.a, max(_BaseColor.a, 0.92), lineMask);

                    float whiteFlash = (localPhase > 0.001 && _Transition < 0.999)
                        ? (1.0 - smoothstep(0.32, 0.95, localPhase)) * fillMask
                        : 0.0;
                    float bgAppear = (_Transition >= 0.999) ? 1.0 : smoothstep(0.28, 0.72, localPhase);

                    float3 finalRgb = lerp(settledRgb, float3(1.0, 1.0, 1.0), whiteFlash);
                    float finalAlpha = max(settledAlpha * bgAppear, whiteFlash);
                    col = fixed4(finalRgb, finalAlpha) * IN.color;
                }
                else
                {
                    // ギア変更時：前の色の上を白い六角形の波が通り過ぎて新ギア色へ塗り替える
                    float colorSwitch = (_Transition >= 0.999) ? 1.0 : smoothstep(0.25, 0.65, localPhase);
                    float3 activeLineColor = lerp(oldLineColor, newLineColor, colorSwitch);

                    float3 settledRgb = lerp(_BaseColor.rgb, activeLineColor, lineMask);
                    float settledAlpha = lerp(_BaseColor.a, max(_BaseColor.a, 0.92), lineMask);

                    float whiteFlash = (localPhase > 0.001 && _Transition < 0.999)
                        ? (1.0 - smoothstep(0.35, 0.95, localPhase)) * smoothstep(0.0, 0.25, localPhase) * fillMask
                        : 0.0;

                    float3 finalRgb = lerp(settledRgb, float3(1.0, 1.0, 1.0), whiteFlash);
                    float finalAlpha = max(settledAlpha, whiteFlash);
                    col = fixed4(finalRgb, finalAlpha) * IN.color;
                }

                col.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                return col;
            }
            ENDCG
        }
    }
}