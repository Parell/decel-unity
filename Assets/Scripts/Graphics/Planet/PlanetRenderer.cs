using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

namespace Decel.Graphics.Planet
{
    /// GPU-driven cube-sphere terrain. One renderer owns one reusable grid mesh and one indirect draw.
    [ExecuteAlways]
    public sealed class PlanetRenderer : MonoBehaviour
    {
        private struct TerrainPatch
        {
            // x = face, y = current LOD, z = coarser-neighbor edge mask,
            // w = fine-grid geomorph weight.
            public Vector4 faceLevel;
            public Vector4 uvBounds;
            public Vector4 centerRadius;
            // x = resident tile slot. The remaining lanes are reserved for
            // future streaming diagnostics without changing the patch ABI.
            public Vector4 tileData;
        }

        private struct TileRequest
        {
            public uint face;
            public uint level;
            public uint x;
            public uint y;
            public uint slot;
        }

        // The terrain cache is an implementation detail of the renderer. Keeping
        // the small resource owner here makes the lifecycle and cache capacity
        // explicit without exposing a second public-facing planet type.
        private sealed class TerrainTilePool : IDisposable
        {
            public const int CubeFaceCount = 6;

            public RenderTexture Texture { get; private set; }

            public void Create(int resolution, int tileCount)
            {
                Release();
                // Terrain tiles contain only one value per texel: the normalized
                // height. Keep the cache single-channel so baking and vertex
                // sampling do not move three unused float channels per texel.
                Texture = new RenderTexture(resolution, resolution, 0,
                    RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
                {
                    name = "Planet Terrain Tile Cache",
                    dimension = TextureDimension.Tex2DArray,
                    volumeDepth = tileCount,
                    useMipMap = true,
                    autoGenerateMips = false,
                    enableRandomWrite = true,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                Texture.Create();
            }

            public void Dispose()
            {
                Release();
            }

            public void Release()
            {
                if (Texture == null) return;
                Texture.Release();
                DestroyImmediate(Texture);
                Texture = null;
            }
        }

        private struct PatchKey : IEquatable<PatchKey>
        {
            public int face;
            public int level;
            public int x;
            public int y;

            public bool Equals(PatchKey other)
            {
                return face == other.face && level == other.level && x == other.x && y == other.y;
            }

            public override bool Equals(object obj)
            {
                return obj is PatchKey && Equals((PatchKey)obj);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = face;
                    hash = hash * 397 ^ level;
                    hash = hash * 397 ^ x;
                    return hash * 397 ^ y;
                }
            }
        }

        private struct LeafPatch
        {
            public PatchCoordinate coordinate;
            public int level;
        }

        private struct PatchCoordinate
        {
            public int face;
            public int x;
            public int y;
            public int size;
        }

        private struct LodCameraData
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 directionOnPlanet;
            public Vector4 frustumPlane0;
            public Vector4 frustumPlane1;
            public Vector4 frustumPlane2;
            public Vector4 frustumPlane3;
            public Vector4 frustumPlane4;
            public Vector4 frustumPlane5;
            public float horizonCos;
            public float horizonSin;
            public bool horizonEnabled;
            public bool orthographic;
            public float orthographicSize;
            public float fieldOfView;
            public int pixelHeight;

            public LodCameraData(Camera camera, Vector3 planetPosition, float horizonRadius)
            {
                position = camera.transform.position;
                rotation = camera.transform.rotation;
                orthographic = camera.orthographic;
                orthographicSize = camera.orthographicSize;
                fieldOfView = camera.fieldOfView;
                pixelHeight = camera.pixelHeight;
                Vector3 positionOnPlanet = position - planetPosition;
                Matrix4x4 projection = camera.projectionMatrix;
                Matrix4x4 viewProjection = projection * camera.worldToCameraMatrix *
                    Matrix4x4.Translate(planetPosition);
                frustumPlane0 = NormalizePlane(viewProjection.GetRow(3) + viewProjection.GetRow(0));
                frustumPlane1 = NormalizePlane(viewProjection.GetRow(3) - viewProjection.GetRow(0));
                frustumPlane2 = NormalizePlane(viewProjection.GetRow(3) + viewProjection.GetRow(1));
                frustumPlane3 = NormalizePlane(viewProjection.GetRow(3) - viewProjection.GetRow(1));
                frustumPlane4 = NormalizePlane(viewProjection.GetRow(3) + viewProjection.GetRow(2));
                frustumPlane5 = NormalizePlane(viewProjection.GetRow(3) - viewProjection.GetRow(2));

                float cameraDistanceSquared = positionOnPlanet.sqrMagnitude;
                horizonEnabled = cameraDistanceSquared > horizonRadius * horizonRadius;
                if (horizonEnabled)
                {
                    float inverseCameraDistance = 1f / Mathf.Sqrt(cameraDistanceSquared);
                    horizonCos = horizonRadius * inverseCameraDistance;
                    horizonSin = Mathf.Sqrt(Mathf.Max(0f, 1f - horizonCos * horizonCos));
                    directionOnPlanet = positionOnPlanet * inverseCameraDistance;
                }
                else
                {
                    horizonCos = 0f;
                    horizonSin = 0f;
                    directionOnPlanet = Vector3.zero;
                }
            }
        }

        private struct PatchGeometry
        {
            public Vector3 centerDirection;
            public float normalizedRadius;
        }

        private struct TraversalNode
        {
            public PatchCoordinate coordinate;
            public int level;
        }

        // More samples keep the displaced terrain surface smooth within each
        // quadtree patch.  The shader's parent-triangle math must match the
        // number of cells per side.
        private const int GridResolution = 33;
        // Four float4 values; keep this in sync with the GPU patch structs.
        private const int PatchStride = 64;
        private const int TileRequestStride = 20;
        private const int TileCacheCapacity = 128;
        // Terrain tile generation rebuilds the tile and every min/max mip. Keep
        // the work bounded so a camera move cannot monopolize the render thread.
        private const int MaxTileBakesPerFrame = 2;
        private const int LeftCoarserBit = 1 << 0;
        private const int RightCoarserBit = 1 << 1;
        private const int BottomCoarserBit = 1 << 2;
        private const int TopCoarserBit = 1 << 3;
        // Integer face coordinates support the full configurable LOD ceiling.
        private const int CoordinateResolution = 1 << 30;
        private static readonly int PatchBufferId = Shader.PropertyToID("_Patches");
        private static readonly int PatchCountId = Shader.PropertyToID("_PatchCount");
        private static readonly int CameraRelativeId = Shader.PropertyToID("_CameraRelativePlanetCenter");
        private static readonly int PlanetRadiusId = Shader.PropertyToID("_PlanetRadius");
        private static readonly int MaxHeightId = Shader.PropertyToID("_MaxHeight");
        private static readonly int CullingPaddingId = Shader.PropertyToID("_CullingPadding");
        private static readonly int HorizonPaddingSinCosId = Shader.PropertyToID("_HorizonPaddingSinCos");
        private static readonly int FrustumPlane0Id = Shader.PropertyToID("_FrustumPlane0");
        private static readonly int FrustumPlane1Id = Shader.PropertyToID("_FrustumPlane1");
        private static readonly int FrustumPlane2Id = Shader.PropertyToID("_FrustumPlane2");
        private static readonly int FrustumPlane3Id = Shader.PropertyToID("_FrustumPlane3");
        private static readonly int FrustumPlane4Id = Shader.PropertyToID("_FrustumPlane4");
        private static readonly int FrustumPlane5Id = Shader.PropertyToID("_FrustumPlane5");
        private static readonly int HorizonDataId = Shader.PropertyToID("_HorizonData");
        private static readonly int DirectionOnPlanetId = Shader.PropertyToID("_DirectionOnPlanet");
        private static readonly int PlanetObjectToWorldId = Shader.PropertyToID("_PlanetObjectToWorld");
        private static readonly int CameraRelativeViewProjectionId = Shader.PropertyToID("_CameraRelativeViewProjection");
        private static readonly int TerrainTilePoolId = Shader.PropertyToID("_TerrainTilePool");
        private static readonly int TerrainMinMaxPyramidId = Shader.PropertyToID("_TerrainMinMaxPyramid");
        private static readonly int TerrainMipCountId = Shader.PropertyToID("_TerrainMipCount");
        private static readonly int NoiseParamsId = Shader.PropertyToID("_NoiseParams");
        private static readonly int DetailFadeId = Shader.PropertyToID("_DetailFade");
        [Header("Assets")]
        [FormerlySerializedAs("visibilityCompute")][SerializeField] private ComputeShader cullingCompute;
        [FormerlySerializedAs("terrainCompute")]
        [FormerlySerializedAs("terrainGenerationCompute")]
        [SerializeField] private ComputeShader terrainBakeCompute;
        [FormerlySerializedAs("terrainMaterial")][SerializeField] private Material terrainSurfaceMaterial;

        [Header("Planet")]
        [FormerlySerializedAs("radius")][Min(1f)][SerializeField] private float planetRadius = 1000f;
        [FormerlySerializedAs("maxHeight")][Min(0f)][SerializeField] private float terrainMaxHeight = 30f;
        [FormerlySerializedAs("noiseParams")][SerializeField] private Vector4 terrainNoise = new Vector4(2.5f, 4f, 0.5f, 1f);
        [Tooltip("Resolution of each cube-face tile in the generated mipmapped terrain tile pool.")]
        [FormerlySerializedAs("terrainHeightmapResolution")]
        [Min(32)][Max(512)][SerializeField] private int terrainTileResolution = 256;

        [Header("LOD")]
        [FormerlySerializedAs("maximumLod")][Min(0)][Max(30)][SerializeField] private int maxLod = 8;
        [Tooltip("Approximate projected patch error in pixels at which the patch splits.")]
        [Min(0.01f)][SerializeField] private float screenSpaceErrorPixels = 2f;
        [Tooltip("Minimum camera movement in world units before the LOD traversal is rebuilt.")]
        [Min(0.01f)][SerializeField] private float lodUpdateDistance = 10f;
        [Tooltip("Minimum camera rotation in degrees before the LOD traversal is rebuilt.")]
        [Min(0f)][Max(180f)][SerializeField] private float lodUpdateRotationDegrees = 2f;

        [Header("Culling")]
        [FormerlySerializedAs("cullingPadding")][SerializeField] private float visibilityPadding = 0f;
        [FormerlySerializedAs("horizonPadding")][SerializeField] private float nearHorizonPaddingDegrees = 0f;
        [Tooltip("Camera altitude above the planet surface where far horizon padding starts.")]
        [Min(0f)][SerializeField] private float horizonPaddingSwitchAltitude = 10000f;
        [Tooltip("Horizon padding used at or above the switch altitude.")]
        [SerializeField] private float farHorizonPaddingDegrees = 0f;

        [Header("Rendering")]
        [Tooltip("The camera that renders this planet. Leave empty to use the tagged MainCamera.")]
        [SerializeField] private Camera targetCamera;
        // Terrain illumination and eclipse shadows are handled by PlanetTerrain's
        // custom pass. Avoid submitting this very high-instance draw into Unity's
        // shadow maps unless the planet must cast conventional light shadows.
        [FormerlySerializedAs("castUnityShadows")][SerializeField] private bool castShadows;
        [FormerlySerializedAs("receiveUnityShadows")][SerializeField] private bool receiveShadows;

        private readonly List<TerrainPatch> terrainPatches = new List<TerrainPatch>(4096);
        private readonly Dictionary<PatchKey, LeafPatch> lodLeaves = new Dictionary<PatchKey, LeafPatch>(4096);
        private readonly HashSet<PatchKey> balanceSplitKeys = new HashSet<PatchKey>();
        private LodCameraData lodCamera;
        private TraversalNode[] lodTraversalStack = new TraversalNode[128];
        private int traversalCount;
        private ComputeBuffer patchInputBuffer;
        private ComputeBuffer visiblePatchBuffer;
        private ComputeBuffer indirectArgumentsBuffer;
        private ComputeBuffer tileRequestBuffer;
        private Mesh gridMesh;
        private Material terrainDrawMaterial;
        private readonly TerrainTilePool terrainTilePool = new TerrainTilePool();
        private RenderTexture terrainMinMaxPyramid;
        private int cullKernel;
        private int generateTilePoolKernel;
        private int reduceTilePoolMipKernel;
        private int generateMinMaxBaseKernel;
        private int reduceMinMaxKernel;
        private readonly Dictionary<PatchKey, int> tileSlotsByPatch =
            new Dictionary<PatchKey, int>(TileCacheCapacity);
        private readonly PatchKey[] patchByTileSlot = new PatchKey[TileCacheCapacity];
        private readonly int[] tileLastUsed = new int[TileCacheCapacity];
        private readonly List<TileRequest> pendingTileBakes = new List<TileRequest>(256);
        private readonly HashSet<PatchKey> visiblePatchKeys = new HashSet<PatchKey>();
        private readonly HashSet<int> protectedTileSlots = new HashSet<int>();
        private int nextTileUse;
        private bool terrainTilesReady;
        private bool initialized;
        private bool isRendering;
        private int preparedFrame = -1;
        private bool lodTraversalInitialized;
        private Vector3 lastLodTraversalPosition;
        private Quaternion lastLodTraversalRotation;
        private Vector3 lastLodTraversalPlanetPosition;
        private float lastLodTraversalPlanetRadius;
        private float lastLodTraversalTerrainMaxHeight;
        private float lastLodTraversalScreenSpaceErrorPixels;
        private int lastLodTraversalMaxLod;
        private bool lastLodTraversalOrthographic;
        private float lastLodTraversalOrthographicSize;
        private float lastLodTraversalFieldOfView;
        private int lastLodTraversalPixelHeight;
        private readonly uint[] indirectArguments = new uint[5];
        private int terrainMipCount;
        // The tile cache can outlive Inspector changes until its next rebuild.
        // Render analytic boundary heights with this exact bake-time vector.
        private Vector4 activeTerrainNoise;
        private Coroutine terrainGenerationRoutine;
        private Camera cachedDefaultRenderCamera;
        private int cachedDefaultRenderCameraFrame = -1;

        private void OnEnable()
        {
            Initialize();
            Camera.onPreCull += RenderForCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= RenderForCamera;
            ReleaseBuffers();
            if (terrainGenerationRoutine != null)
            {
                StopCoroutine(terrainGenerationRoutine);
                terrainGenerationRoutine = null;
            }
            if (gridMesh != null) DestroyImmediate(gridMesh);
            if (terrainDrawMaterial != null) DestroyImmediate(terrainDrawMaterial);
            gridMesh = null;
            terrainDrawMaterial = null;
            ReleaseTerrainResources();
            tileSlotsByPatch.Clear();
            visiblePatchKeys.Clear();
            protectedTileSlots.Clear();
            pendingTileBakes.Clear();
            terrainTilesReady = false;
            initialized = false;
            terrainPatches.Clear();
            lodLeaves.Clear();
            balanceSplitKeys.Clear();
            traversalCount = 0;
            preparedFrame = -1;
            lodTraversalInitialized = false;
            cachedDefaultRenderCamera = null;
            cachedDefaultRenderCameraFrame = -1;
        }

        private void OnDrawGizmos()
        {
            Mesh sphere = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
            if (sphere == null) return;

            Matrix4x4 previousMatrix = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix *
                Matrix4x4.Scale(Vector3.one * (planetRadius * 2f));
            Gizmos.color = new Color(0.2f, 0.65f, 1f, 0.35f);
            Gizmos.DrawMesh(sphere);
            Gizmos.matrix = previousMatrix;
        }

        private void Initialize()
        {
            if (initialized || terrainGenerationRoutine != null || cullingCompute == null || terrainSurfaceMaterial == null) return;
            if (terrainBakeCompute == null) return;
            if (!SystemInfo.supportsComputeShaders) return;
            cullKernel = cullingCompute.FindKernel("CullTerrainPatches");
            generateTilePoolKernel = terrainBakeCompute.FindKernel("BakeHeightTiles");
            reduceTilePoolMipKernel = terrainBakeCompute.FindKernel("ReduceTilePoolMip");
            generateMinMaxBaseKernel = terrainBakeCompute.FindKernel("BuildMinMaxBase");
            reduceMinMaxKernel = terrainBakeCompute.FindKernel("ReduceMinMaxPyramid");
            BeginTerrainGeneration();
            gridMesh = BuildGridMesh();
            terrainDrawMaterial = new Material(terrainSurfaceMaterial)
            {
                name = "Planet Terrain (Runtime)",
                enableInstancing = true
            };
            indirectArguments[0] = gridMesh.GetIndexCount(0);
            indirectArguments[1] = 0;
            indirectArguments[2] = gridMesh.GetIndexStart(0);
            indirectArguments[3] = gridMesh.GetBaseVertex(0);
            indirectArguments[4] = 0;
            indirectArgumentsBuffer = new ComputeBuffer(1, sizeof(uint) * 5, ComputeBufferType.IndirectArguments);
            indirectArgumentsBuffer.SetData(indirectArguments);
            terrainGenerationRoutine = StartCoroutine(GenerateTerrainResourcesAsync());
        }

        private void RenderForCamera(Camera camera)
        {
            if (isRendering || camera == null || camera.cameraType != CameraType.Game) return;
            Camera renderCamera = ResolveRenderCamera();
            if (camera != renderCamera) return;
            if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
            isRendering = true;
            try { RenderPlanet(camera); }
            finally { isRendering = false; }
        }

        private Camera ResolveRenderCamera()
        {
            if (targetCamera != null)
                return targetCamera.enabled && targetCamera.cameraType == CameraType.Game
                    ? targetCamera
                    : null;

            if (cachedDefaultRenderCameraFrame == Time.frameCount && cachedDefaultRenderCamera != null &&
                cachedDefaultRenderCamera.enabled && cachedDefaultRenderCamera.cameraType == CameraType.Game)
                return cachedDefaultRenderCamera;

            Camera camera = Camera.main;
            cachedDefaultRenderCamera = camera != null && camera.enabled && camera.cameraType == CameraType.Game
                ? camera
                : null;
            cachedDefaultRenderCameraFrame = Time.frameCount;
            return cachedDefaultRenderCamera;
        }

        private void RenderPlanet(Camera camera)
        {
            if (camera == null) return;
            Initialize();
            if (!initialized) return;

            Vector3 planetPosition = transform.position;
            Vector3 cameraPosition = camera.transform.position;
            Vector3 relativeCenter = planetPosition - cameraPosition;
            bool prepare = !Application.isPlaying || preparedFrame != Time.frameCount;
            if (prepare)
            {
                // Keep all coordinates submitted to the planet shader close to
                // the camera. The translation is applied on the CPU in the
                // relative center, while the matrix only contains the planet's
                // local-to-world rotation/scale.
                Matrix4x4 planetObjectToWorld = Matrix4x4.Translate(-planetPosition) *
                    transform.localToWorldMatrix;
                Matrix4x4 cameraRelativeViewProjection = GL.GetGPUProjectionMatrix(
                    camera.projectionMatrix, false) *
                    camera.worldToCameraMatrix * Matrix4x4.Translate(cameraPosition);
                lodCamera = new LodCameraData(camera, planetPosition,
                    Mathf.Max(1f, planetRadius - terrainMaxHeight));
                bool rebuildLod = ShouldRebuildLod(planetPosition);
                if (rebuildLod)
                {
                    RebuildLod();
                    CacheLodTraversalState(planetPosition);
                }
                if (rebuildLod)
                    PrepareVisibleTerrainTiles();
                // Geomorph weights depend on the same camera/planet state that
                // drives the LOD traversal. Reusing them between traversal
                // updates avoids a full patch walk (including distance and
                // Atan2 calculations) on every rendered frame while the camera
                // is stationary or moving within the configured thresholds.
                if (rebuildLod)
                    UpdateGeomorphWeights(planetPosition);
                bool buffersRebuilt = EnsureBuffers(Mathf.Max(1, terrainPatches.Count));
                if (terrainPatches.Count > 0)
                {
                    // Patch records are immutable between LOD rebuilds. Avoid
                    // uploading the complete patch array every frame; culling
                    // still runs every frame with the current camera planes.
                    if (rebuildLod || buffersRebuilt)
                        patchInputBuffer.SetData(terrainPatches);
                    // Culling is prepared once for the authoritative game
                    // camera each frame.
                    int dispatchGroups = (terrainPatches.Count + 63) / 64;
                    SetCullingCamera();
                    cullingCompute.SetInt(PatchCountId, terrainPatches.Count);
                    cullingCompute.SetFloat(PlanetRadiusId, planetRadius);
                    // Include the full terrain envelope so elevated terrain cannot pop at the horizon.
                    cullingCompute.SetFloat(MaxHeightId, terrainMaxHeight);
                    cullingCompute.SetTexture(cullKernel, TerrainMinMaxPyramidId, terrainMinMaxPyramid);
                    cullingCompute.SetInt(TerrainMipCountId, terrainMipCount);
                    cullingCompute.SetFloat(CullingPaddingId, visibilityPadding);
                    float cameraAltitude = Mathf.Max(0f,
                        (lodCamera.position - planetPosition).magnitude - planetRadius);
                    float horizonPaddingDegrees = cameraAltitude < horizonPaddingSwitchAltitude
                        ? nearHorizonPaddingDegrees
                        : farHorizonPaddingDegrees;
                    float paddingRadians = horizonPaddingDegrees * Mathf.Deg2Rad;
                    cullingCompute.SetVector(HorizonPaddingSinCosId,
                        new Vector4(Mathf.Cos(paddingRadians), Mathf.Sin(paddingRadians), 0f, 0f));
                    visiblePatchBuffer.SetCounterValue(0);
                    cullingCompute.Dispatch(cullKernel, dispatchGroups, 1, 1);
                    ComputeBuffer.CopyCount(visiblePatchBuffer, indirectArgumentsBuffer, sizeof(uint));

                    terrainDrawMaterial.SetFloat(PlanetRadiusId, planetRadius);
                    terrainDrawMaterial.SetFloat(MaxHeightId, terrainMaxHeight);
                    terrainDrawMaterial.SetTexture(TerrainTilePoolId, terrainTilePool.Texture);
                    terrainDrawMaterial.SetFloat(TerrainMipCountId, terrainMipCount);
                    terrainDrawMaterial.SetVector(NoiseParamsId, activeTerrainNoise);
                    float detailFadeRange = Mathf.Max(0.001f,
                        terrainDrawMaterial.GetFloat("_DetailFarDistance") -
                        terrainDrawMaterial.GetFloat("_DetailNearDistance"));
                    float detailFade = 1f - Mathf.SmoothStep(0f, 1f,
                        Mathf.Clamp01((cameraAltitude - terrainDrawMaterial.GetFloat("_DetailNearDistance")) /
                            detailFadeRange));
                    terrainDrawMaterial.SetFloat(DetailFadeId, detailFade);
                    terrainDrawMaterial.SetMatrix(PlanetObjectToWorldId, planetObjectToWorld);
                    terrainDrawMaterial.SetMatrix(CameraRelativeViewProjectionId,
                        cameraRelativeViewProjection);
                }
                preparedFrame = Application.isPlaying ? Time.frameCount : -1;
            }
            if (terrainPatches.Count == 0) return;

            terrainDrawMaterial.SetVector(CameraRelativeId, relativeCenter);
            var drawBounds = new Bounds(planetPosition,
                    Vector3.one * (2f * (planetRadius + terrainMaxHeight)));
            global::UnityEngine.Graphics.DrawMeshInstancedIndirect(gridMesh, 0, terrainDrawMaterial, drawBounds, indirectArgumentsBuffer,
                      0, null, castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                      receiveShadows, gameObject.layer, camera);
        }

        private void SetCullingCamera()
        {
            cullingCompute.SetVector(FrustumPlane0Id, lodCamera.frustumPlane0);
            cullingCompute.SetVector(FrustumPlane1Id, lodCamera.frustumPlane1);
            cullingCompute.SetVector(FrustumPlane2Id, lodCamera.frustumPlane2);
            cullingCompute.SetVector(FrustumPlane3Id, lodCamera.frustumPlane3);
            cullingCompute.SetVector(FrustumPlane4Id, lodCamera.frustumPlane4);
            cullingCompute.SetVector(FrustumPlane5Id, lodCamera.frustumPlane5);
            cullingCompute.SetVector(HorizonDataId, lodCamera.horizonEnabled
                ? new Vector4(lodCamera.horizonCos, lodCamera.horizonSin, 1f, 0f)
                : Vector4.zero);
            cullingCompute.SetVector(DirectionOnPlanetId, lodCamera.directionOnPlanet);
        }

        private static Vector4 NormalizePlane(Vector4 plane)
        {
            float inverseLength = 1f / Mathf.Sqrt(plane.x * plane.x + plane.y * plane.y + plane.z * plane.z);
            return plane * inverseLength;
        }

        private void RebuildLod()
        {
            terrainPatches.Clear();
            lodLeaves.Clear();
            traversalCount = 0;
            for (int face = 5; face >= 0; face--)
                PushTraversal(new TraversalNode
                {
                    coordinate = new PatchCoordinate { face = face, x = 0, y = 0, size = CoordinateResolution },
                    level = 0
                });
            while (traversalCount > 0)
                ProcessTraversalNode();
            BalanceLeaves();
            BuildTerrainPatches();
        }

        private bool ShouldRebuildLod(Vector3 planetPosition)
        {
            if (!lodTraversalInitialized)
                return true;

            float updateDistance = Mathf.Max(0.01f, lodUpdateDistance);
            if ((lodCamera.position - lastLodTraversalPosition).sqrMagnitude >= updateDistance * updateDistance)
                return true;
            if (Quaternion.Angle(lodCamera.rotation, lastLodTraversalRotation) >= lodUpdateRotationDegrees)
                return true;
            if (planetPosition != lastLodTraversalPlanetPosition ||
                !Mathf.Approximately(planetRadius, lastLodTraversalPlanetRadius) ||
                !Mathf.Approximately(terrainMaxHeight, lastLodTraversalTerrainMaxHeight) ||
                !Mathf.Approximately(screenSpaceErrorPixels, lastLodTraversalScreenSpaceErrorPixels) ||
                maxLod != lastLodTraversalMaxLod)
                return true;
            return lodCamera.orthographic != lastLodTraversalOrthographic ||
                !Mathf.Approximately(lodCamera.orthographicSize, lastLodTraversalOrthographicSize) ||
                !Mathf.Approximately(lodCamera.fieldOfView, lastLodTraversalFieldOfView) ||
                lodCamera.pixelHeight != lastLodTraversalPixelHeight;
        }

        private void CacheLodTraversalState(Vector3 planetPosition)
        {
            lodTraversalInitialized = true;
            lastLodTraversalPosition = lodCamera.position;
            lastLodTraversalRotation = lodCamera.rotation;
            lastLodTraversalPlanetPosition = planetPosition;
            lastLodTraversalPlanetRadius = planetRadius;
            lastLodTraversalTerrainMaxHeight = terrainMaxHeight;
            lastLodTraversalScreenSpaceErrorPixels = screenSpaceErrorPixels;
            lastLodTraversalMaxLod = maxLod;
            lastLodTraversalOrthographic = lodCamera.orthographic;
            lastLodTraversalOrthographicSize = lodCamera.orthographicSize;
            lastLodTraversalFieldOfView = lodCamera.fieldOfView;
            lastLodTraversalPixelHeight = lodCamera.pixelHeight;
        }

        private void ProcessTraversalNode()
        {
            TraversalNode node = lodTraversalStack[--traversalCount];
            PatchCoordinate coordinate = node.coordinate;
            float size = (float)coordinate.size / CoordinateResolution;
            Vector2 min = new Vector2((float)coordinate.x / CoordinateResolution,
                (float)coordinate.y / CoordinateResolution);
            PatchGeometry geometry = GetPatchGeometry(coordinate.face, min, size);
            Vector3 patchCenter = transform.position + geometry.centerDirection * planetRadius;
            // The projected error must shrink with the patch footprint. Do not
            // add the planet's full terrain height here: that is a constant
            // envelope, and would force every patch to split at low thresholds.
            float patchWorldRadius = geometry.normalizedRadius * planetRadius;
            float screenSpaceError = CalculateScreenSpaceError(patchWorldRadius,
                (lodCamera.position - patchCenter).magnitude, lodCamera.orthographic,
                lodCamera.orthographicSize, lodCamera.fieldOfView, lodCamera.pixelHeight);
            bool split = node.level < maxLod && screenSpaceError > screenSpaceErrorPixels;
            if (!split)
            {
                AddLeaf(coordinate, node.level);
                return;
            }
            int half = coordinate.size / 2;
            int childLevel = node.level + 1;
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x + half, y = coordinate.y + half, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x, y = coordinate.y + half, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x + half, y = coordinate.y, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x, y = coordinate.y, size = half }, level = childLevel });
        }

        public static float CalculateScreenSpaceError(float patchWorldRadius, float cameraDistance,
            bool orthographic, float orthographicSize, float fieldOfView, int pixelHeight)
        {
            if (patchWorldRadius <= 0f || pixelHeight <= 0)
                return 0f;

            if (orthographic)
            {
                float orthographicHeight = Mathf.Max(0.0001f, orthographicSize * 2f);
                return patchWorldRadius * 2f / orthographicHeight * pixelHeight;
            }

            float angularDiameter = 2f * Mathf.Atan2(patchWorldRadius, Mathf.Max(0.0001f, cameraDistance));
            float verticalFieldOfView = Mathf.Max(0.0001f, fieldOfView * Mathf.Deg2Rad);
            return angularDiameter / verticalFieldOfView * pixelHeight;
        }

        private void PushTraversal(TraversalNode node)
        {
            if (traversalCount == lodTraversalStack.Length)
                Array.Resize(ref lodTraversalStack, lodTraversalStack.Length * 2);
            lodTraversalStack[traversalCount++] = node;
        }

        private void AddLeaf(PatchCoordinate coordinate, int level)
        {
            PatchKey key = new PatchKey
            {
                face = coordinate.face,
                level = level,
                x = coordinate.x,
                y = coordinate.y
            };
            lodLeaves[key] = new LeafPatch { coordinate = coordinate, level = level };
        }

        private void BalanceLeaves()
        {
            // Fine leaves identify every coarse neighbor they touch. Splitting
            // those coarse leaves repeatedly converges to a 2:1 balanced tree,
            // including across cube-face seams.
            while (true)
            {
                balanceSplitKeys.Clear();
                foreach (KeyValuePair<PatchKey, LeafPatch> pair in lodLeaves)
                {
                    LeafPatch leaf = pair.Value;
                    for (int edge = 0; edge < 4; edge++)
                    {
                        LeafPatch neighbor;
                        PatchKey neighborKey;
                        if (TryGetNeighbor(leaf, edge, out neighborKey, out neighbor) &&
                            neighbor.level < leaf.level - 1)
                            balanceSplitKeys.Add(neighborKey);
                    }
                }

                if (balanceSplitKeys.Count == 0)
                    return;

                foreach (PatchKey key in balanceSplitKeys)
                {
                    LeafPatch leaf;
                    if (!lodLeaves.TryGetValue(key, out leaf))
                        continue;
                    lodLeaves.Remove(key);
                    int half = leaf.coordinate.size / 2;
                    int childLevel = leaf.level + 1;
                    AddLeaf(new PatchCoordinate { face = key.face, x = key.x, y = key.y, size = half }, childLevel);
                    AddLeaf(new PatchCoordinate { face = key.face, x = key.x + half, y = key.y, size = half }, childLevel);
                    AddLeaf(new PatchCoordinate { face = key.face, x = key.x, y = key.y + half, size = half }, childLevel);
                    AddLeaf(new PatchCoordinate { face = key.face, x = key.x + half, y = key.y + half, size = half }, childLevel);
                }
            }
        }

        private void BuildTerrainPatches()
        {
            foreach (KeyValuePair<PatchKey, LeafPatch> pair in lodLeaves)
            {
                LeafPatch leaf = pair.Value;
                PatchCoordinate coordinate = leaf.coordinate;
                float size = (float)coordinate.size / CoordinateResolution;
                Vector2 min = new Vector2((float)coordinate.x / CoordinateResolution,
                    (float)coordinate.y / CoordinateResolution);
                PatchGeometry geometry = GetPatchGeometry(coordinate.face, min, size);
                int edgeMask = 0;
                for (int edge = 0; edge < 4; edge++)
                {
                    LeafPatch neighbor;
                    PatchKey neighborKey;
                    if (TryGetNeighbor(leaf, edge, out neighborKey, out neighbor) &&
                        neighbor.level < leaf.level)
                        edgeMask |= EdgeBit(edge);
                }

                Vector4 bounds = new Vector4(min.x, min.y, min.x + size, min.y + size);
                terrainPatches.Add(new TerrainPatch
                {
                    faceLevel = new Vector4(coordinate.face, leaf.level, edgeMask, 1f),
                    uvBounds = bounds,
                    centerRadius = new Vector4(geometry.centerDirection.x * planetRadius,
                        geometry.centerDirection.y * planetRadius,
                        geometry.centerDirection.z * planetRadius,
                        geometry.normalizedRadius * planetRadius),
                    tileData = Vector4.zero
                });
            }
        }

        private void PrepareVisibleTerrainTiles()
        {
            if (!terrainTilesReady || terrainPatches.Count == 0) return;

            // First bind every visible patch to an already baked ancestor. Only
            // after that do we reserve cache slots for new leaves, so an LRU
            // replacement can never invalidate a patch submitted this frame.
            visiblePatchKeys.Clear();
            protectedTileSlots.Clear();
            pendingTileBakes.Clear();
            for (int i = 0; i < terrainPatches.Count; i++)
            {
                TerrainPatch patch = terrainPatches[i];
                PatchKey patchKey = GetPatchKey(patch);
                PatchKey sampledKey = patchKey;
                int slot;
                if (!tileSlotsByPatch.TryGetValue(patchKey, out slot))
                    slot = FindResidentAncestor(ref sampledKey);

                patch.tileData.x = slot;
                patch.tileData.y = sampledKey.level;
                patch.tileData.z = (float)sampledKey.x / CoordinateResolution;
                patch.tileData.w = (float)sampledKey.y / CoordinateResolution;
                terrainPatches[i] = patch;
                visiblePatchKeys.Add(patchKey);
                protectedTileSlots.Add(slot);
                tileLastUsed[slot] = ++nextTileUse;
            }

            foreach (PatchKey patchKey in visiblePatchKeys)
            {
                if (tileSlotsByPatch.ContainsKey(patchKey) ||
                    pendingTileBakes.Count == MaxTileBakesPerFrame)
                    continue;

                int slot;
                if (!TryGetEvictableTileSlot(out slot))
                    break;

                ReserveTileSlot(patchKey, slot);
                pendingTileBakes.Add(new TileRequest
                {
                    face = (uint)patchKey.face,
                    level = (uint)patchKey.level,
                    x = (uint)patchKey.x,
                    y = (uint)patchKey.y,
                    slot = (uint)slot
                });
            }

            BakePendingTerrainTiles();
        }

        private static PatchKey GetPatchKey(TerrainPatch patch)
        {
            return new PatchKey
            {
                face = (int)patch.faceLevel.x,
                level = (int)patch.faceLevel.y,
                x = Mathf.RoundToInt(patch.uvBounds.x * CoordinateResolution),
                y = Mathf.RoundToInt(patch.uvBounds.y * CoordinateResolution)
            };
        }

        private int FindResidentAncestor(ref PatchKey key)
        {
            while (true)
            {
                int slot;
                if (tileSlotsByPatch.TryGetValue(key, out slot)) return slot;
                if (key.level == 0) return 0;
                key.level--;
                int parentSize = CoordinateResolution >> key.level;
                key.x = key.x / parentSize * parentSize;
                key.y = key.y / parentSize * parentSize;
            }
        }

        private bool TryGetEvictableTileSlot(out int slot)
        {
            slot = -1;
            int oldest = int.MaxValue;
            for (int i = TerrainTilePool.CubeFaceCount; i < TileCacheCapacity; i++)
            {
                if (protectedTileSlots.Contains(i)) continue;
                if (tileLastUsed[i] < oldest)
                {
                    oldest = tileLastUsed[i];
                    slot = i;
                }
            }
            return slot >= 0;
        }

        private void ReserveTileSlot(PatchKey key, int slot)
        {
            tileSlotsByPatch.Remove(patchByTileSlot[slot]);
            patchByTileSlot[slot] = key;
            tileSlotsByPatch[key] = slot;
            tileLastUsed[slot] = ++nextTileUse;
        }

        private void UpdateGeomorphWeights(Vector3 planetPosition)
        {
            float threshold = Mathf.Max(0.01f, screenSpaceErrorPixels);
            bool orthographic = lodCamera.orthographic;
            float orthographicErrorScale = orthographic
                ? lodCamera.pixelHeight / Mathf.Max(0.0001f, lodCamera.orthographicSize * 2f)
                : 0f;
            // centerRadius is stored relative to the planet, so avoid rebuilding
            // a world-space center for every patch on perspective cameras.
            Vector3 cameraRelativePosition = lodCamera.position - planetPosition;
            for (int i = 0; i < terrainPatches.Count; i++)
            {
                TerrainPatch patch = terrainPatches[i];
                float geomorph = 1f;
                if (patch.faceLevel.y > 0f && patch.centerRadius.w > 0f)
                {
                    // Orthographic screen-space error is independent of camera
                    // distance. Skipping the per-patch center/magnitude work is
                    // significant for editor and map cameras with many patches.
                    float error = orthographic
                        ? patch.centerRadius.w * 2f * orthographicErrorScale
                        : CalculateScreenSpaceError(patch.centerRadius.w,
                            (cameraRelativePosition - new Vector3(patch.centerRadius.x,
                                patch.centerRadius.y, patch.centerRadius.z)).magnitude,
                            false, lodCamera.orthographicSize, lodCamera.fieldOfView,
                            lodCamera.pixelHeight);
                    geomorph = Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(threshold * 0.5f, threshold, error));
                }
                patch.faceLevel.w = geomorph;
                terrainPatches[i] = patch;
            }
        }

        private static int EdgeBit(int edge)
        {
            switch (edge)
            {
                case 0: return LeftCoarserBit;
                case 1: return RightCoarserBit;
                case 2: return BottomCoarserBit;
                default: return TopCoarserBit;
            }
        }

        private bool TryGetNeighbor(LeafPatch leaf, int edge, out PatchKey neighborKey,
            out LeafPatch neighbor)
        {
            int face;
            int pointX;
            int pointY;
            GetNeighborSample(leaf.coordinate, edge, out face, out pointX, out pointY);
            // Both callers use this lookup only to detect a coarser neighbor:
            // BalanceLeaves needs one at least two levels coarser, while
            // BuildTerrainPatches needs one level coarser for the stitch mask.
            // Searching finer levels here only adds hash lookups and can never
            // affect either result.
            for (int level = leaf.level - 1; level >= 0; level--)
            {
                int size = CoordinateResolution >> level;
                PatchKey key = new PatchKey
                {
                    face = face,
                    level = level,
                    x = pointX / size * size,
                    y = pointY / size * size
                };
                if (lodLeaves.TryGetValue(key, out neighbor))
                {
                    neighborKey = key;
                    return true;
                }
            }

            neighborKey = default(PatchKey);
            neighbor = default(LeafPatch);
            return false;
        }

        private static void GetNeighborSample(PatchCoordinate coordinate, int edge, out int face,
            out int pointX, out int pointY)
        {
            int max = CoordinateResolution;
            int midX = coordinate.x + coordinate.size / 2;
            int midY = coordinate.y + coordinate.size / 2;
            face = coordinate.face;
            if (edge == 0 && coordinate.x > 0)
            {
                pointX = coordinate.x - 1; pointY = midY; return;
            }
            if (edge == 1 && coordinate.x + coordinate.size < max)
            {
                pointX = coordinate.x + coordinate.size; pointY = midY; return;
            }
            if (edge == 2 && coordinate.y > 0)
            {
                pointX = midX; pointY = coordinate.y - 1; return;
            }
            if (edge == 3 && coordinate.y + coordinate.size < max)
            {
                pointX = midX; pointY = coordinate.y + coordinate.size; return;
            }

            double u = edge == 0 ? 0.0 : edge == 1 ? max : midX;
            double v = edge == 2 ? 0.0 : edge == 3 ? max : midY;
            double p = u * 2.0 - max;
            double q = v * 2.0 - max;
            double cubeX;
            double cubeY;
            double cubeZ;
            FaceToCube(coordinate.face, p, q, max, out cubeX, out cubeY, out cubeZ);
            face = AdjacentFace(coordinate.face, edge);
            double neighborU;
            double neighborV;
            CubeToFace(face, cubeX, cubeY, cubeZ, max, out neighborU, out neighborV);
            pointX = Mathf.Clamp((int)Math.Floor(neighborU), 0, max - 1);
            pointY = Mathf.Clamp((int)Math.Floor(neighborV), 0, max - 1);
        }

        private static int AdjacentFace(int face, int edge)
        {
            switch (face)
            {
                case 0: return edge == 0 ? 4 : edge == 1 ? 5 : edge == 2 ? 3 : 2;
                case 1: return edge == 0 ? 5 : edge == 1 ? 4 : edge == 2 ? 3 : 2;
                case 2: return edge == 0 ? 1 : edge == 1 ? 0 : edge == 2 ? 4 : 5;
                case 3: return edge == 0 ? 1 : edge == 1 ? 0 : edge == 2 ? 5 : 4;
                case 4: return edge == 0 ? 1 : edge == 1 ? 0 : edge == 2 ? 3 : 2;
                default: return edge == 0 ? 0 : edge == 1 ? 1 : edge == 2 ? 3 : 2;
            }
        }

        private static void FaceToCube(int face, double p, double q, double max,
            out double x, out double y, out double z)
        {
            switch (face)
            {
                case 0: x = max; y = q; z = -p; return;
                case 1: x = -max; y = q; z = p; return;
                case 2: x = p; y = max; z = -q; return;
                case 3: x = p; y = -max; z = q; return;
                case 4: x = p; y = q; z = max; return;
                default: x = -p; y = q; z = -max; return;
            }
        }

        private static void CubeToFace(int face, double x, double y, double z, double max,
            out double u, out double v)
        {
            switch (face)
            {
                case 0: u = (max - z) * 0.5; v = (y + max) * 0.5; return;
                case 1: u = (z + max) * 0.5; v = (y + max) * 0.5; return;
                case 2: u = (x + max) * 0.5; v = (max - z) * 0.5; return;
                case 3: u = (x + max) * 0.5; v = (z + max) * 0.5; return;
                case 4: u = (x + max) * 0.5; v = (y + max) * 0.5; return;
                default: u = (max - x) * 0.5; v = (y + max) * 0.5; return;
            }
        }

        private static PatchGeometry GetPatchGeometry(int face, Vector2 min, float size)
        {
            PatchGeometry geometry = new PatchGeometry
            {
                centerDirection = CubeToSphere(face, min + Vector2.one * (size * 0.5f))
            };
            geometry.normalizedRadius = PatchRadius(face, min, size, geometry.centerDirection);
            return geometry;
        }

        private static Vector3 CubeToSphere(int face, Vector2 uv)
        {
            Vector2 p = uv * 2f - Vector2.one;
            switch (face)
            {
                case 0: return new Vector3(1f, p.y, -p.x).normalized;
                case 1: return new Vector3(-1f, p.y, p.x).normalized;
                case 2: return new Vector3(p.x, 1f, -p.y).normalized;
                case 3: return new Vector3(p.x, -1f, p.y).normalized;
                case 4: return new Vector3(p.x, p.y, 1f).normalized;
                default: return new Vector3(-p.x, p.y, -1f).normalized;
            }
        }

        private bool EnsureBuffers(int count)
        {
            if (patchInputBuffer != null && patchInputBuffer.count >= count) return false;
            ReleasePatchBuffers();
            int capacity = Mathf.NextPowerOfTwo(count);
            patchInputBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Structured);
            visiblePatchBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Append);
            visiblePatchBuffer.SetCounterValue(0);
            terrainDrawMaterial.SetBuffer(PatchBufferId, visiblePatchBuffer);
            BindCullingBuffers();
            return true;
        }

        private void BindCullingBuffers()
        {
            if (patchInputBuffer != null) cullingCompute.SetBuffer(cullKernel, "_InputPatches", patchInputBuffer);
            if (visiblePatchBuffer != null)
            {
                cullingCompute.SetBuffer(cullKernel, "_VisiblePatches", visiblePatchBuffer);
            }
        }

        private Mesh BuildGridMesh()
        {
            var mesh = new Mesh { name = "Planet Reusable Grid" };
            int vertexCount = GridResolution * GridResolution;
            var vertices = new Vector3[vertexCount];
            var uv = new Vector2[vertexCount];
            int mainIndexCount = (GridResolution - 1) * (GridResolution - 1) * 6;
            int[] indices = new int[mainIndexCount];
            for (int y = 0; y < GridResolution; y++) for (int x = 0; x < GridResolution; x++)
            {
                int i = y * GridResolution + x;
                uv[i] = new Vector2((float)x / (GridResolution - 1), (float)y / (GridResolution - 1));
                vertices[i] = new Vector3(uv[i].x, uv[i].y, 0f);
            }
            int k = 0;
            for (int y = 0; y < GridResolution - 1; y++) for (int x = 0; x < GridResolution - 1; x++)
            // Unity treats clockwise triangles as front-facing. Reverse the grid
            // winding so the six cube-face mappings render from outside the sphere.
            { int i = y * GridResolution + x; indices[k++] = i; indices[k++] = i + 1; indices[k++] = i + GridResolution; indices[k++] = i + 1; indices[k++] = i + GridResolution + 1; indices[k++] = i + GridResolution; }
            mesh.vertices = vertices; mesh.uv = uv; mesh.SetIndices(indices, MeshTopology.Triangles, 0); mesh.UploadMeshData(true); return mesh;
        }

        private void BeginTerrainGeneration()
        {
            int resolution = GetTerrainResolution();
            terrainMipCount = Mathf.Max(1, MipCount(resolution) - 1);
            terrainTilePool.Create(resolution, TileCacheCapacity);
            terrainMinMaxPyramid = CreateArrayTexture(resolution,
                TileCacheCapacity, FilterMode.Point, "Planet Terrain Min-Max Pyramid");
            terrainBakeCompute.SetInt("_Resolution", resolution);
            activeTerrainNoise = terrainNoise;
            terrainBakeCompute.SetVector("_NoiseParams", activeTerrainNoise);
        }

        private IEnumerator GenerateTerrainResourcesAsync()
        {
            tileSlotsByPatch.Clear();
            visiblePatchKeys.Clear();
            protectedTileSlots.Clear();
            pendingTileBakes.Clear();
            Array.Clear(tileLastUsed, 0, tileLastUsed.Length);
            for (uint face = 0; face < TerrainTilePool.CubeFaceCount; face++)
            {
                PatchKey key = new PatchKey { face = (int)face, level = 0, x = 0, y = 0 };
                tileSlotsByPatch[key] = (int)face;
                patchByTileSlot[face] = key;
                tileLastUsed[face] = ++nextTileUse;
                pendingTileBakes.Add(new TileRequest { face = face, slot = face });
            }
            BakePendingTerrainTiles();
            yield return null;

            terrainTilesReady = true;
            initialized = true;
            terrainGenerationRoutine = null;
        }

        private void BakePendingTerrainTiles()
        {
            if (pendingTileBakes.Count == 0) return;

            EnsureTileRequestBuffer(pendingTileBakes.Count);
            tileRequestBuffer.SetData(pendingTileBakes);
            int resolution = GetTerrainResolution();
            terrainBakeCompute.SetInt("_TileRequestCount", pendingTileBakes.Count);
            terrainBakeCompute.SetInt("_Resolution", resolution);
            terrainBakeCompute.SetBuffer(generateTilePoolKernel, "_TileRequests", tileRequestBuffer);
            terrainBakeCompute.SetTexture(generateTilePoolKernel, "_TilePool", terrainTilePool.Texture);
            terrainBakeCompute.Dispatch(generateTilePoolKernel, Groups(resolution), Groups(resolution),
                pendingTileBakes.Count);

            // The terrain shader can immediately sample every mip after this
            // command sequence; the min/max hierarchy follows the same source.
            for (int mip = 1, size = resolution >> 1; mip < MipCount(resolution); mip++, size >>= 1)
            {
                terrainBakeCompute.SetInt("_Resolution", size);
                terrainBakeCompute.SetBuffer(reduceTilePoolMipKernel, "_TileRequests", tileRequestBuffer);
                terrainBakeCompute.SetTexture(reduceTilePoolMipKernel, "_TilePoolSource", terrainTilePool.Texture, mip - 1);
                terrainBakeCompute.SetTexture(reduceTilePoolMipKernel, "_TilePool", terrainTilePool.Texture, mip);
                terrainBakeCompute.Dispatch(reduceTilePoolMipKernel, Groups(size), Groups(size),
                    pendingTileBakes.Count);
            }
            terrainBakeCompute.SetBuffer(generateMinMaxBaseKernel, "_TileRequests", tileRequestBuffer);
            terrainBakeCompute.SetTexture(generateMinMaxBaseKernel, "_TilePoolSource", terrainTilePool.Texture);
            terrainBakeCompute.SetTexture(generateMinMaxBaseKernel, "_MinMaxPyramid", terrainMinMaxPyramid);
            terrainBakeCompute.Dispatch(generateMinMaxBaseKernel, Groups(resolution), Groups(resolution),
                pendingTileBakes.Count);

            for (int mip = 1, size = resolution >> 1; mip < MipCount(resolution); mip++, size >>= 1)
            {
                terrainBakeCompute.SetInt("_Resolution", size);
                terrainBakeCompute.SetBuffer(reduceMinMaxKernel, "_TileRequests", tileRequestBuffer);
                terrainBakeCompute.SetTexture(reduceMinMaxKernel, "_MinMaxSource", terrainMinMaxPyramid, mip - 1);
                terrainBakeCompute.SetTexture(reduceMinMaxKernel, "_MinMaxPyramid", terrainMinMaxPyramid, mip);
                terrainBakeCompute.Dispatch(reduceMinMaxKernel, Groups(size), Groups(size),
                    pendingTileBakes.Count);
            }
        }

        private void EnsureTileRequestBuffer(int requestCount)
        {
            if (tileRequestBuffer != null && tileRequestBuffer.count >= requestCount) return;
            if (tileRequestBuffer != null) tileRequestBuffer.Release();
            tileRequestBuffer = new ComputeBuffer(Mathf.NextPowerOfTwo(requestCount),
                TileRequestStride, ComputeBufferType.Structured);
        }

        private int GetTerrainResolution()
        {
            return Mathf.ClosestPowerOfTwo(Mathf.Clamp(terrainTileResolution, 32, 512));
        }

        private static int Groups(int size)
        {
            return (size + 7) / 8;
        }

        private static int MipCount(int size)
        {
            int count = 1;
            while (size > 1) { size >>= 1; count++; }
            return count;
        }

        private static RenderTexture CreateArrayTexture(int size, int slices, FilterMode filter,
            string name)
        {
            var texture = new RenderTexture(size, size, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                name = name,
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = slices,
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true,
                filterMode = filter,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.Create();
            return texture;
        }

        private static float PatchRadius(int face, Vector2 min, float size, Vector3 centerDirection)
        {
            Vector2 max = min + Vector2.one * size;
            float radiusSquared = 0f;
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(min.x, min.y))).sqrMagnitude);
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(max.x, min.y))).sqrMagnitude);
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(min.x, max.y))).sqrMagnitude);
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(max.x, max.y))).sqrMagnitude);
            return Mathf.Sqrt(radiusSquared);
        }

        private void ReleaseTerrainResources()
        {
            terrainTilePool.Release();
            if (terrainMinMaxPyramid != null)
            {
                terrainMinMaxPyramid.Release();
                DestroyImmediate(terrainMinMaxPyramid);
                terrainMinMaxPyramid = null;
            }
        }

        private void ReleasePatchBuffers()
        {
            if (patchInputBuffer != null) { patchInputBuffer.Release(); patchInputBuffer = null; }
            if (visiblePatchBuffer != null) { visiblePatchBuffer.Release(); visiblePatchBuffer = null; }
        }
        private void ReleaseBuffers()
        {
            ReleasePatchBuffers();
            if (tileRequestBuffer != null) { tileRequestBuffer.Release(); tileRequestBuffer = null; }
            if (indirectArgumentsBuffer != null) { indirectArgumentsBuffer.Release(); indirectArgumentsBuffer = null; }
        }
    }
}
