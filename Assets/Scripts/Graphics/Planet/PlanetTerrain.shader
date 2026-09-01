Shader "Decel/Planet/Terrain"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Color ("Color", Color) = (0.25,0.5,0.2,1)
        _Scale ("Surface Position Scale", Float) = 1
        _DetailFrequency ("Close Surface Detail Frequency", Float) = 180
        _DetailStrength ("Close Surface Detail Strength", Range(0,1)) = 0.18
        _DetailNearDistance ("Detail Full Strength Distance", Float) = 250
        _DetailFarDistance ("Detail Fade Distance", Float) = 2500
    }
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
            #include "PlanetTerrainNoise.cginc"
            struct Patch { float4 faceLevel; float4 uvBounds; float4 centerRadius; float4 tileData; };
            StructuredBuffer<Patch> _Patches;
            sampler2D _MainTex; UNITY_DECLARE_TEX2DARRAY(_TerrainTilePool);
            float3 _CameraRelativePlanetCenter; float4x4 _PlanetObjectToWorld; float4x4 _CameraRelativeViewProjection; float _PlanetRadius; float _MaxHeight; float _Scale; float _TerrainMipCount; float4 _NoiseParams; fixed4 _Color;
            float _DetailFrequency; float _DetailStrength; float _DetailFade;
            static const float GRID_RESOLUTION = 32.0;
            struct appdata { float3 vertex : POSITION; float2 uv : TEXCOORD0; uint instance : SV_InstanceID; };
            struct v2f { float4 pos : SV_POSITION; float3 normal : TEXCOORD0; float3 worldPos : TEXCOORD1; float2 uv : TEXCOORD2; };
            float3 FaceNormal(int face, float2 uv) { return normalize(PlanetTerrainFacePoint(face, uv)); }
            float4 SampleTerrain(Patch patch, float2 uv, float3 radial, int lod, float cameraDistance)
            {
                // uv is converted into the resident quadtree tile's local
                // coordinates. Clamping makes patch edges stable while a
                // neighboring tile is still streaming.
                // tileData stores the resident tile's slot, level, and face
                // UV origin. This may be an ancestor while the requested leaf
                // is streaming, so the lookup must use the resident tile's
                // rectangle instead of the child patch rectangle.
                float residentScale = exp2(patch.tileData.y);
                float2 tileUv = saturate((uv - patch.tileData.zw) * residentScale);
                float mip = PlanetTerrainCacheMip(lod, (int)patch.tileData.y,
                    cameraDistance, _PlanetRadius, _TerrainMipCount);
                return UNITY_SAMPLE_TEX2DARRAY_LOD(_TerrainTilePool, float3(tileUv, patch.tileData.x), mip);
            }
            float Height(float normalizedHeight) { return (saturate(normalizedHeight) - 0.5) * _MaxHeight; }
            void EvaluateSurfaceVertex(Patch patch, float2 uv, int lod, bool boundary, float3 radial, float cameraDistance, out float3 local, out float3 normal)
            {
                // Evaluate the canonical height directly for geometry.  The
                // streamed tile pool is intentionally approximate (resident
                // ancestors and explicit mips), and using it here makes
                // neighboring LOD rings acquire different heights for the
                // same direction.  The shared analytic function is identical
                // to the bake path and therefore remains continuous across
                // tiles, LODs, and cube-face boundaries.
                float normalizedHeight = PlanetTerrainNormalizedHeight(radial, _NoiseParams);
                local = radial * (_PlanetRadius + Height(normalizedHeight)); normal = radial;
            }
            v2f vert(appdata v)
            {
                Patch patch = _Patches[v.instance]; int lod = (int)patch.faceLevel.y; int parentLod = max(lod - 1, 0);
                float2 uv = lerp(patch.uvBounds.xy, patch.uvBounds.zw, v.uv); bool boundary = v.uv.x == 0.0 || v.uv.x == 1.0 || v.uv.y == 0.0 || v.uv.y == 1.0;
                float3 radial = FaceNormal((int)patch.faceLevel.x, uv);
                float cameraDistance = 0.0;
                // Boundary vertices use the analytic height path and never
                // sample the tile pool, so skip the distance calculation
                // they cannot consume.
                [branch] if (!boundary) cameraDistance = length(radial * _PlanetRadius + _CameraRelativePlanetCenter);
                float3 currentLocal, currentN; EvaluateSurfaceVertex(patch, uv, lod, boundary, radial, cameraDistance, currentLocal, currentN);
                float3 local = currentLocal; float3 localN = currentN; uint edgeMask = (uint)patch.faceLevel.z;
                bool stitched = (v.uv.x == 0.0 && (edgeMask & 1u) != 0u) || (v.uv.x == 1.0 && (edgeMask & 2u) != 0u) || (v.uv.y == 0.0 && (edgeMask & 4u) != 0u) || (v.uv.y == 1.0 && (edgeMask & 8u) != 0u);
                float parentWeight = stitched ? 1.0 : (boundary ? 0.0 : 1.0 - saturate(patch.faceLevel.w));
                if (parentWeight > 0.0)
                {
                    if (stitched)
                    {
                        // A fine edge has vertices the coarse mesh does not.
                        // Project those vertices onto the parent triangle so
                        // the fine edge is exactly the same line segment as
                        // the coarse edge. Its contributing edge vertices use
                        // the analytic path, which keeps this valid across
                        // tile and cube-face boundaries as well.
                        float2 p0, p1, p2;
                        float3 barycentric;
                        uint triangleIndex;
                        PlanetTerrainParentTriangle(uv, parentLod, GRID_RESOLUTION,
                            p0, p1, p2, barycentric, triangleIndex);
                        float3 l0, l1, l2, n0, n1, n2;
                        EvaluateSurfaceVertex(patch, p0, parentLod, true, FaceNormal((int)patch.faceLevel.x, p0), cameraDistance, l0, n0);
                        EvaluateSurfaceVertex(patch, p1, parentLod, true, FaceNormal((int)patch.faceLevel.x, p1), cameraDistance, l1, n1);
                        EvaluateSurfaceVertex(patch, p2, parentLod, true, FaceNormal((int)patch.faceLevel.x, p2), cameraDistance, l2, n2);
                        local = l0 * barycentric.x + l1 * barycentric.y + l2 * barycentric.z;
                        localN = normalize(n0 * barycentric.x + n1 * barycentric.y + n2 * barycentric.z);
                    }
                    else
                    {
                        float3 parentLocal, parentN;
                        EvaluateSurfaceVertex(patch, uv, parentLod, boundary, radial, cameraDistance, parentLocal, parentN);
                        local = lerp(currentLocal, parentLocal, parentWeight);
                        localN = normalize(lerp(currentN, parentN, parentWeight));
                    }
                }
                v2f o; float3 worldPosition = _CameraRelativePlanetCenter + mul(_PlanetObjectToWorld, float4(local,1)).xyz; o.pos = mul(_CameraRelativeViewProjection,float4(worldPosition,1)); o.normal = normalize(mul((float3x3)_PlanetObjectToWorld,localN)); o.worldPos = _WorldSpaceCameraPos + worldPosition; o.uv=uv; return o;
            }
            float DetailNoise(float3 direction, float frequency, float fineFrequency)
            {
                float broad = PlanetTerrainValueNoise(direction * frequency);
                float fine = PlanetTerrainValueNoise(direction * fineFrequency);
                return broad * 0.65 + fine * 0.35;
            }
            void EvaluateFragmentDetail(float3 radial, float3 baseNormal, out float detailAmount, out float3 detailNormal)
            {
                // This fade is uniform for the draw and is calculated once on
                // the CPU. Avoid repeating the same distance/smoothstep work
                // for every terrain fragment while preserving the fade curve.
                float detailFade = _DetailFade;
                // Both values are uniform for the draw. Keep this as a real
                // branch so distant planets skip the ten noise evaluations
                // instead of paying for them with zero contribution.
                [branch] if (detailFade <= 0.001 || _DetailStrength <= 0.001)
                {
                    detailAmount = 0.0;
                    detailNormal = baseNormal;
                    return;
                }

                // The fragment already has the planet-relative radial
                // direction, so evaluate only the noise used by albedo.
                // The finite-difference normal samples were dead work because
                // detailNormal intentionally remains the stable base normal.
                float frequency = max(1.0, _DetailFrequency);
                float fineFrequency = frequency * 2.7;
                float center = DetailNoise(radial, frequency, fineFrequency);
                detailAmount = (center - 0.5) * detailFade;
                // Do not feed the raw high-frequency finite-difference noise
                // into the lighting normal.  Its gradient is measured in
                // direction space, so multiplying it by the close-detail
                // strength produces kilometre-scale bands on large planets.
                // Keep the detail contribution in albedo while retaining the
                // stable spherical lighting normal.
                detailNormal = baseNormal;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                float detailAmount;
                float3 detailNormal;
                // The reusable patch grid is intentionally coarse.  Using its
                // interpolated vertex normal makes every terrain triangle read
                // as a large flat lighting facet.  Rebuild the spherical base
                // normal per fragment from the displaced position instead;
                // terrain relief is represented by the detail normal below.
                float3 planetCenter = _WorldSpaceCameraPos + _CameraRelativePlanetCenter;
                float3 radialNormal = normalize(i.worldPos - planetCenter);
                EvaluateFragmentDetail(radialNormal, radialNormal, detailAmount, detailNormal);
                albedo *= 1.0 + detailAmount * _DetailStrength;
                return fixed4(albedo * DecelSurfaceLight(i.worldPos, detailNormal, _Scale), _Color.a);
            }
            ENDHLSL
        }
    }
}
