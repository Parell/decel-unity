Shader "Decel/Celestials/Atmosphere"
{
    Properties
    {
        _PlanetCenter ("Planet Center", Vector) = (0,0,0,0)
        _GroundRadius ("Ground Radius (m)", Float) = 6371000
        _AtmosphereHeight ("Atmosphere Height (m)", Float) = 100000
        _SunDirection ("Sun Direction", Vector) = (0,1,0,0)
        _SunRadiance ("Sun Radiance", Color) = (20,20,20,1)
        _RayleighScattering ("Rayleigh Scattering", Vector) = (0.0000058,0.0000135,0.0000331,0)
        _MieScattering ("Mie Scattering", Vector) = (0.000003996,0.000003996,0.000003996,0)
        _MieAbsorption ("Mie Absorption", Vector) = (0.0000044,0.0000044,0.0000044,0)
        _OzoneAbsorption ("Ozone Absorption", Vector) = (0.00000065,0.000001881,0.000000085,0)
        _RayleighScaleHeight ("Rayleigh Scale Height", Float) = 8000
        _MieScaleHeight ("Mie Scale Height", Float) = 1200
        _OzoneCenter ("Ozone Layer Center", Float) = 25000
        _OzoneHalfWidth ("Ozone Layer Half Width", Float) = 15000
        _MieAnisotropy ("Mie Anisotropy", Range(-0.999,0.999)) = 0.8
        _ViewSamples ("View Samples", Range(4,64)) = 32
        _LightSamples ("Light Samples", Range(2,16)) = 8
        _Exposure ("Exposure", Float) = 1
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Front
        ZWrite Off
        Blend One One

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float3 _PlanetCenter;
            float _GroundRadius, _AtmosphereHeight;
            float3 _SunDirection, _SunRadiance;
            float3 _RayleighScattering, _MieScattering, _MieAbsorption, _OzoneAbsorption;
            float _RayleighScaleHeight, _MieScaleHeight, _OzoneCenter, _OzoneHalfWidth;
            float _MieAnisotropy, _ViewSamples, _LightSamples, _Exposure;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 position : SV_POSITION; float3 worldPosition : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.worldPosition = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.position = UnityObjectToClipPos(v.vertex);
                return o;
            }

            bool RaySphere(float3 origin, float3 direction, float radius, out float nearHit, out float farHit)
            {
                float b = dot(origin, direction);
                float c = dot(origin, origin) - radius * radius;
                float discriminant = b * b - c;
                if (discriminant < 0.0) { nearHit = 0.0; farHit = 0.0; return false; }
                float root = sqrt(discriminant);
                nearHit = -b - root;
                farHit = -b + root;
                return true;
            }

            float RayleighDensity(float altitude)
            {
                return altitude >= 0.0 && altitude <= _AtmosphereHeight
                    ? exp(-altitude / max(_RayleighScaleHeight, 0.01)) : 0.0;
            }

            float MieDensity(float altitude)
            {
                return altitude >= 0.0 && altitude <= _AtmosphereHeight
                    ? exp(-altitude / max(_MieScaleHeight, 0.01)) : 0.0;
            }

            float OzoneDensity(float altitude)
            {
                if (altitude < 0.0 || altitude > _AtmosphereHeight) return 0.0;
                return saturate(1.0 - abs(altitude - _OzoneCenter) / max(_OzoneHalfWidth, 0.01));
            }

            float3 Extinction(float3 position)
            {
                float altitude = length(position - _PlanetCenter) - _GroundRadius;
                float rayleigh = RayleighDensity(altitude);
                float mie = MieDensity(altitude);
                return _RayleighScattering * rayleigh
                    + (_MieScattering + _MieAbsorption) * mie
                    + _OzoneAbsorption * OzoneDensity(altitude);
            }

            float3 Scattering(float3 position)
            {
                float altitude = length(position - _PlanetCenter) - _GroundRadius;
                return _RayleighScattering * RayleighDensity(altitude)
                    + _MieScattering * MieDensity(altitude);
            }

            float3 Transmittance(float3 origin, float3 direction, float distance, int samples)
            {
                float3 opticalDepth = 0.0;
                float stepLength = distance / max(samples, 1);
                [loop]
                for (int i = 0; i < 16; i++)
                {
                    if (i >= samples) break;
                    float t = (i + 0.5) * stepLength;
                    opticalDepth += Extinction(origin + direction * t) * stepLength;
                }
                return exp(-opticalDepth);
            }

            float3 TransmittanceToSpace(float3 position, float3 direction)
            {
                float3 local = position - _PlanetCenter;
                float topRadius = _GroundRadius + _AtmosphereHeight;
                float topNear, topFar;
                if (!RaySphere(local, direction, topRadius, topNear, topFar) || topFar <= 0.0) return 1.0;
                float groundNear, groundFar;
                if (RaySphere(local, direction, _GroundRadius, groundNear, groundFar)
                    && groundNear > 0.001 && groundNear < topFar) return 0.0;
                return Transmittance(position, direction, topFar, (int)clamp(_LightSamples, 2.0, 16.0));
            }

            float PhaseRayleigh(float cosTheta)
            {
                return 3.0 / (16.0 * UNITY_PI) * (1.0 + cosTheta * cosTheta);
            }

            float PhaseMie(float cosTheta)
            {
                float g = clamp(_MieAnisotropy, -0.999, 0.999);
                float denominator = pow(max(1.0 + g * g - 2.0 * g * cosTheta, 1e-4), 1.5);
                return 3.0 / (8.0 * UNITY_PI) * ((1.0 - g * g) * (1.0 + cosTheta * cosTheta))
                    / ((2.0 + g * g) * denominator);
            }

            fixed4 frag(v2f input) : SV_Target
            {
                float3 rayOrigin = _WorldSpaceCameraPos;
                float3 rayDirection = normalize(input.worldPosition - rayOrigin);
                float3 localOrigin = rayOrigin - _PlanetCenter;
                float topRadius = _GroundRadius + _AtmosphereHeight;
                float nearHit, farHit;
                if (!RaySphere(localOrigin, rayDirection, topRadius, nearHit, farHit) || farHit <= 0.0) discard;

                float start = max(nearHit, 0.0);
                float end = farHit;
                float groundNear, groundFar;
                if (RaySphere(localOrigin, rayDirection, _GroundRadius, groundNear, groundFar))
                {
                    if (groundNear > start) end = min(end, groundNear);
                    if (groundNear <= start && groundFar > start) discard;
                }
                if (end <= start) discard;

                int viewSamples = (int)clamp(_ViewSamples, 4.0, 64.0);
                int lightSamples = (int)clamp(_LightSamples, 2.0, 16.0);
                float stepLength = (end - start) / viewSamples;
                float3 sunDirection = normalize(_SunDirection);
                float cosTheta = dot(-rayDirection, sunDirection);
                float rayleighPhase = PhaseRayleigh(cosTheta);
                float miePhase = PhaseMie(cosTheta);
                float3 radiance = 0.0;

                [loop]
                for (int i = 0; i < 64; i++)
                {
                    if (i >= viewSamples) break;
                    float t = start + (i + 0.5) * stepLength;
                    float3 samplePosition = rayOrigin + rayDirection * t;
                    float3 viewTransmittance = Transmittance(rayOrigin, rayDirection, t, lightSamples);
                    float3 lightTransmittance = TransmittanceToSpace(samplePosition, sunDirection);
                    float altitude = length(samplePosition - _PlanetCenter) - _GroundRadius;
                    float3 source = _RayleighScattering * RayleighDensity(altitude) * rayleighPhase
                        + _MieScattering * MieDensity(altitude) * miePhase;
                    radiance += viewTransmittance * lightTransmittance * source * stepLength;
                }
                return fixed4(radiance * _SunRadiance * max(_Exposure, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
}
