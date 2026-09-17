#ifndef DECEL_PLANET_TERRAIN_NOISE_INCLUDED
#define DECEL_PLANET_TERRAIN_NOISE_INCLUDED

// This is intentionally direction-based: one point on a cube-sphere has the
// same normalized height regardless of the face or tile used to reach it.
float PlanetTerrainFraction(float value)
{
    return frac(value);
}

float3 PlanetTerrainFraction(float3 value)
{
    return frac(value);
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
    fraction = fraction * fraction * fraction *
        (fraction * (fraction * 6.0 - 15.0) + 10.0);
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

// x is the value; yzw is its exact derivative with respect to position.
// Keeping the derivative analytic avoids finite-difference sample footprints
// becoming visible as terrain patches or triangles in close-range lighting.
float4 PlanetTerrainValueNoiseWithGradient(float3 position)
{
    float3 cell = floor(position);
    float3 cellPosition = position - cell;
    float3 blend = cellPosition * cellPosition * cellPosition *
        (cellPosition * (cellPosition * 6.0 - 15.0) + 10.0);
    float3 blendDerivative = 30.0 * cellPosition * cellPosition *
        (cellPosition * (cellPosition - 2.0) + 1.0);

    float n000 = PlanetTerrainHash(cell);
    float n100 = PlanetTerrainHash(cell + float3(1, 0, 0));
    float n010 = PlanetTerrainHash(cell + float3(0, 1, 0));
    float n110 = PlanetTerrainHash(cell + float3(1, 1, 0));
    float n001 = PlanetTerrainHash(cell + float3(0, 0, 1));
    float n101 = PlanetTerrainHash(cell + float3(1, 0, 1));
    float n011 = PlanetTerrainHash(cell + float3(0, 1, 1));
    float n111 = PlanetTerrainHash(cell + float3(1, 1, 1));

    float x00 = lerp(n000, n100, blend.x);
    float x10 = lerp(n010, n110, blend.x);
    float x01 = lerp(n001, n101, blend.x);
    float x11 = lerp(n011, n111, blend.x);
    float y0 = lerp(x00, x10, blend.y);
    float y1 = lerp(x01, x11, blend.y);

    float derivativeX = lerp(
        lerp(n100 - n000, n110 - n010, blend.y),
        lerp(n101 - n001, n111 - n011, blend.y), blend.z) *
        blendDerivative.x;
    float derivativeY = lerp(x10 - x00, x11 - x01, blend.z) *
        blendDerivative.y;
    float derivativeZ = (y1 - y0) * blendDerivative.z;

    return float4(lerp(y0, y1, blend.z),
        derivativeX, derivativeY, derivativeZ);
}

// Returns the cache's normalized (0..1) height value for a normalized
// cube-sphere direction. Keep this entry point shared by baking and rendering
// so boundary vertices cannot depend on texture-array edge clamping.
float PlanetTerrainNormalizedHeight(float3 normalizedDirection, float4 noiseParams)
{
    float frequency = max(0.0001, noiseParams.x);
    float lacunarity = max(1.5, noiseParams.y);
    float gain = saturate(noiseParams.z);

    // The octave count is fixed for the planet material. Keep four FBM
    // octaves to remove one expensive noise evaluation from every vertex.
    // Calculate powers once so the compiler does not
    // carry loop state and repeated frequency/amplitude updates through every
    // vertex invocation (stitched vertices invoke this several times).
    float gain2 = gain * gain;
    float gain3 = gain2 * gain;
    float frequency1 = frequency * lacunarity;
    float frequency2 = frequency1 * lacunarity;
    float frequency3 = frequency2 * lacunarity;
    float total = PlanetTerrainValueNoise(normalizedDirection * frequency) * 0.5;
    total += PlanetTerrainValueNoise(normalizedDirection * frequency1) * (0.5 * gain);
    total += PlanetTerrainValueNoise(normalizedDirection * frequency2) * (0.5 * gain2);
    total += PlanetTerrainValueNoise(normalizedDirection * frequency3) * (0.5 * gain3);

    float weight = 0.5 * (1.0 + gain + gain2 + gain3);
    return total / weight;
}

// x is normalized FBM height; yzw is its derivative with respect to the unit
// direction supplied by the caller.
float4 PlanetTerrainNormalizedHeightWithGradient(float3 normalizedDirection,
    float4 noiseParams)
{
    float frequency = max(0.0001, noiseParams.x);
    float lacunarity = max(1.5, noiseParams.y);
    float gain = saturate(noiseParams.z);
    float gain2 = gain * gain;
    float gain3 = gain2 * gain;
    float frequency1 = frequency * lacunarity;
    float frequency2 = frequency1 * lacunarity;
    float frequency3 = frequency2 * lacunarity;

    float4 octave0 = PlanetTerrainValueNoiseWithGradient(
        normalizedDirection * frequency);
    float4 octave1 = PlanetTerrainValueNoiseWithGradient(
        normalizedDirection * frequency1);
    float4 octave2 = PlanetTerrainValueNoiseWithGradient(
        normalizedDirection * frequency2);
    float4 octave3 = PlanetTerrainValueNoiseWithGradient(
        normalizedDirection * frequency3);

    float amplitude0 = 0.5;
    float amplitude1 = 0.5 * gain;
    float amplitude2 = 0.5 * gain2;
    float amplitude3 = 0.5 * gain3;
    float weight = amplitude0 + amplitude1 + amplitude2 + amplitude3;

    float value = octave0.x * amplitude0 + octave1.x * amplitude1 +
        octave2.x * amplitude2 + octave3.x * amplitude3;
    float3 gradient = octave0.yzw * (amplitude0 * frequency) +
        octave1.yzw * (amplitude1 * frequency1) +
        octave2.yzw * (amplitude2 * frequency2) +
        octave3.yzw * (amplitude3 * frequency3);
    return float4(value, gradient) / weight;
}

#endif
