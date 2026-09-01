#ifndef DECEL_PLANET_TERRAIN_COORDINATES_INCLUDED
#define DECEL_PLANET_TERRAIN_COORDINATES_INCLUDED

// Keep face-to-array addressing in the same shared abstraction as the cube
// coordinate conversion used by the editor compute tests.
struct PlanetTerrainTileSample
{
    int slice;
    float2 uv;
};

float3 PlanetTerrainFacePoint(int face, float2 uv)
{
    float2 p = uv * 2.0 - 1.0;
    if (face == 0) return float3(1.0, p.y, -p.x);
    if (face == 1) return float3(-1.0, p.y, p.x);
    if (face == 2) return float3(p.x, 1.0, -p.y);
    if (face == 3) return float3(p.x, -1.0, p.y);
    if (face == 4) return float3(p.x, p.y, 1.0);
    return float3(-p.x, p.y, -1.0);
}

void PlanetTerrainCanonicalCacheCoordinates(float3 cubePoint, out int face, out float2 uv)
{
    // A cube edge or corner has more than one dominant axis. Resolve ties in
    // X, Y, Z order so every participating patch selects the same array slice.
    float3 magnitude = abs(cubePoint);
    if (magnitude.x >= magnitude.y && magnitude.x >= magnitude.z)
    {
        if (cubePoint.x >= 0.0)
        {
            face = 0;
            uv = float2(1.0 - cubePoint.z, cubePoint.y + 1.0) * 0.5;
        }
        else
        {
            face = 1;
            uv = float2(cubePoint.z + 1.0, cubePoint.y + 1.0) * 0.5;
        }
        return;
    }

    if (magnitude.y >= magnitude.z)
    {
        if (cubePoint.y >= 0.0)
        {
            face = 2;
            uv = float2(cubePoint.x + 1.0, 1.0 - cubePoint.z) * 0.5;
        }
        else
        {
            face = 3;
            uv = float2(cubePoint.x + 1.0, cubePoint.z + 1.0) * 0.5;
        }
        return;
    }

    if (cubePoint.z >= 0.0)
    {
        face = 4;
        uv = float2(cubePoint.x + 1.0, cubePoint.y + 1.0) * 0.5;
    }
    else
    {
        face = 5;
        uv = float2(1.0 - cubePoint.x, cubePoint.y + 1.0) * 0.5;
    }
}

void PlanetTerrainCacheCoordinates(int localFace, float2 localUv,
    out int cacheFace, out float2 cacheUv)
{
    cacheFace = localFace;
    cacheUv = localUv;
    bool boundary = localUv.x <= 0.0 || localUv.x >= 1.0 ||
        localUv.y <= 0.0 || localUv.y >= 1.0;
    if (boundary)
        PlanetTerrainCanonicalCacheCoordinates(
            PlanetTerrainFacePoint(localFace, localUv), cacheFace, cacheUv);
}

PlanetTerrainTileSample PlanetTerrainTileForFace(int face, float2 faceUv)
{
    PlanetTerrainTileSample tile;
    PlanetTerrainCacheCoordinates(face, faceUv, tile.slice, tile.uv);
    return tile;
}

// Select a mip from the screen-space-selected LOD and the resident tile level.
// A streamed ancestor is sampled at the requested footprint: using that
// ancestor's coarsest mip would collapse every child patch into a square.
// A more detailed resident tile is allowed to provide a finer sample.
float PlanetTerrainCacheMip(int lod, int availableTileLevel,
    float distanceToCamera, float planetRadius, float mipLevels)
{
    float effectiveLevel = max((float)lod, (float)availableTileLevel);
    float lodMip = max(0.0, mipLevels - effectiveLevel);
    float distanceMip = max(0.0,
        log2(max(distanceToCamera / max(planetRadius, 0.001), 1.0)));
    return lodMip + distanceMip;
}

void PlanetTerrainParentTriangle(float2 uv, int parentLod, float gridResolution,
    out float2 uv0, out float2 uv1, out float2 uv2,
    out float3 barycentric, out uint triangleIndex)
{
    float parentGrid = exp2(parentLod) * gridResolution;
    float2 gridPosition = saturate(uv) * parentGrid;
    float2 cell = min(floor(gridPosition), parentGrid - 1.0);
    float2 cellPosition = gridPosition - cell;
    float inverseGrid = rcp(parentGrid);

    // The reusable grid splits every cell from bottom-right to top-left:
    // (BL, BR, TL), followed by (BR, TR, TL).
    if (cellPosition.x + cellPosition.y <= 1.0)
    {
        uv0 = cell * inverseGrid;
        uv1 = (cell + float2(1.0, 0.0)) * inverseGrid;
        uv2 = (cell + float2(0.0, 1.0)) * inverseGrid;
        barycentric = float3(1.0 - cellPosition.x - cellPosition.y,
            cellPosition.x, cellPosition.y);
        triangleIndex = 0u;
    }
    else
    {
        uv0 = (cell + float2(1.0, 0.0)) * inverseGrid;
        uv1 = (cell + 1.0) * inverseGrid;
        uv2 = (cell + float2(0.0, 1.0)) * inverseGrid;
        barycentric = float3(1.0 - cellPosition.y,
            cellPosition.x + cellPosition.y - 1.0, 1.0 - cellPosition.x);
        triangleIndex = 1u;
    }
}

#endif
