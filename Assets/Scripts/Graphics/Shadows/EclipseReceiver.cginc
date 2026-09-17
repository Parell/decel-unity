#ifndef DECEL_ECLIPSE_RECEIVER_INCLUDED
#define DECEL_ECLIPSE_RECEIVER_INCLUDED

sampler2D _ShadowTexture0, _ShadowTexture1, _ShadowTexture2, _ShadowTexture3;
float4 _ShadowPosition0, _ShadowPosition1, _ShadowPosition2, _ShadowPosition3;
float4x4 _WorldToShadow0, _WorldToShadow1, _WorldToShadow2, _WorldToShadow3;
int _ShadowCount;

float _ShadowOrthoHalf0, _ShadowOrthoHalf1, _ShadowOrthoHalf2, _ShadowOrthoHalf3;
float _ShadowAspect0, _ShadowAspect1, _ShadowAspect2, _ShadowAspect3;
float _ShadowTexWidth0, _ShadowTexWidth1, _ShadowTexWidth2, _ShadowTexWidth3;
float _ShadowRadius0, _ShadowRadius1, _ShadowRadius2, _ShadowRadius3;
float _StarHalfAngleTan;

inline float DecelPenumbraLod(float z, float orthoHalf, float textureWidth)
{
    float worldRadius = z * _StarHalfAngleTan;
    float uvRadius = worldRadius / max(1e-6, 2.0 * orthoHalf);
    float pixelRadius = uvRadius * textureWidth;
    return max(0.0, log2(max(pixelRadius, 1.0)));
}

inline float DecelSampleEclipse(
    sampler2D shadowTexture,
    float4x4 worldToShadow,
    float3 scaledWorldPosition,
    float3 scaledShadowPosition,
    float3 shadowAxis,
    float orthoHalf,
    float textureWidth,
    float aspect,
    float bodyRadius)
{
    float3 relativePosition = scaledWorldPosition - scaledShadowPosition;
    float depth = dot(relativePosition, shadowAxis);
    if (depth <= 0.0) return 1.0;

    float4 projected = mul(worldToShadow, float4(scaledWorldPosition, 1.0));
    float2 uv = projected.xy / projected.w * 0.5 + 0.5;
    if (uv.x < 0.0 || uv.x > 1.0 || uv.y < 0.0 || uv.y > 1.0) return 1.0;

    float lod = DecelPenumbraLod(depth, orthoHalf, textureWidth);
    float light = tex2Dlod(shadowTexture, float4(uv, 0.0, lod)).r;
    float sizeRatio = bodyRadius / max(1e-5, depth * _StarHalfAngleTan);
    float minimumLight = 1.0 - saturate(sizeRatio * sizeRatio);
    return max(light, minimumLight);
}

inline float DecelSurfaceLightCore(float3 worldPosition, float3 lightDirection,
    float directLight, float positionScale)
{
    // _ShadowCount is uniform for the entire draw. Make the common no-eclipse
    // case an explicit early exit, so the fragment shader cannot reach shadow
    // projection, penumbra LOD, or texture-sampling code at all.
    [branch] if (_ShadowCount <= 0) return directLight;

    float3 shadowAxis = -lightDirection;
    float3 scaledWorldPosition = worldPosition * positionScale;

    float eclipse = DecelSampleEclipse(_ShadowTexture0, _WorldToShadow0, scaledWorldPosition,
        _ShadowPosition0.xyz, shadowAxis, _ShadowOrthoHalf0, _ShadowTexWidth0,
        _ShadowAspect0, _ShadowRadius0);
    [branch] if (_ShadowCount >= 2)
        eclipse *= DecelSampleEclipse(_ShadowTexture1, _WorldToShadow1, scaledWorldPosition,
            _ShadowPosition1.xyz, shadowAxis, _ShadowOrthoHalf1, _ShadowTexWidth1,
            _ShadowAspect1, _ShadowRadius1);
    [branch] if (_ShadowCount >= 3)
        eclipse *= DecelSampleEclipse(_ShadowTexture2, _WorldToShadow2, scaledWorldPosition,
            _ShadowPosition2.xyz, shadowAxis, _ShadowOrthoHalf2, _ShadowTexWidth2,
            _ShadowAspect2, _ShadowRadius2);
    [branch] if (_ShadowCount >= 4)
        eclipse *= DecelSampleEclipse(_ShadowTexture3, _WorldToShadow3, scaledWorldPosition,
            _ShadowPosition3.xyz, shadowAxis, _ShadowOrthoHalf3, _ShadowTexWidth3,
            _ShadowAspect3, _ShadowRadius3);

    return directLight * eclipse;
}

inline float DecelSurfaceLight(float3 worldPosition, float3 worldNormal, float positionScale)
{
    float3 lightDirection = normalize(_WorldSpaceLightPos0.xyz);
    float directLight = saturate(dot(normalize(worldNormal), lightDirection));
    return DecelSurfaceLightCore(worldPosition, lightDirection, directLight, positionScale);
}

// Use when the caller already normalized the normal. PlanetTerrain computes
// its radial normal per fragment, so normalizing it again here is redundant.
inline float DecelSurfaceLightNormalized(float3 worldPosition, float3 normalizedWorldNormal,
    float positionScale)
{
    float3 lightDirection = normalize(_WorldSpaceLightPos0.xyz);
    float directLight = saturate(dot(normalizedWorldNormal, lightDirection));

    // Eclipse shadows can only affect terrain that receives direct light.
    // On the night side the final result is already exactly zero, so skip all
    // shadow projections and texture reads for those fragments.
    [branch] if (directLight <= 0.0) return 0.0;
    return DecelSurfaceLightCore(worldPosition, lightDirection, directLight, positionScale);
}

#endif
