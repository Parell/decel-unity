Shader "Decel/Planet/Terrain"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (0.25,0.5,0.2,1)
        _Scale ("Surface Position Scale", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            // The reusable grid is wound for the exterior of every cube face.
            // Back-face culling prevents the GPU from transforming and shading
            // the far side of the planet (and back-facing skirt triangles).
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "../Shadows/EclipseReceiver.cginc"
            struct Patch { float4 faceLevel; float4 uvBounds; float4 previousUvBounds; float4 centerRadius; };
            StructuredBuffer<Patch> _Patches;
            sampler2D _MainTex;
            float3 _CameraRelativePlanetCenter; float3 _CameraPositionOnPlanet; float3 _PlanetWorldPosition; float4x4 _PlanetObjectToWorld;
            float _PlanetRadius; float _MaxHeight; float _Scale; float _LodTime; float _LodTransitionInvDuration; float4 _NoiseParams; fixed4 _Color;
            // Must match PlanetRenderer.GridResolution - 1. This keeps the
            // transition snap aligned with the reusable grid's quad spacing.
            static const float GRID_RESOLUTION = 8.0;
            // Extend well below the largest possible height discontinuity between
            // neighboring patches so cracks remain hidden during LOD transitions.
            static const float SKIRT_DEPTH = 0.03;
            struct appdata { float3 vertex : POSITION; uint instance : SV_InstanceID; };
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 worldPos : TEXCOORD1; float2 uv : TEXCOORD2; };
            float3 FacePoint(int face, float2 uv)
            { float2 p = uv * 2 - 1; if(face==0)return float3(1,p.y,-p.x); if(face==1)return float3(-1,p.y,p.x); if(face==2)return float3(p.x,1,-p.y); if(face==3)return float3(p.x,-1,p.y); if(face==4)return float3(p.x,p.y,1); return float3(-p.x,p.y,-1); }
            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }
            float ValueNoise(float3 p)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = Hash(cell + float3(0,0,0));
                float n100 = Hash(cell + float3(1,0,0));
                float n010 = Hash(cell + float3(0,1,0));
                float n110 = Hash(cell + float3(1,1,0));
                float n001 = Hash(cell + float3(0,0,1));
                float n101 = Hash(cell + float3(1,0,1));
                float n011 = Hash(cell + float3(0,1,1));
                float n111 = Hash(cell + float3(1,1,1));
                float x00 = lerp(n000, n100, f.x);
                float x10 = lerp(n010, n110, f.x);
                float x01 = lerp(n001, n101, f.x);
                float x11 = lerp(n011, n111, f.x);
                return lerp(lerp(x00, x10, f.y), lerp(x01, x11, f.y), f.z);
            }
            float TerrainNoise(float3 normal, float detailFade)
            {
                float3 p = normal * _NoiseParams.x;
                float amplitude = 0.5;
                float gain = saturate(_NoiseParams.z);
                float lacunarity = max(1.5, _NoiseParams.y);

                // The base shape is always needed. The remaining three octaves
                // are fully faded out on distant terrain, so do not evaluate
                // their eight-corner value-noise samples in that case.
                float total = ValueNoise(p) * amplitude;
                float weight = amplitude;
                float frequency = lacunarity;
                amplitude *= gain;
                total += ValueNoise(p * frequency) * amplitude;
                weight += amplitude;
                frequency *= lacunarity;
                amplitude *= gain;

                [branch] if (detailFade > 0.001)
                {
                    [unroll] for (int octave = 0; octave < 3; octave++)
                    {
                        total += ValueNoise(p * frequency) * amplitude * detailFade;
                        weight += amplitude * detailFade;
                        frequency *= lacunarity;
                        amplitude *= gain;
                    }
                }
                return total / max(weight, 0.001);
            }
            v2f vert(appdata v)
            {
                Patch patch = _Patches[v.instance];
                bool skirt = v.vertex.z > 0.5;
                bool skirtBottom = v.vertex.z > 4.5;
                float2 uv = lerp(patch.uvBounds.xy, patch.uvBounds.zw, v.vertex.xy);
                float3 currentN = normalize(FacePoint((int)patch.faceLevel.x, uv));
                float currentDistance = length(currentN * _PlanetRadius + _CameraRelativePlanetCenter);
                float currentFade = saturate(_PlanetRadius / max(currentDistance, _PlanetRadius));
                float currentH = (TerrainNoise(currentN, currentFade) - 0.5) * _MaxHeight * _NoiseParams.w;
                float skirtDepth = _PlanetRadius * SKIRT_DEPTH;
                float3 currentLocal = currentN * (_PlanetRadius + currentH - (skirt && skirtBottom ? skirtDepth : 0.0));
                float3 local = currentLocal;
                float transition = saturate((_LodTime - patch.faceLevel.w) * _LodTransitionInvDuration);
                // Settled patches are overwhelmingly common. Avoid a second
                // direction transform, distance and five noise octaves for them.
                [branch] if (transition < 1.0)
                {
                    float previousGrid = exp2(patch.faceLevel.z) * GRID_RESOLUTION;
                    float2 previousUv = floor(uv * previousGrid + 0.5) / previousGrid;
                    float3 previousN = normalize(FacePoint((int)patch.faceLevel.x, previousUv));
                    float previousDistance = length(previousN * _PlanetRadius + _CameraRelativePlanetCenter);
                    float previousFade = saturate(_PlanetRadius / max(previousDistance, _PlanetRadius));
                    float previousH = (TerrainNoise(previousN, previousFade) - 0.5) * _MaxHeight * _NoiseParams.w;
                    float3 previousLocal = previousN *
                        (_PlanetRadius + previousH - (skirt && skirtBottom ? skirtDepth : 0.0));
                    local = lerp(previousLocal, currentLocal, transition);
                }
                v2f o;
                float3 worldPosition = mul(_PlanetObjectToWorld, float4(local, 1)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(worldPosition, 1));
                o.normal = normalize(mul((float3x3)_PlanetObjectToWorld, currentN));
                o.worldPos = worldPosition;
                o.uv = uv;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                float surfaceLight = DecelSurfaceLight(i.worldPos, i.normal, _Scale);
                return fixed4(albedo * surfaceLight, _Color.a);
            }
            ENDHLSL
        }
    }
}
