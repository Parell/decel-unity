#ifndef DECEL_PLANET_TERRAIN_NOISE_INCLUDED
#define DECEL_PLANET_TERRAIN_NOISE_INCLUDED

// This is intentionally direction-based: one point on a cube-sphere has the
// same normalized height regardless of the face or tile used to reach it.
float PlanetTerrainFraction(float value)
{
    return value - floor(value);
}

float3 PlanetTerrainFraction(float3 value)
{
    return value - floor(value);
}

float PlanetTerrainHash(float3 position)
{
    position = PlanetTerrainFraction(position * 0.3183099 + 0.1) * 17.0;
    return PlanetTerrainFraction(position.x * position.y * position.z *
        (position.x + position.y + position.z));
}

float PlanetTerrainValueNoise(float3 position)
{
    float3 cell = floor(position);
    float3 fraction = position - cell;
    fraction = fraction * fraction * (3.0 - 2.0 * fraction);
    float n000 = PlanetTerrainHash(cell);
    float n100 = PlanetTerrainHash(cell + float3(1, 0, 0));
    float n010 = PlanetTerrainHash(cell + float3(0, 1, 0));
    float n110 = PlanetTerrainHash(cell + float3(1, 1, 0));
    float n001 = PlanetTerrainHash(cell + float3(0, 0, 1));
    float n101 = PlanetTerrainHash(cell + float3(1, 0, 1));
    float n011 = PlanetTerrainHash(cell + float3(0, 1, 1));
    float n111 = PlanetTerrainHash(cell + float3(1, 1, 1));
    return lerp(lerp(lerp(n000, n100, fraction.x), lerp(n010, n110, fraction.x), fraction.y),
        lerp(lerp(n001, n101, fraction.x), lerp(n011, n111, fraction.x), fraction.y), fraction.z);
}

// Returns the cache's normalized (0..1) height value for a normalized
// cube-sphere direction. Keep this entry point shared by baking and rendering
// so boundary vertices cannot depend on texture-array edge clamping.
float PlanetTerrainNormalizedHeight(float3 normalizedDirection, float4 noiseParams)
{
    float frequency = max(0.0001, noiseParams.x);
    float lacunarity = max(1.5, noiseParams.y);
    float gain = saturate(noiseParams.z);
    float amplitude = 0.5;
    float total = PlanetTerrainValueNoise(normalizedDirection * frequency) * amplitude;
    float weight = amplitude;
    frequency *= lacunarity;
    amplitude *= gain;
    total += PlanetTerrainValueNoise(normalizedDirection * frequency) * amplitude;
    weight += amplitude;
    [unroll] for (uint octave = 0; octave < 3; octave++)
    {
        frequency *= lacunarity;
        amplitude *= gain;
        total += PlanetTerrainValueNoise(normalizedDirection * frequency) * amplitude;
        weight += amplitude;
    }
    return total / max(weight, 0.001);
}

#endif
