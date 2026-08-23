Shader "Decel/CubeSphereGpuTerrain"
{
    Properties
    {
        _Color ("Color", Color) = (0.25, 0.45, 0.2, 1)
        _Scale ("Eclipse Position Scale", Float) = 1
        _Radius ("Radius", Float) = 1
        _NoiseFrequency ("Noise Frequency", Float) = 0.005
        _NoiseAmplitude ("Noise Amplitude", Float) = 0.05
        _NoiseSeed ("Noise Seed", Float) = 1337
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../Shadows/EclipseReceiver.cginc"

            struct Patch
            {
                float3 a; float3 b; float3 c; float depth;
                float3 parentA; float3 parentB; float3 parentC;
                float2 parentUvA; float2 parentUvB; float2 parentUvC;
                float morphStart; float morphFrom; float morphTo;
            };
            StructuredBuffer<Patch> _Patches;
            StructuredBuffer<uint> _VisiblePatchIndices;
            fixed4 _Color;
            float _Scale;
            float _Radius, _NoiseFrequency, _NoiseAmplitude, _NoiseSeed;
            float _PatchResolution, _MorphDuration;
            float _UseVisiblePatchIndices;
            float4x4 _PlanetLocalToWorld;

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + float3(0.1, 0.2, 0.3));
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x),
                    lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                    lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x),
                    lerp(Hash(i + float3(0,1,1)), Hash(i + 1), f.x), f.y), f.z) * 2.0 - 1.0;
            }

            // Analytic gradient of the smooth trilinear noise used for displacement.
            float NoiseWithGradient(float3 p, out float3 gradient)
            {
                float3 cell = floor(p), raw = frac(p);
                float3 df = 6.0 * raw * (1.0 - raw);
                float3 f = raw * raw * (3.0 - 2.0 * raw);
                float c000 = Hash(cell), c100 = Hash(cell + float3(1, 0, 0));
                float c010 = Hash(cell + float3(0, 1, 0)), c110 = Hash(cell + float3(1, 1, 0));
                float c001 = Hash(cell + float3(0, 0, 1)), c101 = Hash(cell + float3(1, 0, 1));
                float c011 = Hash(cell + float3(0, 1, 1)), c111 = Hash(cell + 1.0);

                float x00 = lerp(c000, c100, f.x), x10 = lerp(c010, c110, f.x);
                float x01 = lerp(c001, c101, f.x), x11 = lerp(c011, c111, f.x);
                float y0 = lerp(x00, x10, f.y), y1 = lerp(x01, x11, f.y);
                float3 dx00 = float3((c100 - c000) * df.x, 0, 0);
                float3 dx10 = float3((c110 - c010) * df.x, 0, 0);
                float3 dx01 = float3((c101 - c001) * df.x, 0, 0);
                float3 dx11 = float3((c111 - c011) * df.x, 0, 0);
                float3 dy0 = lerp(dx00, dx10, f.y) + float3(0, (x10 - x00) * df.y, 0);
                float3 dy1 = lerp(dx01, dx11, f.y) + float3(0, (x11 - x01) * df.y, 0);
                gradient = lerp(dy0, dy1, f.z) + float3(0, 0, (y1 - y0) * df.z);
                gradient *= 2.0;
                return lerp(y0, y1, f.z) * 2.0 - 1.0;
            }

            float3 TerrainPosition(float3 direction)
            {
                float displacement = Noise(direction * _NoiseFrequency + _NoiseSeed) * _NoiseAmplitude;
                return direction * _Radius * (1.0 + displacement);
            }

            float3 TerrainNormal(float3 direction)
            {
                float3 noiseGradient;
                float noise = NoiseWithGradient(direction * _NoiseFrequency + _NoiseSeed, noiseGradient);
                float displacement = noise * _NoiseAmplitude;
                float3 displacementGradient = noiseGradient * (_NoiseAmplitude * _NoiseFrequency);
                float3 tangentGradient = displacementGradient - direction * dot(displacementGradient, direction);
                return normalize(direction * (1.0 + displacement) - tangentGradient);
            }

            float3 PatchDirection(float3 a, float3 b, float3 c, float2 uv)
            {
                return normalize(a * (1.0 - uv.x - uv.y) + b * uv.x + c * uv.y);
            }

            float3 PatchTerrainPosition(float3 a, float3 b, float3 c, float2 uv)
            {
                return TerrainPosition(PatchDirection(a, b, c, uv));
            }

            float3 PatchTerrainNormal(float3 a, float3 b, float3 c, float2 uv)
            {
                return TerrainNormal(PatchDirection(a, b, c, uv));
            }

            // Reconstruct the exact piecewise-linear surface rendered by the parent patch.
            // New child vertices begin on this surface, so no skirt or overlapping geometry is needed.
            void ParentSurface(Patch patch, float2 uv, out float3 position, out float3 normal)
            {
                float resolution = max(2.0, _PatchResolution);
                float2 scaled = max(0.0, uv * resolution);
                float2 cell = min(floor(scaled), resolution - 1.0);
                float2 f = scaled - cell;
                float2 uv0;
                float2 uv1;
                float2 uv2;
                float3 weights;

                if (f.x + f.y <= 1.0)
                {
                    uv0 = cell / resolution;
                    uv1 = (cell + float2(1.0, 0.0)) / resolution;
                    uv2 = (cell + float2(0.0, 1.0)) / resolution;
                    weights = float3(1.0 - f.x - f.y, f.x, f.y);
                }
                else
                {
                    uv0 = (cell + float2(1.0, 0.0)) / resolution;
                    uv1 = (cell + float2(1.0, 1.0)) / resolution;
                    uv2 = (cell + float2(0.0, 1.0)) / resolution;
                    weights = float3(1.0 - f.y, f.x + f.y - 1.0, 1.0 - f.x);
                }

                float3 p0 = PatchTerrainPosition(patch.parentA, patch.parentB, patch.parentC, uv0);
                float3 p1 = PatchTerrainPosition(patch.parentA, patch.parentB, patch.parentC, uv1);
                float3 p2 = PatchTerrainPosition(patch.parentA, patch.parentB, patch.parentC, uv2);
                float3 n0 = PatchTerrainNormal(patch.parentA, patch.parentB, patch.parentC, uv0);
                float3 n1 = PatchTerrainNormal(patch.parentA, patch.parentB, patch.parentC, uv1);
                float3 n2 = PatchTerrainNormal(patch.parentA, patch.parentB, patch.parentC, uv2);
                position = p0 * weights.x + p1 * weights.y + p2 * weights.z;
                normal = normalize(n0 * weights.x + n1 * weights.y + n2 * weights.z);
            }

            struct Input
            {
                float4 vertex : SV_POSITION;
                float3 worldPosition : TEXCOORD0;
                float3 worldNormal : TEXCOORD1;
            };
            Input vert(float4 vertex : POSITION, float2 uv : TEXCOORD0, uint instanceID : SV_InstanceID)
            {
                uint patchIndex = _UseVisiblePatchIndices > 0.5 ? _VisiblePatchIndices[instanceID] : instanceID;
                Patch patch = _Patches[patchIndex];
                float3 direction = PatchDirection(patch.a, patch.b, patch.c, uv);
                float3 finePosition = TerrainPosition(direction);
                float3 fineNormal = TerrainNormal(direction);
                float2 parentUv = patch.parentUvA * (1.0 - uv.x - uv.y)
                    + patch.parentUvB * uv.x + patch.parentUvC * uv.y;
                float3 parentPosition;
                float3 parentNormal;
                ParentSurface(patch, parentUv, parentPosition, parentNormal);
                float morph = _MorphDuration <= 0.0
                    ? patch.morphTo
                    : lerp(patch.morphFrom, patch.morphTo, saturate((_Time.y - patch.morphStart) / _MorphDuration));
                float3 local = lerp(parentPosition, finePosition, morph);
                float3 localNormal = normalize(lerp(parentNormal, fineNormal, morph));
                Input output;
                float4 worldPosition = mul(_PlanetLocalToWorld, float4(local, 1));
                output.vertex = mul(UNITY_MATRIX_VP, worldPosition);
                output.worldPosition = worldPosition.xyz;
                output.worldNormal = normalize(mul((float3x3)_PlanetLocalToWorld, localNormal));
                return output;
            }

            fixed4 frag(Input input) : SV_Target
            {
                return _Color * DecelSurfaceLight(input.worldPosition, input.worldNormal, _Scale);
            }
            ENDCG
        }
    }
}
