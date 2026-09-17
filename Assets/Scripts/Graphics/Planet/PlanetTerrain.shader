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
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "../Shadows/EclipseReceiver.cginc"
            #include "PlanetTerrainCoordinates.cginc"

            struct Patch
            {
                float4 faceLevel, uvBounds, centerRadius, cullingData;
                float4 interiorCurrent, interiorPrevious;
                float4 edgeLeft, edgeRight, edgeBottom, edgeTop;
            };
            StructuredBuffer<Patch> _Patches;
            Texture2DArray<float4> _TerrainSurfacePool;
            SamplerState sampler_TerrainSurfacePool;
            Texture2DArray<float> _TerrainGeometryPool;
            sampler2D _MainTex;
            float3 _CameraRelativePlanetCenter;
            float4x4 _PlanetObjectToWorld, _CameraRelativeViewProjection;
            float _PlanetRadius, _MaxHeight, _Scale, _TerrainInteriorResolution;
            fixed4 _Color;
            static const float GRID_RESOLUTION = 32.0;

            struct appdata
            {
                float3 vertex : POSITION;
                float2 uv : TEXCOORD0;
                uint instance : SV_InstanceID;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float2 faceUv : TEXCOORD1;
                nointerpolation uint face : TEXCOORD2;
                nointerpolation float4 currentTile : TEXCOORD3;
                nointerpolation float4 previousTile : TEXCOORD4;
                nointerpolation float blend : TEXCOORD5;
            };

            float Height(float normalizedHeight)
            {
                return (saturate(normalizedHeight) - 0.5) * _MaxHeight;
            }

            float2 ResidentUv(float4 descriptor, float2 faceUv)
            {
                return saturate((faceUv - descriptor.zw) * exp2(descriptor.y));
            }

            float4 SampleSurface(float4 descriptor, float2 faceUv)
            {
                float2 tileUv = ResidentUv(descriptor, faceUv);
                float padded = _TerrainInteriorResolution + 2.0;
                float2 sampleUv = (1.5 + tileUv * (_TerrainInteriorResolution - 1.0)) / padded;
                return _TerrainSurfacePool.SampleLevel(sampler_TerrainSurfacePool,
                    float3(sampleUv, descriptor.x), 0.0);
            }

            float SampleGeometry(float4 descriptor, float2 faceUv)
            {
                float2 grid = ResidentUv(descriptor, faceUv) * GRID_RESOLUTION;
                int2 lo = (int2)floor(grid);
                int2 hi = min(lo + 1, (int2)GRID_RESOLUTION);
                float2 t = grid - lo;
                int slice = (int)descriptor.x;
                float h00 = _TerrainGeometryPool.Load(int4(lo, slice, 0));
                float h10 = _TerrainGeometryPool.Load(int4(hi.x, lo.y, slice, 0));
                float h01 = _TerrainGeometryPool.Load(int4(lo.x, hi.y, slice, 0));
                float h11 = _TerrainGeometryPool.Load(int4(hi, slice, 0));
                return lerp(lerp(h00, h10, t.x), lerp(h01, h11, t.x), t.y);
            }

            float3 SurfacePosition(uint face, float2 faceUv, float4 descriptor)
            {
                float3 radial = normalize(PlanetTerrainFacePoint((int)face, faceUv));
                return radial * (_PlanetRadius + Height(SampleGeometry(descriptor, faceUv)));
            }

            float4 EdgeDescriptor(Patch patch, float2 vertexUv)
            {
                if (vertexUv.x == 0.0) return patch.edgeLeft;
                if (vertexUv.x == 1.0) return patch.edgeRight;
                if (vertexUv.y == 0.0) return patch.edgeBottom;
                return patch.edgeTop;
            }

            v2f vert(appdata v)
            {
                Patch patch = _Patches[v.instance];
                uint face = (uint)patch.faceLevel.x;
                float2 faceUv = lerp(patch.uvBounds.xy, patch.uvBounds.zw, v.uv);
                uint edgeMask = (uint)patch.faceLevel.z;
                bool boundary = v.uv.x == 0.0 || v.uv.x == 1.0 ||
                    v.uv.y == 0.0 || v.uv.y == 1.0;
                bool stitched = (v.uv.x == 0.0 && (edgeMask & 1u) != 0u) ||
                    (v.uv.x == 1.0 && (edgeMask & 2u) != 0u) ||
                    (v.uv.y == 0.0 && (edgeMask & 4u) != 0u) ||
                    (v.uv.y == 1.0 && (edgeMask & 8u) != 0u);
                float3 currentLocal;
                if (stitched)
                {
                    float2 p0, p1, p2;
                    float3 barycentric;
                    uint triangleIndex;
                    PlanetTerrainParentTriangle(faceUv,
                        max((int)patch.faceLevel.y - 1, 0), GRID_RESOLUTION,
                        p0, p1, p2, barycentric, triangleIndex);
                    float4 edge = EdgeDescriptor(patch, v.uv);
                    currentLocal = SurfacePosition(face, p0, edge) * barycentric.x +
                        SurfacePosition(face, p1, edge) * barycentric.y +
                        SurfacePosition(face, p2, edge) * barycentric.z;
                }
                else currentLocal = SurfacePosition(face, faceUv,
                    boundary ? EdgeDescriptor(patch, v.uv) : patch.interiorCurrent);

                float3 previousLocal = SurfacePosition(face, faceUv, patch.interiorPrevious);
                // Shared edges remain on their compatible descriptor while an
                // interior residency transition is in flight.
                float3 local = boundary ? currentLocal : lerp(previousLocal, currentLocal,
                    saturate(patch.cullingData.x));
                float3 cameraRelative = _CameraRelativePlanetCenter +
                    mul(_PlanetObjectToWorld, float4(local, 1)).xyz;
                v2f o;
                o.pos = mul(_CameraRelativeViewProjection, float4(cameraRelative, 1));
                o.worldPos = _WorldSpaceCameraPos + cameraRelative;
                o.faceUv = faceUv;
                o.face = face;
                o.currentTile = patch.interiorCurrent;
                o.previousTile = patch.interiorPrevious;
                o.blend = patch.cullingData.x;
                return o;
            }

            void FaceTangents(uint face, out float3 du, out float3 dv)
            {
                if (face == 0) { du=float3(0,0,-2); dv=float3(0,2,0); return; }
                if (face == 1) { du=float3(0,0,2); dv=float3(0,2,0); return; }
                if (face == 2) { du=float3(2,0,0); dv=float3(0,0,-2); return; }
                if (face == 3) { du=float3(2,0,0); dv=float3(0,0,2); return; }
                if (face == 4) { du=float3(2,0,0); dv=float3(0,2,0); return; }
                du=float3(-2,0,0); dv=float3(0,2,0);
            }

            float3 SurfaceNormal(uint face, float2 uv, float4 sample)
            {
                float3 cubePoint = PlanetTerrainFacePoint((int)face, uv);
                float pointLength = length(cubePoint);
                float3 radial = cubePoint / pointLength;
                float3 pointDu, pointDv;
                FaceTangents(face, pointDu, pointDv);
                float3 radialDu = (pointDu - radial * dot(radial, pointDu)) / pointLength;
                float3 radialDv = (pointDv - radial * dot(radial, pointDv)) / pointLength;
                float radius = _PlanetRadius + Height(sample.x);
                float3 surfaceDu = radius * radialDu + radial * (_MaxHeight * sample.y);
                float3 surfaceDv = radius * radialDv + radial * (_MaxHeight * sample.z);
                float3 normal = normalize(cross(surfaceDv, surfaceDu));
                return dot(normal, radial) < 0.0 ? -normal : normal;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float4 current = SampleSurface(i.currentTile, i.faceUv);
                float4 previous = SampleSurface(i.previousTile, i.faceUv);
                float4 surface = lerp(previous, current, saturate(i.blend));
                float3 localNormal = SurfaceNormal(i.face, i.faceUv, surface);
                float3 worldNormal = normalize(mul((float3x3)_PlanetObjectToWorld, localNormal));
                fixed3 albedo = tex2D(_MainTex, i.faceUv).rgb * _Color.rgb;
                return fixed4(albedo * DecelSurfaceLightNormalized(i.worldPos,
                    worldNormal, _Scale), _Color.a);
            }
            ENDHLSL
        }
    }
}
