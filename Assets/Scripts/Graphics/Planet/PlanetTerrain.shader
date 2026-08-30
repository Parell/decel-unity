Shader "Decel/Planet/Terrain"
{
    Properties { _MainTex ("Albedo", 2D) = "white" {} _Color ("Color", Color) = (0.25,0.5,0.2,1) _Scale ("Surface Position Scale", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "../Shadows/EclipseReceiver.cginc"
            #include "PlanetTerrainCoordinates.cginc"
            struct Patch { float4 faceLevel; float4 uvBounds; float4 centerRadius; };
            StructuredBuffer<Patch> _Patches;
            sampler2D _MainTex; UNITY_DECLARE_TEX2DARRAY(_TerrainHeightmap);
            float3 _CameraRelativePlanetCenter; float4x4 _PlanetObjectToWorld; float _PlanetRadius; float _MaxHeight; float _Scale; float _TerrainMipCount; fixed4 _Color;
            static const float GRID_RESOLUTION = 8.0;
            struct appdata { float3 vertex : POSITION; float2 uv : TEXCOORD0; uint instance : SV_InstanceID; };
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 worldPos : TEXCOORD1; float2 uv : TEXCOORD2; };
            float3 FaceNormal(int face, float2 uv) { return normalize(PlanetTerrainFacePoint(face, uv)); }
            float4 SampleTerrain(int face, float2 uv, float3 radial, int lod)
            {
                int cacheFace = 0; float2 cacheUv = 0.0;
                PlanetTerrainCacheCoordinates(face, uv, cacheFace, cacheUv);
                float mip = PlanetTerrainCacheMip(lod, length(radial * _PlanetRadius + _CameraRelativePlanetCenter), _PlanetRadius, _TerrainMipCount);
                return UNITY_SAMPLE_TEX2DARRAY_LOD(_TerrainHeightmap, float3(cacheUv, cacheFace), mip);
            }
            float Height(float4 sample) { return (saturate(sample.r) - 0.5) * _MaxHeight; }
            void EvaluateSurfaceVertex(Patch patch, float2 uv, int lod, out float3 local, out float3 normal)
            {
                float3 radial = FaceNormal((int)patch.faceLevel.x, uv); float4 sample = SampleTerrain((int)patch.faceLevel.x, uv, radial, lod);
                local = radial * (_PlanetRadius + Height(sample)); normal = radial;
            }
            v2f vert(appdata v)
            {
                Patch patch = _Patches[v.instance]; int lod = (int)patch.faceLevel.y; int parentLod = max(lod - 1, 0);
                float2 uv = lerp(patch.uvBounds.xy, patch.uvBounds.zw, v.uv); float3 currentLocal, currentN; EvaluateSurfaceVertex(patch, uv, lod, currentLocal, currentN);
                float3 local = currentLocal; float3 localN = currentN; bool boundary = v.uv.x == 0.0 || v.uv.x == 1.0 || v.uv.y == 0.0 || v.uv.y == 1.0; uint edgeMask = (uint)patch.faceLevel.z;
                bool stitched = (v.uv.x == 0.0 && (edgeMask & 1u) != 0u) || (v.uv.x == 1.0 && (edgeMask & 2u) != 0u) || (v.uv.y == 0.0 && (edgeMask & 4u) != 0u) || (v.uv.y == 1.0 && (edgeMask & 8u) != 0u);
                float parentWeight = stitched ? 1.0 : (boundary ? 0.0 : 1.0 - saturate(patch.faceLevel.w));
                if (parentWeight > 0.0)
                {
                    float2 p0, p1, p2;
                    float3 bary;
                    uint triangleIndex;
                    PlanetTerrainParentTriangle(uv, parentLod, GRID_RESOLUTION,
                        p0, p1, p2, bary, triangleIndex);
                    float3 l0,l1,l2,n0,n1,n2; EvaluateSurfaceVertex(patch,p0,parentLod,l0,n0); EvaluateSurfaceVertex(patch,p1,parentLod,l1,n1); EvaluateSurfaceVertex(patch,p2,parentLod,l2,n2);
                    local = lerp(currentLocal, l0*bary.x+l1*bary.y+l2*bary.z, parentWeight); localN = normalize(lerp(currentN, n0*bary.x+n1*bary.y+n2*bary.z, parentWeight));
                }
                v2f o; float3 worldPosition = mul(_PlanetObjectToWorld, float4(local,1)).xyz; o.pos = mul(UNITY_MATRIX_VP,float4(worldPosition,1)); o.normal = normalize(mul((float3x3)_PlanetObjectToWorld,localN)); o.worldPos=worldPosition; o.uv=uv; return o;
            }
            fixed4 frag(v2f i) : SV_Target { fixed3 albedo=tex2D(_MainTex,i.uv).rgb*_Color.rgb; return fixed4(albedo*DecelSurfaceLight(i.worldPos,i.normal,_Scale),_Color.a); }
            ENDHLSL
        }
    }
}
