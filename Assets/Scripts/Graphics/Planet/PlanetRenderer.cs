using System;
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
            // x = face, y = current LOD, z = coarser-neighbor edge mask.
            public Vector4 faceLevel;
            public Vector4 uvBounds;
            public Vector4 centerRadius;
            // y/z = horizon-culling angle, w = culling radius. x is reserved.
            public Vector4 cullingData;
            public Vector4 interiorCurrent;
            public Vector4 interiorPrevious;
            public Vector4 edgeLeft;
            public Vector4 edgeRight;
            public Vector4 edgeBottom;
            public Vector4 edgeTop;
        }

        private struct TileRequest
        {
            public uint face, level, x, y, slot;
        }

        private sealed class BakeJob
        {
            public PatchKey key;
            public int slot;
            public int stage;
            public int mip;
            public int row;
            public float priority;
        }

        private struct TransitionState
        {
            public PatchKey previous;
            public float startedAt;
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
            public PatchGeometry geometry;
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
            public float perspectiveDistanceFactorSquared;
            public float orthographicPixelsPerWorldUnitSquared;

            public LodCameraData(Camera camera, Vector3 planetPosition, float horizonRadius,
                float screenSpaceErrorPixels)
            {
                position = camera.transform.position;
                rotation = camera.transform.rotation;
                orthographic = camera.orthographic;
                orthographicSize = camera.orthographicSize;
                fieldOfView = camera.fieldOfView;
                pixelHeight = camera.pixelHeight;
                perspectiveDistanceFactorSquared = 0f;
                orthographicPixelsPerWorldUnitSquared = 0f;
                float safePixelHeight = Mathf.Max(1f, pixelHeight);
                if (pixelHeight > 0 && orthographic)
                {
                    float orthographicHeight = Mathf.Max(0.0001f, orthographicSize * 2f);
                    float pixelsPerWorldUnit = pixelHeight / orthographicHeight;
                    orthographicPixelsPerWorldUnitSquared = pixelsPerWorldUnit * pixelsPerWorldUnit;
                }
                else if (pixelHeight > 0)
                {
                    float verticalFieldOfView = Mathf.Max(0.0001f, fieldOfView * Mathf.Deg2Rad);
                    float angularError = Mathf.Max(0.0001f, screenSpaceErrorPixels) *
                        verticalFieldOfView / (2f * safePixelHeight);
                    angularError = Mathf.Min(angularError, Mathf.PI * 0.5f - 0.0001f);
                    float inverseTangent = 1f / Mathf.Tan(angularError);
                    perspectiveDistanceFactorSquared = inverseTangent * inverseTangent;
                }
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
            public float normalizedRadiusSquared;
        }

        private struct TraversalNode
        {
            public PatchCoordinate coordinate;
            public int level;
        }

        private struct CullingState : IEquatable<CullingState>
        {
            public Vector4 frustumPlane0;
            public Vector4 frustumPlane1;
            public Vector4 frustumPlane2;
            public Vector4 frustumPlane3;
            public Vector4 frustumPlane4;
            public Vector4 frustumPlane5;
            public Vector4 horizonData;
            public Vector4 directionOnPlanet;
            public Vector4 horizonPaddingSinCos;
            public Vector3 planetPosition;
            public float planetRadius;
            public float maxHeight;
            public float cullingPadding;
            public int patchCount;

            public bool Equals(CullingState other)
            {
                return frustumPlane0.Equals(other.frustumPlane0) &&
                    frustumPlane1.Equals(other.frustumPlane1) &&
                    frustumPlane2.Equals(other.frustumPlane2) &&
                    frustumPlane3.Equals(other.frustumPlane3) &&
                    frustumPlane4.Equals(other.frustumPlane4) &&
                    frustumPlane5.Equals(other.frustumPlane5) &&
                    horizonData.Equals(other.horizonData) &&
                    directionOnPlanet.Equals(other.directionOnPlanet) &&
                    horizonPaddingSinCos.Equals(other.horizonPaddingSinCos) &&
                    planetPosition.Equals(other.planetPosition) &&
                    planetRadius.Equals(other.planetRadius) &&
                    maxHeight.Equals(other.maxHeight) &&
                    cullingPadding.Equals(other.cullingPadding) &&
                    patchCount == other.patchCount;
            }
        }

        // Use enough vertices for the displaced procedural surface to read as
        // continuous at close range. The shader's parent-triangle math must
        // match the number of cells per side.
        private const int GridResolution = 33;
        // Ten float4 values; keep this in sync with both GPU patch structs.
        private const int PatchStride = 160;
        private const int TileRequestStride = 20;
        private const int RootPageCount = 6;
        private const int GeometryResolution = 33;
        private const int BakeVersion = 2;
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
        private static readonly int NoiseParamsId = Shader.PropertyToID("_NoiseParams");
        private static readonly int TerrainSurfacePoolId = Shader.PropertyToID("_TerrainSurfacePool");
        private static readonly int TerrainGeometryPoolId = Shader.PropertyToID("_TerrainGeometryPool");
        private static readonly int TerrainInteriorResolutionId = Shader.PropertyToID("_TerrainInteriorResolution");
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
        [Header("Terrain Baking")]
        [FormerlySerializedAs("terrainHeightmapResolution")]
        [Min(32)][Max(512)][SerializeField] private int terrainTileResolution = 512;
        [Min(RootPageCount)][SerializeField] private int terrainCacheCapacity = 256;
        [Min(1)][SerializeField] private int terrainBakeTexelBudget = 524288;
        [Min(0f)][SerializeField] private float residencyTransitionDuration = 0.2f;
        [Header("LOD")]
        [FormerlySerializedAs("maximumLod")][Min(0)][Max(30)][SerializeField] private int maxLod = 8;
        [Tooltip("Smallest target terrain cell size in world units. This radius-aware cap prevents wasteful subdivision on an Earth-scale planet.")]
        [Min(0.01f)][SerializeField] private float minimumTerrainCellSize = 1f;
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
        private RenderTexture terrainSurfacePool;
        private RenderTexture terrainGeometryPool;
        private Mesh gridMesh;
        private Material terrainDrawMaterial;
        private int cullKernel;
        private int bakeSurfaceKernel;
        private int bakeGeometryKernel;
        private int reduceSurfaceKernel;
        private bool initialized;
        private bool isRendering;
        private bool cullingCacheValid;
        private CullingState lastCullingState;
        private bool cullingBoundsValid;
        private float lastCullingBoundsMaxHeight;
        private float lastCullingBoundsPadding;
        private int preparedFrame = -1;
        private bool lodTraversalInitialized;
        private Vector3 lastLodTraversalPosition;
        private Quaternion lastLodTraversalRotation;
        private Vector3 lastLodTraversalPlanetPosition;
        private float lastLodTraversalPlanetRadius;
        private float lastLodTraversalTerrainMaxHeight;
        private float lastLodTraversalScreenSpaceErrorPixels;
        private int lastLodTraversalMaxLod;
        private int effectiveMaxLod;
        private bool lastLodTraversalOrthographic;
        private float lastLodTraversalOrthographicSize;
        private float lastLodTraversalFieldOfView;
        private int lastLodTraversalPixelHeight;
        private readonly uint[] indirectArguments = new uint[5];
        private Camera cachedDefaultRenderCamera;
        private int cachedDefaultRenderCameraFrame = -1;
        private bool terrainMaterialStateInitialized;
        private float lastMaterialPlanetRadius;
        private float lastMaterialMaxHeight;
        private Vector4 lastMaterialNoise;
        private readonly Dictionary<PatchKey, int> residentSlots = new Dictionary<PatchKey, int>();
        private readonly Dictionary<PatchKey, BakeJob> queuedJobs = new Dictionary<PatchKey, BakeJob>();
        private readonly Dictionary<PatchKey, TransitionState> transitions = new Dictionary<PatchKey, TransitionState>();
        private readonly HashSet<int> protectedSlots = new HashSet<int>();
        private PatchKey[] slotKeys;
        private int[] slotLastUsed;
        private bool[] slotAssigned;
        private BakeJob activeBakeJob;
        private int nextUseStamp;
        private int bakeFingerprint;
        private bool rootsReady;
        private bool residencyDirty;
        private int residentRootCount;
        private int evictionCount;
        private int maximumAncestorFallbackDepth;
        private int texelsDispatchedThisFrame;

        public int QueuedBakeJobs { get { return queuedJobs.Count + (activeBakeJob != null ? 1 : 0); } }
        public int ResidentPages { get { return residentSlots.Count; } }
        public int ProtectedPages { get { return protectedSlots.Count; } }
        public int Evictions { get { return evictionCount; } }
        public int AncestorFallbackDepth { get { return maximumAncestorFallbackDepth; } }
        public int TexelsDispatchedThisFrame { get { return texelsDispatchedThisFrame; } }
        public bool RootTilesReady { get { return rootsReady; } }

        private void OnEnable()
        {
            // Planet rendering is restricted to Game cameras below, so there
            // is no useful editor preview that justifies allocating the full
            // runtime rendering resources while editing a scene.
            if (!Application.isPlaying) return;
            Initialize();
            Camera.onPreCull += RenderForCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= RenderForCamera;
            ReleaseBuffers();
            if (gridMesh != null) DestroyImmediate(gridMesh);
            if (terrainDrawMaterial != null) DestroyImmediate(terrainDrawMaterial);
            gridMesh = null;
            terrainDrawMaterial = null;
            initialized = false;
            terrainPatches.Clear();
            lodLeaves.Clear();
            balanceSplitKeys.Clear();
            traversalCount = 0;
            preparedFrame = -1;
            cullingCacheValid = false;
            cullingBoundsValid = false;
            lodTraversalInitialized = false;
            cachedDefaultRenderCamera = null;
            cachedDefaultRenderCameraFrame = -1;
            terrainMaterialStateInitialized = false;
            residentSlots.Clear();
            queuedJobs.Clear();
            transitions.Clear();
            protectedSlots.Clear();
            activeBakeJob = null;
            rootsReady = false;
        }

        private void OnDrawGizmosSelected()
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
            if (initialized || cullingCompute == null || terrainBakeCompute == null ||
                terrainSurfaceMaterial == null) return;
            if (!SystemInfo.supportsComputeShaders) return;
            cullKernel = cullingCompute.FindKernel("CullTerrainPatches");
            bakeSurfaceKernel = terrainBakeCompute.FindKernel("BakeSurfaceRows");
            bakeGeometryKernel = terrainBakeCompute.FindKernel("BakeGeometryRows");
            reduceSurfaceKernel = terrainBakeCompute.FindKernel("ReduceSurfaceMip");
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
            CreateTerrainResources();
            InvalidateTerrainPages();
            initialized = true;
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
                ValidateBakeFingerprint();
                ProcessBakeBudget();
                if (!rootsReady)
                {
                    preparedFrame = Application.isPlaying ? Time.frameCount : -1;
                    return;
                }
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
                    Mathf.Max(1f, planetRadius - terrainMaxHeight), screenSpaceErrorPixels);
                effectiveMaxLod = CalculateEffectiveMaxLod();
                bool rebuildLod = ShouldRebuildLod(planetPosition);
                if (rebuildLod)
                {
                    RebuildLod();
                    CacheLodTraversalState(planetPosition);
                    cullingBoundsValid = false;
                }
                QueueVisibleTerrainTiles(planetPosition);
                bool residencyRebuilt = UpdatePatchResidency();
                // Geomorph weights depend on the same camera/planet state that
                // drives the LOD traversal. Reusing them between traversal
                // updates avoids a full patch walk (including distance and
                // screen-space calculations) on every rendered frame while the camera
                // is stationary or moving within the configured thresholds.
                bool buffersRebuilt = EnsureBuffers(Mathf.Max(1, terrainPatches.Count));
                bool cullingBoundsRebuilt = UpdateCullingBounds();
                if (rebuildLod || buffersRebuilt || cullingBoundsRebuilt || residencyRebuilt)
                    cullingCacheValid = false;
                if (terrainPatches.Count > 0)
                {
                    // Patch records are immutable between LOD rebuilds. Avoid
                    // uploading the complete patch array every frame; culling
                    // still runs every frame with the current camera planes.
                    if (rebuildLod || buffersRebuilt || cullingBoundsRebuilt || residencyRebuilt)
                        patchInputBuffer.SetData(terrainPatches);
                    // Culling is prepared once for the authoritative game
                    // camera each frame. Reuse the previous append buffer when
                    // every input is unchanged; the indirect draw does not
                    // consume its counter, so the cached result remains valid.
                    int dispatchGroups = (terrainPatches.Count + 63) / 64;
                    float cameraAltitude = Mathf.Max(0f,
                        (lodCamera.position - planetPosition).magnitude - planetRadius);
                    float horizonPaddingDegrees = cameraAltitude < horizonPaddingSwitchAltitude
                        ? nearHorizonPaddingDegrees
                        : farHorizonPaddingDegrees;
                    float paddingRadians = horizonPaddingDegrees * Mathf.Deg2Rad;
                    Vector4 horizonPaddingSinCos =
                        new Vector4(Mathf.Cos(paddingRadians), Mathf.Sin(paddingRadians), 0f, 0f);
                    CullingState cullingState = new CullingState
                    {
                        frustumPlane0 = lodCamera.frustumPlane0,
                        frustumPlane1 = lodCamera.frustumPlane1,
                        frustumPlane2 = lodCamera.frustumPlane2,
                        frustumPlane3 = lodCamera.frustumPlane3,
                        frustumPlane4 = lodCamera.frustumPlane4,
                        frustumPlane5 = lodCamera.frustumPlane5,
                        horizonData = lodCamera.horizonEnabled
                            ? new Vector4(lodCamera.horizonCos, lodCamera.horizonSin, 1f, 0f)
                            : Vector4.zero,
                        directionOnPlanet = lodCamera.directionOnPlanet,
                        horizonPaddingSinCos = horizonPaddingSinCos,
                        planetPosition = planetPosition,
                        planetRadius = planetRadius,
                        maxHeight = terrainMaxHeight,
                        cullingPadding = visibilityPadding,
                        patchCount = terrainPatches.Count
                    };
                    if (!cullingCacheValid || !cullingState.Equals(lastCullingState))
                    {
                        SetCullingCamera();
                        cullingCompute.SetInt(PatchCountId, terrainPatches.Count);
                        cullingCompute.SetFloat(PlanetRadiusId, planetRadius);
                        // Include the full terrain envelope so elevated terrain cannot pop at the horizon.
                        cullingCompute.SetFloat(MaxHeightId, terrainMaxHeight);
                        cullingCompute.SetFloat(CullingPaddingId, visibilityPadding);
                        cullingCompute.SetVector(HorizonPaddingSinCosId, horizonPaddingSinCos);
                        visiblePatchBuffer.SetCounterValue(0);
                        cullingCompute.Dispatch(cullKernel, dispatchGroups, 1, 1);
                        ComputeBuffer.CopyCount(visiblePatchBuffer, indirectArgumentsBuffer, sizeof(uint));
                        lastCullingState = cullingState;
                        cullingCacheValid = true;
                    }

                    UpdateTerrainMaterialState();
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

        private void UpdateTerrainMaterialState()
        {
            if (terrainMaterialStateInitialized &&
                Mathf.Approximately(lastMaterialPlanetRadius, planetRadius) &&
                Mathf.Approximately(lastMaterialMaxHeight, terrainMaxHeight) &&
                lastMaterialNoise == terrainNoise)
                return;

            terrainDrawMaterial.SetFloat(PlanetRadiusId, planetRadius);
            terrainDrawMaterial.SetFloat(MaxHeightId, terrainMaxHeight);
            terrainDrawMaterial.SetTexture(TerrainSurfacePoolId, terrainSurfacePool);
            terrainDrawMaterial.SetTexture(TerrainGeometryPoolId, terrainGeometryPool);
            terrainDrawMaterial.SetFloat(TerrainInteriorResolutionId, GetTerrainResolution());
            lastMaterialPlanetRadius = planetRadius;
            lastMaterialMaxHeight = terrainMaxHeight;
            lastMaterialNoise = terrainNoise;
            terrainMaterialStateInitialized = true;
        }

        private bool UpdateCullingBounds()
        {
            if (cullingBoundsValid &&
                Mathf.Approximately(lastCullingBoundsMaxHeight, terrainMaxHeight) &&
                Mathf.Approximately(lastCullingBoundsPadding, visibilityPadding))
                return false;

            float horizonRadius = Mathf.Max(planetRadius - terrainMaxHeight, 1f);
            for (int i = 0; i < terrainPatches.Count; i++)
            {
                TerrainPatch patch = terrainPatches[i];
                float cullingRadius = patch.centerRadius.w + terrainMaxHeight + visibilityPadding;
                float chordHalf = Mathf.Clamp01(cullingRadius / (2f * horizonRadius));
                float patchCos = 1f - 2f * chordHalf * chordHalf;
                float patchSin = 2f * chordHalf * Mathf.Sqrt(Mathf.Max(0f,
                    1f - chordHalf * chordHalf));
                patch.cullingData.y = patchCos;
                patch.cullingData.z = patchSin;
                patch.cullingData.w = cullingRadius;
                terrainPatches[i] = patch;
            }

            lastCullingBoundsMaxHeight = terrainMaxHeight;
            lastCullingBoundsPadding = visibilityPadding;
            cullingBoundsValid = true;
            return true;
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
            residencyDirty = true;
        }

        private bool ShouldRebuildLod(Vector3 planetPosition)
        {
            if (!lodTraversalInitialized)
                return true;

            float updateDistance = Mathf.Max(0.01f, lodUpdateDistance);
            if ((lodCamera.position - lastLodTraversalPosition).sqrMagnitude >= updateDistance * updateDistance)
                return true;
            // Quaternion.Angle performs an acos on every prepared frame. The
            // absolute quaternion dot product is monotonic with the shortest
            // rotation angle, so compare it against the equivalent cosine
            // threshold without changing when the traversal rebuilds.
            float rotationThreshold = Mathf.Clamp(lodUpdateRotationDegrees, 0f, 180f) *
                0.5f * Mathf.Deg2Rad;
            if (Mathf.Abs(Quaternion.Dot(lodCamera.rotation, lastLodTraversalRotation)) <=
                Mathf.Cos(rotationThreshold))
                return true;
            if (planetPosition != lastLodTraversalPlanetPosition ||
                !Mathf.Approximately(planetRadius, lastLodTraversalPlanetRadius) ||
                !Mathf.Approximately(terrainMaxHeight, lastLodTraversalTerrainMaxHeight) ||
                !Mathf.Approximately(screenSpaceErrorPixels, lastLodTraversalScreenSpaceErrorPixels) ||
                effectiveMaxLod != lastLodTraversalMaxLod)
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
            lastLodTraversalMaxLod = effectiveMaxLod;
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
            float patchWorldRadiusSquared = geometry.normalizedRadiusSquared * planetRadius * planetRadius;
            bool split = false;
            if (node.level < effectiveMaxLod)
            {
                if (lodCamera.orthographic)
                {
                    float projectedRadiusSquared = patchWorldRadiusSquared *
                        lodCamera.orthographicPixelsPerWorldUnitSquared;
                    float errorPixels = Mathf.Max(0f, screenSpaceErrorPixels);
                    float errorPixelsSquared = errorPixels * errorPixels;
                    split = projectedRadiusSquared > errorPixelsSquared;
                }
                else
                {
                    float distanceSquared = (lodCamera.position - patchCenter).sqrMagnitude;
                    float thresholdSquared = patchWorldRadiusSquared *
                        lodCamera.perspectiveDistanceFactorSquared;
                    split = distanceSquared < thresholdSquared;
                }
            }
            if (!split)
            {
                AddLeaf(coordinate, node.level, geometry);
                return;
            }
            int half = coordinate.size / 2;
            int childLevel = node.level + 1;
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x + half, y = coordinate.y + half, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x, y = coordinate.y + half, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x + half, y = coordinate.y, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { coordinate = new PatchCoordinate { face = coordinate.face, x = coordinate.x, y = coordinate.y, size = half }, level = childLevel });
        }

        private int CalculateEffectiveMaxLod()
        {
            int cellsPerPatch = GridResolution - 1;
            float targetCellsAcrossFace = (2f * Mathf.Max(1f, planetRadius)) /
                Mathf.Max(0.01f, minimumTerrainCellSize);
            int radiusSupportedLod = Mathf.Max(0,
                Mathf.CeilToInt(Mathf.Log(targetCellsAcrossFace / cellsPerPatch, 2f)));
            return Mathf.Min(maxLod, radiusSupportedLod);
        }

        private void PushTraversal(TraversalNode node)
        {
            if (traversalCount == lodTraversalStack.Length)
                Array.Resize(ref lodTraversalStack, lodTraversalStack.Length * 2);
            lodTraversalStack[traversalCount++] = node;
        }

        private void AddLeaf(PatchCoordinate coordinate, int level, PatchGeometry geometry)
        {
            PatchKey key = new PatchKey
            {
                face = coordinate.face,
                level = level,
                x = coordinate.x,
                y = coordinate.y
            };
            lodLeaves[key] = new LeafPatch
            {
                coordinate = coordinate,
                level = level,
                geometry = geometry
            };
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
                        if (TryGetNeighbor(leaf, edge, out neighbor) &&
                            neighbor.level < leaf.level - 1)
                            balanceSplitKeys.Add(new PatchKey
                            {
                                face = neighbor.coordinate.face,
                                level = neighbor.level,
                                x = neighbor.coordinate.x,
                                y = neighbor.coordinate.y
                            });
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
                    PatchCoordinate child = new PatchCoordinate
                    {
                        face = key.face, x = key.x, y = key.y, size = half
                    };
                    AddLeaf(child, childLevel, GetPatchGeometry(child.face,
                        new Vector2((float)child.x / CoordinateResolution,
                            (float)child.y / CoordinateResolution),
                        (float)child.size / CoordinateResolution));
                    child.x += half;
                    AddLeaf(child, childLevel, GetPatchGeometry(child.face,
                        new Vector2((float)child.x / CoordinateResolution,
                            (float)child.y / CoordinateResolution),
                        (float)child.size / CoordinateResolution));
                    child.x = key.x;
                    child.y += half;
                    AddLeaf(child, childLevel, GetPatchGeometry(child.face,
                        new Vector2((float)child.x / CoordinateResolution,
                            (float)child.y / CoordinateResolution),
                        (float)child.size / CoordinateResolution));
                    child.x += half;
                    AddLeaf(child, childLevel, GetPatchGeometry(child.face,
                        new Vector2((float)child.x / CoordinateResolution,
                            (float)child.y / CoordinateResolution),
                        (float)child.size / CoordinateResolution));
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
                // ProcessTraversalNode already computed this geometry for the
                // leaf's split test. Reuse it instead of repeating the sphere
                // projection and four-corner radius calculation during patch
                // upload preparation.
                PatchGeometry geometry = leaf.geometry;
                int edgeMask = 0;
                for (int edge = 0; edge < 4; edge++)
                {
                    LeafPatch neighbor;
                    if (TryGetNeighbor(leaf, edge, out neighbor) &&
                        neighbor.level < leaf.level)
                        edgeMask |= EdgeBit(edge);
                }

                Vector4 bounds = new Vector4(min.x, min.y, min.x + size, min.y + size);
                terrainPatches.Add(new TerrainPatch
                {
                    faceLevel = new Vector4(coordinate.face, leaf.level, edgeMask, 0f),
                    uvBounds = bounds,
                    centerRadius = new Vector4(geometry.centerDirection.x * planetRadius,
                        geometry.centerDirection.y * planetRadius,
                        geometry.centerDirection.z * planetRadius,
                        Mathf.Sqrt(geometry.normalizedRadiusSquared) * planetRadius),
                    cullingData = Vector4.zero
                });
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

        private bool TryGetNeighbor(LeafPatch leaf, int edge, out LeafPatch neighbor)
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
                    return true;
            }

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
            geometry.normalizedRadiusSquared = PatchRadiusSquared(face, min, size, geometry.centerDirection);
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

        private static float PatchRadiusSquared(int face, Vector2 min, float size, Vector3 centerDirection)
        {
            Vector2 max = min + Vector2.one * size;
            float radiusSquared = 0f;
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(min.x, min.y))).sqrMagnitude);
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(max.x, min.y))).sqrMagnitude);
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(min.x, max.y))).sqrMagnitude);
            radiusSquared = Mathf.Max(radiusSquared, (centerDirection - CubeToSphere(face, new Vector2(max.x, max.y))).sqrMagnitude);
            return radiusSquared;
        }

        private int GetTerrainResolution()
        {
            return Mathf.ClosestPowerOfTwo(Mathf.Clamp(terrainTileResolution, 32, 512));
        }

        private static int MipCount(int size)
        {
            int count = 1;
            while (size > 1) { size >>= 1; count++; }
            return count;
        }

        private static int Groups(int value)
        {
            return (value + 7) / 8;
        }

        private void CreateTerrainResources()
        {
            ReleaseTerrainTextures();
            int resolution = GetTerrainResolution() + 2;
            int capacity = Mathf.Max(RootPageCount, terrainCacheCapacity);
            terrainSurfacePool = new RenderTexture(resolution, resolution, 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "Planet Terrain Surface Pages",
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = capacity,
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            terrainSurfacePool.Create();
            terrainGeometryPool = new RenderTexture(GeometryResolution, GeometryResolution, 0,
                RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
            {
                name = "Planet Terrain Geometry Pages",
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = capacity,
                useMipMap = false,
                enableRandomWrite = true,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            terrainGeometryPool.Create();
            slotKeys = new PatchKey[capacity];
            slotLastUsed = new int[capacity];
            slotAssigned = new bool[capacity];
        }

        private int CurrentBakeFingerprint()
        {
            unchecked
            {
                int hash = BakeVersion;
                hash = hash * 397 ^ GetTerrainResolution();
                hash = hash * 397 ^ Mathf.Max(RootPageCount, terrainCacheCapacity);
                hash = hash * 397 ^ terrainBakeCompute.GetInstanceID();
                hash = hash * 397 ^ terrainNoise.GetHashCode();
                return hash;
            }
        }

        private void ValidateBakeFingerprint()
        {
            int fingerprint = CurrentBakeFingerprint();
            if (fingerprint == bakeFingerprint) return;
            int capacity = Mathf.Max(RootPageCount, terrainCacheCapacity);
            if (terrainSurfacePool == null || terrainSurfacePool.width != GetTerrainResolution() + 2 ||
                terrainSurfacePool.volumeDepth != capacity)
                CreateTerrainResources();
            InvalidateTerrainPages();
        }

        private void InvalidateTerrainPages()
        {
            bakeFingerprint = CurrentBakeFingerprint();
            residentSlots.Clear();
            queuedJobs.Clear();
            transitions.Clear();
            protectedSlots.Clear();
            activeBakeJob = null;
            Array.Clear(slotAssigned, 0, slotAssigned.Length);
            Array.Clear(slotLastUsed, 0, slotLastUsed.Length);
            rootsReady = false;
            residentRootCount = 0;
            maximumAncestorFallbackDepth = 0;
            residencyDirty = true;
            cullingCacheValid = false;
            terrainMaterialStateInitialized = false;
            for (int face = 0; face < RootPageCount; face++)
            {
                PatchKey key = new PatchKey { face = face, level = 0, x = 0, y = 0 };
                queuedJobs[key] = new BakeJob { key = key, slot = face, priority = float.MaxValue - face };
            }
        }

        private void QueueVisibleTerrainTiles(Vector3 planetPosition)
        {
            Vector3 cameraRelative = lodCamera.position - planetPosition;
            for (int i = 0; i < terrainPatches.Count; i++)
            {
                PatchKey key = GetPatchKey(terrainPatches[i]);
                if (residentSlots.ContainsKey(key) || queuedJobs.ContainsKey(key) ||
                    (activeBakeJob != null && activeBakeJob.key.Equals(key))) continue;
                Vector3 center = new Vector3(terrainPatches[i].centerRadius.x,
                    terrainPatches[i].centerRadius.y, terrainPatches[i].centerRadius.z);
                float distance = Mathf.Max(1f, (cameraRelative - center).magnitude);
                float projectedError = terrainPatches[i].centerRadius.w / distance;
                float radius = terrainPatches[i].centerRadius.w + terrainMaxHeight + visibilityPadding;
                bool visible = SphereInsidePlane(lodCamera.frustumPlane0, center, radius) &&
                    SphereInsidePlane(lodCamera.frustumPlane1, center, radius) &&
                    SphereInsidePlane(lodCamera.frustumPlane2, center, radius) &&
                    SphereInsidePlane(lodCamera.frustumPlane3, center, radius) &&
                    SphereInsidePlane(lodCamera.frustumPlane4, center, radius) &&
                    SphereInsidePlane(lodCamera.frustumPlane5, center, radius);
                queuedJobs[key] = new BakeJob
                {
                    key = key,
                    slot = -1,
                    priority = (visible ? 1000000000f : 0f) + key.level * 1000000f +
                        projectedError * 100000f - distance
                };
            }
        }

        private static bool SphereInsidePlane(Vector4 plane, Vector3 center, float radius)
        {
            return plane.x * center.x + plane.y * center.y + plane.z * center.z +
                plane.w >= -radius;
        }

        private BakeJob TakeNextBakeJob()
        {
            BakeJob best = null;
            foreach (BakeJob candidate in queuedJobs.Values)
                if (best == null || candidate.priority > best.priority) best = candidate;
            if (best == null) return null;
            int slot;
            if (!TryAcquireSlot(best.key, out slot)) return null;
            queuedJobs.Remove(best.key);
            best.slot = slot;
            best.stage = 0;
            best.mip = 1;
            best.row = 0;
            slotAssigned[slot] = true;
            slotKeys[slot] = best.key;
            slotLastUsed[slot] = ++nextUseStamp;
            return best;
        }

        private bool TryAcquireSlot(PatchKey key, out int slot)
        {
            if (key.level == 0)
            {
                slot = key.face;
                return !slotAssigned[slot];
            }
            for (int i = RootPageCount; i < slotAssigned.Length; i++)
                if (!slotAssigned[i]) { slot = i; return true; }
            slot = -1;
            int oldest = int.MaxValue;
            for (int i = RootPageCount; i < slotAssigned.Length; i++)
            {
                if (protectedSlots.Contains(i) || slotLastUsed[i] >= oldest) continue;
                oldest = slotLastUsed[i];
                slot = i;
            }
            if (slot < 0) return false;
            PatchKey evicted = slotKeys[slot];
            residentSlots.Remove(evicted);
            evictionCount++;
            residencyDirty = true;
            cullingCacheValid = false;
            return true;
        }

        private void ProcessBakeBudget()
        {
            texelsDispatchedThisFrame = 0;
            int budget = Mathf.Max(1, terrainBakeTexelBudget);
            while (texelsDispatchedThisFrame < budget)
            {
                if (activeBakeJob == null) activeBakeJob = TakeNextBakeJob();
                if (activeBakeJob == null) break;
                int width;
                int totalRows;
                int kernel;
                if (activeBakeJob.stage == 0)
                {
                    width = totalRows = GetTerrainResolution() + 2;
                    kernel = bakeSurfaceKernel;
                }
                else if (activeBakeJob.stage == 1)
                {
                    width = totalRows = GeometryResolution;
                    kernel = bakeGeometryKernel;
                }
                else
                {
                    width = totalRows = Mathf.Max(1, (GetTerrainResolution() + 2) >> activeBakeJob.mip);
                    kernel = reduceSurfaceKernel;
                }
                int rows = Mathf.Min(totalRows - activeBakeJob.row,
                    (budget - texelsDispatchedThisFrame) / width);
                if (rows <= 0) break;
                DispatchBakeRows(activeBakeJob, kernel, width, rows);
                texelsDispatchedThisFrame += width * rows;
                activeBakeJob.row += rows;
                if (activeBakeJob.row < totalRows) continue;
                activeBakeJob.row = 0;
                if (activeBakeJob.stage < 1)
                {
                    activeBakeJob.stage++;
                    continue;
                }
                if (activeBakeJob.stage == 1)
                {
                    activeBakeJob.stage = 2;
                    continue;
                }
                activeBakeJob.mip++;
                if (activeBakeJob.mip < MipCount(GetTerrainResolution() + 2)) continue;
                PublishBakedPage(activeBakeJob);
                activeBakeJob = null;
            }
        }

        private void DispatchBakeRows(BakeJob job, int kernel, int width, int rows)
        {
            EnsureTileRequestBuffer();
            tileRequestBuffer.SetData(new[] { new TileRequest
            {
                face = (uint)job.key.face, level = (uint)job.key.level,
                x = (uint)job.key.x, y = (uint)job.key.y, slot = (uint)job.slot
            }});
            terrainBakeCompute.SetInt("_InteriorResolution", GetTerrainResolution());
            terrainBakeCompute.SetInt("_OutputResolution", width);
            terrainBakeCompute.SetInt("_RowStart", job.row);
            terrainBakeCompute.SetInt("_RowCount", rows);
            terrainBakeCompute.SetVector(NoiseParamsId, terrainNoise);
            terrainBakeCompute.SetBuffer(kernel, "_TileRequests", tileRequestBuffer);
            if (job.stage == 0)
                terrainBakeCompute.SetTexture(kernel, "_SurfacePool", terrainSurfacePool, 0);
            else if (job.stage == 1)
                terrainBakeCompute.SetTexture(kernel, "_GeometryPool", terrainGeometryPool);
            else
            {
                int sourceSize = Mathf.Max(1, (GetTerrainResolution() + 2) >> (job.mip - 1));
                terrainBakeCompute.SetInt("_SourceResolution", sourceSize);
                terrainBakeCompute.SetTexture(kernel, "_SurfaceSource", terrainSurfacePool, job.mip - 1);
                terrainBakeCompute.SetTexture(kernel, "_SurfacePool", terrainSurfacePool, job.mip);
            }
            terrainBakeCompute.Dispatch(kernel, Groups(width), Groups(rows), 1);
        }

        private void EnsureTileRequestBuffer()
        {
            if (tileRequestBuffer != null) return;
            tileRequestBuffer = new ComputeBuffer(1, TileRequestStride, ComputeBufferType.Structured);
        }

        private void PublishBakedPage(BakeJob job)
        {
            PatchKey previous = job.key;
            int depth;
            FindResidentAncestor(ref previous, out depth);
            residentSlots[job.key] = job.slot;
            slotLastUsed[job.slot] = ++nextUseStamp;
            if (job.key.level == 0)
            {
                residentRootCount++;
                rootsReady = residentRootCount == RootPageCount;
            }
            else if (!previous.Equals(job.key))
            {
                transitions[job.key] = new TransitionState
                {
                    previous = previous,
                    startedAt = Time.realtimeSinceStartup
                };
            }
            residencyDirty = true;
            cullingCacheValid = false;
        }

        private static PatchKey GetPatchKey(TerrainPatch patch)
        {
            return new PatchKey
            {
                face = Mathf.RoundToInt(patch.faceLevel.x),
                level = Mathf.RoundToInt(patch.faceLevel.y),
                x = Mathf.RoundToInt(patch.uvBounds.x * CoordinateResolution),
                y = Mathf.RoundToInt(patch.uvBounds.y * CoordinateResolution)
            };
        }

        private int FindResidentAncestor(ref PatchKey key, out int depth)
        {
            int requestedLevel = key.level;
            while (!residentSlots.ContainsKey(key) && key.level > 0)
            {
                key.level--;
                int size = CoordinateResolution >> key.level;
                key.x = key.x / size * size;
                key.y = key.y / size * size;
            }
            depth = requestedLevel - key.level;
            maximumAncestorFallbackDepth = Mathf.Max(maximumAncestorFallbackDepth, depth);
            int slot;
            return residentSlots.TryGetValue(key, out slot) ? slot : key.face;
        }

        private static Vector4 TileDescriptor(PatchKey key, int slot)
        {
            return new Vector4(slot, key.level, (float)key.x / CoordinateResolution,
                (float)key.y / CoordinateResolution);
        }

        private Vector4 ResidentDescriptor(PatchKey requested, int maximumLevel)
        {
            requested.level = Mathf.Min(requested.level, maximumLevel);
            int size = CoordinateResolution >> requested.level;
            requested.x = requested.x / size * size;
            requested.y = requested.y / size * size;
            int depth;
            int slot = FindResidentAncestor(ref requested, out depth);
            slotLastUsed[slot] = ++nextUseStamp;
            protectedSlots.Add(slot);
            return TileDescriptor(requested, slot);
        }

        private bool UpdatePatchResidency()
        {
            if (!residencyDirty && transitions.Count == 0) return false;
            protectedSlots.Clear();
            for (int i = 0; i < RootPageCount && i < slotAssigned.Length; i++)
                protectedSlots.Add(i);
            maximumAncestorFallbackDepth = 0;
            bool transitionsActive = false;
            for (int i = 0; i < terrainPatches.Count; i++)
            {
                TerrainPatch patch = terrainPatches[i];
                PatchKey key = GetPatchKey(patch);
                PatchKey currentKey = key;
                int depth;
                int currentSlot = FindResidentAncestor(ref currentKey, out depth);
                patch.interiorCurrent = TileDescriptor(currentKey, currentSlot);
                protectedSlots.Add(currentSlot);
                slotLastUsed[currentSlot] = ++nextUseStamp;
                TransitionState transition;
                float blend = 1f;
                int edgeMaximumLevel = currentKey.level;
                if (transitions.TryGetValue(key, out transition))
                {
                    blend = residencyTransitionDuration <= 0f ? 1f : Mathf.Clamp01(
                        (Time.realtimeSinceStartup - transition.startedAt) / residencyTransitionDuration);
                    if (blend < 1f)
                    {
                        PatchKey previous = transition.previous;
                        int previousDepth;
                        int previousSlot = FindResidentAncestor(ref previous, out previousDepth);
                        patch.interiorPrevious = TileDescriptor(previous, previousSlot);
                        protectedSlots.Add(previousSlot);
                        edgeMaximumLevel = Mathf.Min(edgeMaximumLevel, previous.level);
                        transitionsActive = true;
                    }
                    else transitions.Remove(key);
                }
                if (blend >= 1f) patch.interiorPrevious = patch.interiorCurrent;
                patch.cullingData.x = blend;
                PatchKey edgeResident = currentKey;
                edgeResident.level = edgeMaximumLevel;
                patch.edgeLeft = EdgeResidentDescriptor(key, edgeResident, 0);
                patch.edgeRight = EdgeResidentDescriptor(key, edgeResident, 1);
                patch.edgeBottom = EdgeResidentDescriptor(key, edgeResident, 2);
                patch.edgeTop = EdgeResidentDescriptor(key, edgeResident, 3);
                terrainPatches[i] = patch;
            }
            residencyDirty = transitionsActive;
            return true;
        }

        private Vector4 EdgeResidentDescriptor(PatchKey patchKey, PatchKey patchResident,
            int edge)
        {
            PatchKey neighborKey;
            if (!TryGetNeighborKeyAny(patchKey, edge, out neighborKey))
                return ResidentDescriptor(patchKey, patchResident.level);
            PatchKey neighborResident = neighborKey;
            int neighborDepth;
            FindResidentAncestor(ref neighborResident, out neighborDepth);
            int neighborEdgeLevel = neighborResident.level;
            TransitionState neighborTransition;
            if (transitions.TryGetValue(neighborKey, out neighborTransition) &&
                residencyTransitionDuration > 0f &&
                Time.realtimeSinceStartup - neighborTransition.startedAt < residencyTransitionDuration)
                neighborEdgeLevel = Mathf.Min(neighborEdgeLevel, neighborTransition.previous.level);
            int compatibleLevel = Mathf.Min(patchResident.level, neighborEdgeLevel);
            return ResidentDescriptor(patchKey, compatibleLevel);
        }

        private bool TryGetNeighborKeyAny(PatchKey key, int edge, out PatchKey neighborKey)
        {
            PatchCoordinate coordinate = new PatchCoordinate
            {
                face = key.face,
                x = key.x,
                y = key.y,
                size = CoordinateResolution >> key.level
            };
            int face, pointX, pointY;
            GetNeighborSample(coordinate, edge, out face, out pointX, out pointY);
            for (int level = effectiveMaxLod; level >= 0; level--)
            {
                int size = CoordinateResolution >> level;
                PatchKey candidate = new PatchKey
                {
                    face = face,
                    level = level,
                    x = pointX / size * size,
                    y = pointY / size * size
                };
                if (lodLeaves.ContainsKey(candidate))
                {
                    neighborKey = candidate;
                    return true;
                }
            }
            neighborKey = default(PatchKey);
            return false;
        }

        private void ReleaseTerrainTextures()
        {
            if (terrainSurfacePool != null)
            {
                terrainSurfacePool.Release();
                DestroyImmediate(terrainSurfacePool);
                terrainSurfacePool = null;
            }
            if (terrainGeometryPool != null)
            {
                terrainGeometryPool.Release();
                DestroyImmediate(terrainGeometryPool);
                terrainGeometryPool = null;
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
            ReleaseTerrainTextures();
            if (tileRequestBuffer != null) { tileRequestBuffer.Release(); tileRequestBuffer = null; }
            if (indirectArgumentsBuffer != null) { indirectArgumentsBuffer.Release(); indirectArgumentsBuffer = null; }
        }
    }
}
