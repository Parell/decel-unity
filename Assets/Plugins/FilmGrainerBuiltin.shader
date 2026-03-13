Shader "Hidden/FilmGrainer/Builtin2020"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _NoiseAmount ("Noise Amount", Range(0, 2)) = 0.7
        _NoiseSaturation ("Noise Saturation", Range(0, 1)) = 0.5
        _Shadows ("Shadow Grain", Range(0, 1)) = 0.2
        _Highlights ("Highlight Grain", Range(0, 1)) = 0.2
        _GrainScale ("Grain Scale", Range(0.5, 4)) = 1
        _Seed ("Seed", Float) = 1
        _FrameIndex ("Frame Index", Float) = 0
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            float _NoiseAmount;
            float _NoiseSaturation;
            float _Shadows;
            float _Highlights;
            float _GrainScale;
            float _Seed;
            float _FrameIndex;

            inline float Hash(float2 p, float seed)
            {
                p = frac(p * 0.1031 + seed * 0.0973);
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            inline float Gaussian4(float2 p, float seed)
            {
                float u1 = Hash(p + float2(1.7, 9.2), seed + 11.0);
                float u2 = Hash(p + float2(8.3, 2.8), seed + 23.0);
                float u3 = Hash(p + float2(2.4, 7.1), seed + 37.0);
                float u4 = Hash(p + float2(6.1, 5.5), seed + 53.0);
                return (u1 + u2 + u3 + u4 - 2.0) * 1.7320508;
            }

            inline float Development(float x)
            {
                const float shadowEnd = 160.0 / 255.0;
                const float highlightStart = 200.0 / 255.0;

                if (x < shadowEnd)
                    return lerp(_Shadows, 0.5, saturate(x / shadowEnd));

                if (x < highlightStart)
                    return 0.5;

                return lerp(0.5, _Highlights, saturate((x - highlightStart) / (1.0 - highlightStart)));
            }

            inline float FilmResponse(float src, float maskValue, float picScale, float picOffs)
            {
                float gamma = src * 1.5 + 0.5;
                float gammaOffset = pow(128.0 / 255.0, 1.0 / gamma);
                float noiseGamma = pow(saturate(maskValue), 1.0 / gamma) - gammaOffset;
                float power = Development(src);

                return saturate(src * picScale + picOffs + power * _NoiseAmount * noiseGamma);
            }

            fixed4 frag(v2f_img i) : SV_Target
            {
                float3 src = tex2D(_MainTex, i.uv).rgb;

                #ifndef UNITY_COLORSPACE_GAMMA
                    src = LinearToGammaSpace(src);
                #endif

                float cropTop = _NoiseAmount * _Highlights / 12.0;
                float cropLow = _NoiseAmount * _Shadows / 20.0;
                float picScale = max(0.0, 1.0 - (cropTop + cropLow));
                float picOffs = cropLow;

                float presetSize = 1.6666;
                float presetStd = 50.0 / 255.0;

                float grainPixels = max(0.5, presetSize * _GrainScale);

                float2 pixelCoord = i.uv / _MainTex_TexelSize.xy;
                float2 grainCoord = floor(pixelCoord / grainPixels);

                float seed = _Seed + (_FrameIndex * 17.0);

                float monoNoise = Gaussian4(grainCoord, seed + 1.0) * presetStd * (1.0 - _NoiseSaturation);

                float3 channelNoise;
                channelNoise.r = monoNoise + Gaussian4(grainCoord + float2(19.0,  3.0), seed + 3.0) * presetStd * _NoiseSaturation;
                channelNoise.g = monoNoise + Gaussian4(grainCoord + float2( 7.0, 29.0), seed + 5.0) * presetStd * _NoiseSaturation;
                channelNoise.b = monoNoise + Gaussian4(grainCoord + float2(31.0, 11.0), seed + 7.0) * presetStd * _NoiseSaturation;

                float3 mask = saturate(0.5019608 + channelNoise);

                float3 outColor;
                outColor.r = FilmResponse(src.r, mask.r, picScale, picOffs);
                outColor.g = FilmResponse(src.g, mask.g, picScale, picOffs);
                outColor.b = FilmResponse(src.b, mask.b, picScale, picOffs);

                #ifndef UNITY_COLORSPACE_GAMMA
                    outColor = GammaToLinearSpace(outColor);
                #endif

                return float4(outColor, 1.0);
            }
            ENDCG
        }
    }

    Fallback Off
}