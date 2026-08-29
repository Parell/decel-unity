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
            struct Patch { float4 faceLevel; float4 uvBounds; float4 centerRadius; };
            StructuredBuffer<Patch> _Patches;
            sampler2D _MainTex;
            UNITY_DECLARE_TEX2DARRAY(_TerrainHeightmap);
            float3 _CameraRelativePlanetCenter; float4x4 _PlanetObjectToWorld;
            float _PlanetRadius; float _MaxHeight; float _Scale; float _DetailMaxHeight;
            float4 _NoiseParams; float4 _DetailNoiseParams; float4 _SkirtSettings; float4 _TerrainCacheSettings; fixed4 _Color;
            // Must match PlanetRenderer.GridResolution - 1 so the reusable grid
            // and shader agree on patch vertex spacing.
            static const float GRID_RESOLUTION = 8.0;
            struct appdata { float3 vertex : POSITION; uint instance : SV_InstanceID; };
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 worldPos : TEXCOORD1; float2 uv : TEXCOORD2; };
            float3 FacePoint(int face, float2 uv)
            { float2 p = uv * 2 - 1; if(face==0)return float3(1,p.y,-p.x); if(face==1)return float3(-1,p.y,p.x); if(face==2)return float3(p.x,1,-p.y); if(face==3)return float3(p.x,-1,p.y); if(face==4)return float3(p.x,p.y,1); return float3(-p.x,p.y,-1); }
            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float ValueNoise(float3 p)
            {
                float3 cell = floor(p); float3 f = frac(p); f = f * f * (3.0 - 2.0 * f);
                float n000=Hash(cell), n100=Hash(cell+float3(1,0,0)), n010=Hash(cell+float3(0,1,0)), n110=Hash(cell+float3(1,1,0));
                float n001=Hash(cell+float3(0,0,1)), n101=Hash(cell+float3(1,0,1)), n011=Hash(cell+float3(0,1,1)), n111=Hash(cell+float3(1,1,1));
                return lerp(lerp(lerp(n000,n100,f.x),lerp(n010,n110,f.x),f.y),lerp(lerp(n001,n101,f.x),lerp(n011,n111,f.x),f.y),f.z);
            }
            float TerrainNoise(float3 normal, float detailFade)
            {
                float3 p = normal * _NoiseParams.x; float amplitude=0.5; float gain=saturate(_NoiseParams.z);
                float lacunarity=max(1.5,_NoiseParams.y); float total=ValueNoise(p)*amplitude; float weight=amplitude;
                float frequency=lacunarity; amplitude*=gain; total+=ValueNoise(p*frequency)*amplitude; weight+=amplitude;
                frequency*=lacunarity; amplitude*=gain;
                [branch] if(detailFade > 0.001) { [unroll] for(int octave=0; octave<3; octave++) { total+=ValueNoise(p*frequency)*amplitude*detailFade; weight+=amplitude*detailFade; frequency*=lacunarity; amplitude*=gain; } }
                return total / max(weight,0.001);
            }
            float CachedTerrainNoise(float3 normal, int face, float2 uv, int lod, float distanceToCamera)
            {
                float lodMip = max(0.0, 5.0 - lod);
                float distanceMip = max(0.0, log2(max(distanceToCamera / max(_PlanetRadius, 0.001), 1.0)));
                float mip = min(_TerrainCacheSettings.y, lodMip + distanceMip);
                return UNITY_SAMPLE_TEX2DARRAY_LOD(_TerrainHeightmap, float3(uv, face), mip).r;
            }
            float DetailNoise(float3 normal)
            {
                float frequency = max(0.0001, _DetailNoiseParams.x);
                float lacunarity = max(1.5, _DetailNoiseParams.y);
                float gain = saturate(_DetailNoiseParams.z);
                int octaves = clamp((int)_DetailNoiseParams.w, 1, 8);
                float amplitude = 1.0;
                float total = 0.0;
                float weight = 0.0;
                [unroll]
                for (int octave = 0; octave < 8; octave++)
                {
                    float enabled = octave < octaves ? 1.0 : 0.0;
                    total += ValueNoise(normal * frequency) * amplitude * enabled;
                    weight += amplitude * enabled;
                    frequency *= lacunarity;
                    amplitude *= gain;
                }
                return total / max(weight, 0.0001) - 0.5;
            }
            v2f vert(appdata v)
            {
                Patch patch = _Patches[v.instance];
                bool skirt = v.vertex.z > 0.5;
                bool skirtBottom = v.vertex.z > 4.5;
                int lod = (int)patch.faceLevel.y;
                float2 uv = lerp(patch.uvBounds.xy, patch.uvBounds.zw, v.vertex.xy);
                float3 currentN = normalize(FacePoint((int)patch.faceLevel.x, uv));
                float distanceToCamera = length(currentN * _PlanetRadius + _CameraRelativePlanetCenter);
                float detailFade = saturate(_PlanetRadius / max(distanceToCamera, _PlanetRadius));
                float cacheMip = min(_TerrainCacheSettings.y,
                    max(0.0, 5.0 - lod) + max(0.0,
                        log2(max(distanceToCamera / max(_PlanetRadius, 0.001), 1.0))));
                float terrainValue = _TerrainCacheSettings.z > 0.5
                    ? CachedTerrainNoise(currentN, (int)patch.faceLevel.x, uv, lod, distanceToCamera)
                    : TerrainNoise(currentN, detailFade);
                float currentH = (terrainValue - 0.5) * _MaxHeight * _NoiseParams.w;
                // Once a patch samples more mesh intervals than the selected
                // heightmap mip has texels, add procedural detail to fill the
                // undersampled spatial frequencies. The one-mip ramp avoids a
                // hard transition at the cache's resolution limit.
                float cacheTexelLog2 = log2(max(_TerrainCacheSettings.x, 1.0));
                float meshDensityLog2 = lod + cacheMip + log2(GRID_RESOLUTION);
                float oversampleFade = smoothstep(0.0, 1.0,
                    meshDensityLog2 - cacheTexelLog2);
                float detailHeight = DetailNoise(currentN) * _DetailMaxHeight * oversampleFade;
                currentH += detailHeight;
                // The top and bottom skirt vertices use the same computed edge
                // position. Only the bottom is then extruded, so the skirt top
                // is an exact copy of the terrain edge before depth is applied.
                float3 skirtTopLocal = currentN * (_PlanetRadius + currentH);
                float lodDepthScale = pow(2.0, -lod * _SkirtSettings.w);
                float skirtDepth = _SkirtSettings.z * lodDepthScale;
                float3 currentLocal = skirtTopLocal - (skirt && skirtBottom ? currentN * skirtDepth : 0.0);
                if (skirt && lod >= (int)_SkirtSettings.x)
                    currentLocal = float3(0.0, 0.0, 0.0);
                v2f o;
                float3 worldPosition = mul(_PlanetObjectToWorld, float4(currentLocal, 1)).xyz;
                o.pos = mul(UNITY_MATRIX_VP, float4(worldPosition, 1));
                // Both skirt vertices deliberately inherit the terrain edge
                // normal; this avoids a visible lighting seam along the lip.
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
