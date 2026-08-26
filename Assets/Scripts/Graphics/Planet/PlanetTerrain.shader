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
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "../Shadows/EclipseReceiver.cginc"
            struct Patch { float4 faceLevel; float4 uvBounds; float4 offsetScale; float4 centerRadius; };
            StructuredBuffer<Patch> _Patches;
            sampler2D _MainTex;
            float3 _CameraRelativePlanetCenter; float3 _CameraPositionOnPlanet; float3 _PlanetWorldPosition; float4x4 _PlanetObjectToWorld;
            float _PlanetRadius; float _MaxHeight; float _Scale; float4 _NoiseParams; fixed4 _Color;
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
                float total = 0.0;
                float weight = 0.0;
                float frequency = 1.0;
                float gain = saturate(_NoiseParams.z);
                float lacunarity = max(1.5, _NoiseParams.y);
                [unroll] for (int octave = 0; octave < 5; octave++)
                {
                    float octaveFade = octave < 2 ? 1.0 : detailFade;
                    total += ValueNoise(p * frequency) * amplitude * octaveFade;
                    weight += amplitude * octaveFade;
                    frequency *= lacunarity;
                    amplitude *= gain;
                }
                return total / max(weight, 0.001);
            }
            v2f vert(appdata v)
            {
                Patch patch = _Patches[v.instance];
                float2 uv = lerp(patch.uvBounds.xy, patch.uvBounds.zw, v.vertex.xy);
                float3 n = normalize(FacePoint((int)patch.faceLevel.x, uv));
                float viewDistance = length(n * _PlanetRadius + _CameraRelativePlanetCenter);
                float detailFade = saturate(_PlanetRadius / max(viewDistance, _PlanetRadius));
                float h = (TerrainNoise(n, detailFade) - 0.5) * _MaxHeight * _NoiseParams.w;
                float3 local = n * (_PlanetRadius + h);
                // Edge morphing keeps neighboring LOD rings coincident. The coarser grid is the reference.
                // Do not morph the outer edge of a cube face: each face has a different UV
                // tangent there, and quantizing both sides independently creates a visible
                // crease even though their boundary positions are identical.
                float level = patch.faceLevel.y; float2 edge = min(v.vertex.xy, 1 - v.vertex.xy);
                float2 faceUvEdge = min(uv, 1 - uv);
                float atFaceBoundary = 1.0 - step(0.00001, min(faceUvEdge.x, faceUvEdge.y));
                float morph = saturate((0.08 - min(edge.x, edge.y)) / 0.08)
                    * saturate(level / 2) * (1.0 - atFaceBoundary);
                float2 coarseUv = floor(uv * exp2(level - 1) * 32 + 0.5) / (exp2(level - 1) * 32);
                local = lerp(local, normalize(FacePoint((int)patch.faceLevel.x, coarseUv)) * (_PlanetRadius + h), morph);
                v2f o;
                float3 worldPosition = mul(_PlanetObjectToWorld, float4(local, 1)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(worldPosition, 1));
                o.normal = normalize(mul((float3x3)_PlanetObjectToWorld, n));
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
