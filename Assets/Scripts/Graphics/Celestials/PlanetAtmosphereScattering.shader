Shader "Decel/PlanetAtmosphereScattering"
{
    Properties
    {
        _SunIntensity ("Sun Intensity", Float) = 20
        _Exposure ("Exposure", Float) = 1
        _AlphaMultiplier ("Alpha Multiplier", Float) = 2
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Front

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 worldPos : TEXCOORD0;
            };

            float3 _PlanetCenter;
            float _PlanetRadius;
            float _AtmosphereRadius;
            float3 _RayleighScattering;
            float3 _MieScattering;
            float3 _AbsorptionExtinction;
            float _MieG;
            float _RayleighScaleHeight;
            float _MieScaleHeight;
            int _PrimarySteps;
            int _LightSteps;
            float _SunIntensity;
            float _Exposure;
            float _AlphaMultiplier;
            float3 _SunDirection;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float2 RaySphereIntersect(float3 rayOrigin, float3 rayDir, float radius)
            {
                float b = dot(rayOrigin, rayDir);
                float c = dot(rayOrigin, rayOrigin) - (radius * radius);
                float h = (b * b) - c;
                if (h < 0.0)
                {
                    return float2(1.0, -1.0);
                }

                h = sqrt(h);
                return float2(-b - h, -b + h);
            }

            float ComputeDensity(float height, float scaleHeight)
            {
                return exp(-max(0.0, height) / max(scaleHeight, 1e-3));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 rayOrigin = _WorldSpaceCameraPos - _PlanetCenter;
                float3 rayDir = normalize(i.worldPos - _WorldSpaceCameraPos);

                float2 atmosphereHit = RaySphereIntersect(rayOrigin, rayDir, _AtmosphereRadius);
                if (atmosphereHit.x > atmosphereHit.y)
                {
                    discard;
                }

                float2 planetHit = RaySphereIntersect(rayOrigin, rayDir, _PlanetRadius);
                float tMin = max(atmosphereHit.x, 0.0);
                float tMax = atmosphereHit.y;
                if (planetHit.x > 0.0)
                {
                    tMax = min(tMax, planetHit.x);
                }

                if (tMin >= tMax)
                {
                    discard;
                }

                float segmentLength = (tMax - tMin) / max(1, _PrimarySteps);
                float opticalDepthR = 0.0;
                float opticalDepthM = 0.0;
                float3 scatterR = 0.0;
                float3 scatterM = 0.0;
                float3 sunDir = normalize(_SunDirection);

                [loop]
                for (int step = 0; step < _PrimarySteps; step++)
                {
                    float t = tMin + (step + 0.5) * segmentLength;
                    float3 samplePosition = rayOrigin + (rayDir * t);
                    float height = length(samplePosition) - _PlanetRadius;
                    float localDensityR = ComputeDensity(height, _RayleighScaleHeight);
                    float localDensityM = ComputeDensity(height, _MieScaleHeight);

                    opticalDepthR += localDensityR * segmentLength;
                    opticalDepthM += localDensityM * segmentLength;

                    float2 lightHit = RaySphereIntersect(samplePosition, sunDir, _AtmosphereRadius);
                    float lightMax = lightHit.y;
                    float2 lightPlanetHit = RaySphereIntersect(samplePosition, sunDir, _PlanetRadius);
                    if (lightPlanetHit.x > 0.0)
                    {
                        continue;
                    }

                    float lightStepLength = lightMax / max(1, _LightSteps);
                    float lightDepthR = 0.0;
                    float lightDepthM = 0.0;

                    [loop]
                    for (int lightStep = 0; lightStep < _LightSteps; lightStep++)
                    {
                        float lt = (lightStep + 0.5) * lightStepLength;
                        float3 lightSamplePosition = samplePosition + (sunDir * lt);
                        float lightHeight = length(lightSamplePosition) - _PlanetRadius;
                        lightDepthR += ComputeDensity(lightHeight, _RayleighScaleHeight) * lightStepLength;
                        lightDepthM += ComputeDensity(lightHeight, _MieScaleHeight) * lightStepLength;
                    }

                    float3 extinction =
                        _RayleighScattering * (opticalDepthR + lightDepthR) +
                        _MieScattering * (opticalDepthM + lightDepthM) +
                        _AbsorptionExtinction * (opticalDepthR + lightDepthR);
                    float3 attenuation = exp(-extinction);

                    scatterR += localDensityR * attenuation * segmentLength;
                    scatterM += localDensityM * attenuation * segmentLength;
                }

                float mu = dot(rayDir, sunDir);
                float mu2 = mu * mu;
                float g2 = _MieG * _MieG;
                float rayleighPhase = (3.0 / (16.0 * UNITY_PI)) * (1.0 + mu2);
                float miePhase = (3.0 / (8.0 * UNITY_PI)) * ((1.0 - g2) * (1.0 + mu2)) / ((2.0 + g2) * pow(abs(1.0 + g2 - 2.0 * _MieG * mu), 1.5));

                float3 color = _SunIntensity * ((_RayleighScattering * rayleighPhase * scatterR) + (_MieScattering * miePhase * scatterM));
                color = 1.0 - exp(-color * _Exposure);

                float alpha = saturate(length(color) * _AlphaMultiplier);
                return float4(color, alpha);
            }
            ENDCG
        }
    }
}
