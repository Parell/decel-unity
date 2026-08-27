using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;

namespace Decel.Graphics.Planet
{
    /// GPU-driven cube-sphere terrain. One renderer owns one reusable grid mesh and one indirect draw.
    [ExecuteAlways]
    public sealed class PlanetRenderer : MonoBehaviour
    {
        [Serializable]
        private struct Patch
        {
            public Vector4 faceLevel;
            public Vector4 uvBounds;
            public Vector4 previousUvBounds;
            public Vector4 centerRadius;
        }

        private struct PatchKey : IEquatable<PatchKey>
        {
            public int face;
            public int x;
            public int y;
            public int size;

            public bool Equals(PatchKey other) => face == other.face && x == other.x && y == other.y && size == other.size;
            public override bool Equals(object obj) => obj is PatchKey && Equals((PatchKey)obj);
            public override int GetHashCode() => (((face * 73856093) ^ x) * 19349663 ^ y) * 83492791 ^ size;
        }

        private struct PatchHistory
        {
            public Vector4 previousUvBounds;
            public float previousLevel;
            public float transitionStart;
        }

        private struct PatchRegionHistory
        {
            public Vector4 previousUvBounds;
            public Vector4 currentUvBounds;
            public float sourceLevel;
        }

        private struct LodCameraData
        {
            public Vector3 position;
            public Vector3 positionOnPlanet;
            public Vector3 directionOnPlanet;
            public float projectionScale;
            public Matrix4x4 viewProjection;
            public Vector4 frustumPlane0;
            public Vector4 frustumPlane1;
            public Vector4 frustumPlane2;
            public Vector4 frustumPlane3;
            public Vector4 frustumPlane4;
            public Vector4 frustumPlane5;
            public float horizonCos;
            public float horizonSin;
            public bool horizonEnabled;

            public LodCameraData(Camera camera, Vector3 planetPosition, float horizonRadius)
            {
                position = camera.transform.position;
                positionOnPlanet = position - planetPosition;
                Matrix4x4 projection = camera.projectionMatrix;
                // projection.m11 is cot(vertical FOV / 2), the same scale used
                // by the screen-space error formula, without a per-camera Tan.
                projectionScale = camera.pixelHeight * projection.m11 * 0.5f;
                viewProjection = projection * camera.worldToCameraMatrix *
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

        private struct LodCameraState
        {
            public int instanceId;
            public Vector3 position;
            public float projectionScale;
        }

        private struct CullingCameraState
        {
            public int instanceId;
            public Vector3 positionOnPlanet;
            public Matrix4x4 viewProjection;
        }

        private struct PatchGeometry
        {
            public Vector3 centerDirection;
            public float normalizedRadius;
        }

        private struct TraversalNode
        {
            public PatchKey key;
            public int level;
        }

        private struct GpuCullingCamera
        {
            public Vector4 frustumPlane0;
            public Vector4 frustumPlane1;
            public Vector4 frustumPlane2;
            public Vector4 frustumPlane3;
            public Vector4 frustumPlane4;
            public Vector4 frustumPlane5;
            public Vector4 horizonData;
            public Vector4 directionOnPlanet;
        }

        // Eight quads per side retains the existing patch/LOD topology while
        // reducing every visible instance from 280 to 192 triangles (31%).
        // This is especially valuable because each vertex evaluates procedural
        // terrain noise before the GPU reaches the present fence.
        private const int GridResolution = 9;
        private const int PatchStride = 64;
        private const int PatchKeyResolution = 1 << 12;
        private const int MaxCachedPatchGeometry = 16384;
        private const float LodTransitionDuration = 0.25f;
        // A 1 ms slice leaves high-detail traversals visibly stale for seconds.
        // Three milliseconds remains bounded while completing a Max LOD 10
        // rebuild quickly enough for its transition to hide topology changes.
        private const int LodTraversalBudgetMicroseconds = 3000;
        private const float LodRebuildDistanceRadiusFraction = 0.005f;
        private const float LodRebuildProjectionChange = 0.01f;
        private const float LargeProjectionChange = 0.1f;
        private const int CullingCameraStride = 128;
        private static readonly ProfilerMarker CullingMarker = new ProfilerMarker("PlanetRenderer.Culling");
        private static readonly ProfilerMarker CameraCollectionMarker = new ProfilerMarker("PlanetRenderer.CameraCollection");
        private static readonly ProfilerMarker LodTraversalMarker = new ProfilerMarker("PlanetRenderer.LodTraversalHistory");
        private static readonly ProfilerMarker LodTraversalWorkMarker = new ProfilerMarker("PlanetRenderer.LodTraversal.Work");
        private static readonly ProfilerMarker LodTraversalCancelMarker = new ProfilerMarker("PlanetRenderer.LodTraversal.CancelRestart");
        private static readonly ProfilerMarker LodTopologyCommitMarker = new ProfilerMarker("PlanetRenderer.LodTopologyCommit");
        private static readonly ProfilerMarker PatchUploadMarker = new ProfilerMarker("PlanetRenderer.PatchUpload");
        private static readonly ProfilerMarker CullingUploadMarker = new ProfilerMarker("PlanetRenderer.CullingUpload");
        private static readonly ProfilerMarker ComputeDispatchMarker = new ProfilerMarker("PlanetRenderer.ComputeDispatch");
        private static readonly ProfilerMarker DrawSubmissionMarker = new ProfilerMarker("PlanetRenderer.DrawSubmission");
        private static readonly int PatchBufferId = Shader.PropertyToID("_Patches");
        private static readonly int PatchCountId = Shader.PropertyToID("_PatchCount");
        private static readonly int CameraRelativeId = Shader.PropertyToID("_CameraRelativePlanetCenter");
        private static readonly int CameraPositionId = Shader.PropertyToID("_CameraPositionOnPlanet");
        private static readonly int PlanetRadiusId = Shader.PropertyToID("_PlanetRadius");
        private static readonly int MaxHeightId = Shader.PropertyToID("_MaxHeight");
        private static readonly int CullingPaddingId = Shader.PropertyToID("_CullingPadding");
        private static readonly int HorizonPaddingSinCosId = Shader.PropertyToID("_HorizonPaddingSinCos");
        private static readonly int CullingCamerasId = Shader.PropertyToID("_CullingCameras");
        private static readonly int CameraCountId = Shader.PropertyToID("_CameraCount");
        private static readonly int NoiseParamsId = Shader.PropertyToID("_NoiseParams");
        private static readonly int PlanetObjectToWorldId = Shader.PropertyToID("_PlanetObjectToWorld");
        private static readonly int PlanetWorldPositionId = Shader.PropertyToID("_PlanetWorldPosition");
        private static readonly int LodTimeId = Shader.PropertyToID("_LodTime");
        private static readonly int LodTransitionInvDurationId = Shader.PropertyToID("_LodTransitionInvDuration");

        [Header("Assets")]
        [SerializeField] private ComputeShader cullingShader;
        [SerializeField] private Shader terrainShader;
        [SerializeField] private Material terrainMaterial;

        [Header("Planet")]
        [Min(1f)][SerializeField] private float radius = 1000f;
        [Min(0f)][SerializeField] private float maxHeight = 30f;
        [SerializeField] private Vector4 noiseParams = new Vector4(2.5f, 4f, 0.5f, 1f);

        [Header("LOD")]
        [Range(0, 12)][SerializeField] private int maxLod = 8;
        [Range(0.1f, 100f)][SerializeField] private float screenSpaceError = 0.18f;
        [SerializeField] private bool drawInEditMode;
        [SerializeField] private bool freezeCameraStateUpdates;

        [Header("Culling")]
        [SerializeField] private float cullingPadding = 0f;
        [SerializeField] private float horizonPadding = 0f;
        [Range(0f, 0.5f)][SerializeField] private float lodHysteresis = 0.15f;

        [Header("Rendering")]
        // Terrain illumination and eclipse shadows are handled by PlanetTerrain's
        // custom pass. Avoid submitting this very high-instance draw into Unity's
        // shadow maps unless the planet must cast conventional light shadows.
        [SerializeField] private bool castUnityShadows;
        [SerializeField] private bool receiveUnityShadows;

        private List<Patch> leaves = new List<Patch>(4096);
        // Kept in lockstep with leaves for CPU-side topology/history lookups.
        // The GPU patch layout stays unchanged.
        private List<PatchKey> leafKeys = new List<PatchKey>(4096);
        private List<Patch> candidateLeaves = new List<Patch>(4096);
        private List<PatchKey> candidateLeafKeys = new List<PatchKey>(4096);
        private readonly List<Camera> decisionCameras = new List<Camera>(4);
        private readonly List<LodCameraData> lodCameras = new List<LodCameraData>(4);
        private readonly List<LodCameraData> traversalCameras = new List<LodCameraData>(4);
        private readonly List<LodCameraState> cachedLodCameras = new List<LodCameraState>(4);
        private readonly List<LodCameraState> observedLodCameras = new List<LodCameraState>(4);
        private readonly List<CullingCameraState> cachedCullingCameras = new List<CullingCameraState>(4);
        private Camera[] allCameras = new Camera[4];
        private GpuCullingCamera[] gpuCullingCameras = new GpuCullingCamera[4];
        private int[] traversalCameraIds = new int[4];
        private TraversalNode[] traversalStack = new TraversalNode[128];
        private int traversalCount;
        private int traversalVersion;
        private int activeTraversalVersion;
        private bool traversalActive;
        private Vector3 traversalPlanetPosition;
        private float traversalRadius;
        private float traversalMaxHeight;
        private int traversalMaxLod;
        private float traversalScreenSpaceError;
        private float traversalLodHysteresis;
        private float traversalSplitThreshold;
        private float traversalExistingLeafSplitThresholdInverse;
        private float traversalNewLeafSplitThresholdInverse;
        private float traversalSnapshotTime;
        private float lodTransitionTime;
        private bool lodStateInitialized;
        private Vector3 cachedLodPlanetPosition;
        private float cachedLodRadius;
        private float cachedLodMaxHeight;
        private int cachedMaxLod;
        private float cachedScreenSpaceError;
        private float cachedLodHysteresis;
        private Vector3 observedLodPlanetPosition;
        private bool observedLodStateInitialized;
        private float renderRadius;
        private float renderMaxHeight;
        private bool renderStateInitialized;
        private bool cullingStateInitialized;
        private Vector3 cachedCullingPlanetPosition;
        private float cachedCullingRadius;
        private float cachedCullingMaxHeight;
        private float cachedCullingPadding;
        private float cachedHorizonPadding;
        // Candidate history is swapped only after a complete traversal, so
        // stale entries from distant terrain are discarded at commit time.
        private Dictionary<PatchKey, PatchHistory> patchHistory = new Dictionary<PatchKey, PatchHistory>(4096);
        private Dictionary<PatchKey, PatchHistory> nextPatchHistory = new Dictionary<PatchKey, PatchHistory>(4096);
        private Dictionary<PatchKey, Patch> activeLeafLookup = new Dictionary<PatchKey, Patch>(4096);
        private Dictionary<PatchKey, Patch> candidateLeafLookup = new Dictionary<PatchKey, Patch>(4096);
        private Dictionary<PatchKey, PatchRegionHistory> activeRegionHistory =
            new Dictionary<PatchKey, PatchRegionHistory>(8192);
        private Dictionary<PatchKey, PatchRegionHistory> candidateRegionHistory =
            new Dictionary<PatchKey, PatchRegionHistory>(8192);
        private readonly Dictionary<PatchKey, PatchGeometry> patchGeometryCache = new Dictionary<PatchKey, PatchGeometry>(4096);
        private ComputeBuffer inputBuffer;
        private ComputeBuffer visibleBuffer;
        private ComputeBuffer cullingCameraBuffer;
        private ComputeBuffer argsBuffer;
        private Mesh gridMesh;
        private Material runtimeMaterial;
        private int cullVisibleKernel;
        private bool initialized;
        private bool rendering;
        private bool materialStateInitialized;
        private float materialRadius;
        private float materialMaxHeight;
        private Vector4 materialNoiseParams;
        private Vector3 materialPlanetPosition;
        private Matrix4x4 materialObjectToWorld;
        private bool cameraMaterialStateInitialized;
        private Vector3 materialCameraRelativeCenter;
        private Vector3 materialCameraPositionOnPlanet;
        private int preparedFrame = -1;
        private readonly uint[] args = new uint[5];

        private void OnEnable()
        {
            Initialize();
            Camera.onPreCull += RenderForCamera;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= RenderForCamera;
            ReleaseBuffers();
            if (gridMesh != null) DestroyImmediate(gridMesh);
            if (runtimeMaterial != null) DestroyImmediate(runtimeMaterial);
            initialized = false;
            patchHistory.Clear();
            nextPatchHistory.Clear();
            activeLeafLookup.Clear();
            candidateLeafLookup.Clear();
            activeRegionHistory.Clear();
            candidateRegionHistory.Clear();
            leaves.Clear();
            leafKeys.Clear();
            candidateLeaves.Clear();
            candidateLeafKeys.Clear();
            patchGeometryCache.Clear();
            traversalCameras.Clear();
            traversalCount = 0;
            traversalActive = false;
            traversalVersion = 0;
            activeTraversalVersion = 0;
            preparedFrame = -1;
            materialStateInitialized = false;
            cameraMaterialStateInitialized = false;
            lodStateInitialized = false;
            cullingStateInitialized = false;
            cachedLodCameras.Clear();
            observedLodCameras.Clear();
            cachedCullingCameras.Clear();
            observedLodStateInitialized = false;
            renderStateInitialized = false;
            lodTransitionTime = 0f;
        }

        private void Initialize()
        {
            if (initialized || cullingShader == null || terrainShader == null) return;
            cullVisibleKernel = cullingShader.FindKernel("CullVisible");
            gridMesh = BuildGridMesh();
            runtimeMaterial = terrainMaterial != null ? new Material(terrainMaterial) : new Material(terrainShader);
            runtimeMaterial.name = "Planet Terrain (Runtime)";
            runtimeMaterial.enableInstancing = true;
            runtimeMaterial.SetFloat(LodTransitionInvDurationId, 1f / LodTransitionDuration);
            args[0] = gridMesh.GetIndexCount(0);
            args[1] = 0;
            args[2] = gridMesh.GetIndexStart(0);
            args[3] = gridMesh.GetBaseVertex(0);
            args[4] = 0;
            argsBuffer = new ComputeBuffer(1, sizeof(uint) * 5, ComputeBufferType.IndirectArguments);
            argsBuffer.SetData(args);
            initialized = true;
        }

        private void RenderForCamera(Camera camera)
        {
            if ((!Application.isPlaying && !drawInEditMode) || rendering || camera == null) return;
            // Scene, preview, and editor cameras must not render the terrain.
            // Use the Game view to validate the last prepared Game-camera state.
            if (camera.cameraType != CameraType.Game) return;
            if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
            rendering = true;
            try { RenderPlanet(camera); }
            finally { rendering = false; }
        }

        private void RenderPlanet(Camera camera)
        {
            if (camera == null) return;
            Initialize();
            if (!initialized) return;

            Vector3 planetPosition = transform.position;
            Vector3 cameraPosition = camera.transform.position;
            Vector3 cameraOnPlanet = cameraPosition - planetPosition;
            Vector3 relativeCenter = planetPosition - cameraPosition;
            // Only Game cameras may advance LOD/culling state. Scene cameras reuse
            // the last Game-camera result so editor navigation cannot start or
            // consume a terrain traversal.
            bool prepare = !freezeCameraStateUpdates &&
                (!Application.isPlaying || preparedFrame != Time.frameCount);
            if (prepare)
            {
                using (CullingMarker.Auto())
                {
                    Matrix4x4 planetObjectToWorld = transform.localToWorldMatrix;
                    float frameLodTime = CurrentLodTime();
                    lodTransitionTime = frameLodTime;
                    using (CameraCollectionMarker.Auto())
                    {
                        GetDecisionCameras(camera);
                        UpdateLodCameras(decisionCameras, planetPosition);
                    }
                    // Scene cameras are preview observers only. Without an enabled
                    // Game camera there is no authoritative LOD/culling viewpoint.
                    if (decisionCameras.Count == 0) return;
                    bool patchDataChanged;
                    using (LodTraversalMarker.Auto())
                        patchDataChanged = UpdateLodTraversal(planetPosition);
                    if (patchDataChanged)
                    {
                        // A radius/height commit changes the horizon envelope used
                        // by culling. Refresh the camera snapshot after the atomic
                        // render-state swap before uploading culling data.
                        using (CameraCollectionMarker.Auto())
                            UpdateLodCameras(decisionCameras, planetPosition);
                    }
                    patchDataChanged |= EnsureBuffers(Mathf.Max(1, leaves.Count));
                    EnsureCullingCameraBuffer(Mathf.Max(1, lodCameras.Count));
                    if (leaves.Count > 0)
                    {
                        if (patchDataChanged)
                        {
                            using (PatchUploadMarker.Auto())
                                inputBuffer.SetData(leaves);
                        }
                        if (patchDataChanged || NeedsCullingRefresh(planetPosition))
                        {
                            int dispatchGroups = (leaves.Count + 63) / 64;
                            using (CullingUploadMarker.Auto())
                            {
                                UploadCullingCameras();
                            }
                            using (ComputeDispatchMarker.Auto())
                            {
                                cullingShader.SetInt(PatchCountId, leaves.Count);
                                cullingShader.SetInt(CameraCountId, lodCameras.Count);
                                cullingShader.SetFloat(PlanetRadiusId, ActiveRenderRadius());
                                // Include the full terrain envelope so elevated terrain cannot pop at the horizon.
                                cullingShader.SetFloat(MaxHeightId, ActiveRenderMaxHeight());
                                cullingShader.SetFloat(CullingPaddingId, cullingPadding);
                                float paddingRadians = horizonPadding * Mathf.Deg2Rad;
                                cullingShader.SetVector(HorizonPaddingSinCosId,
                                    new Vector4(Mathf.Cos(paddingRadians), Mathf.Sin(paddingRadians), 0f, 0f));
                                visibleBuffer.SetCounterValue(0);
                                cullingShader.Dispatch(cullVisibleKernel, dispatchGroups, 1, 1);
                                ComputeBuffer.CopyCount(visibleBuffer, argsBuffer, sizeof(uint));
                            }
                            CacheCullingState(planetPosition);
                        }

                        if (!materialStateInitialized || materialRadius != ActiveRenderRadius())
                        {
                            runtimeMaterial.SetFloat(PlanetRadiusId, ActiveRenderRadius());
                            materialRadius = ActiveRenderRadius();
                        }
                        if (!materialStateInitialized || materialMaxHeight != ActiveRenderMaxHeight())
                        {
                            runtimeMaterial.SetFloat(MaxHeightId, ActiveRenderMaxHeight());
                            materialMaxHeight = ActiveRenderMaxHeight();
                        }
                        if (!materialStateInitialized || materialNoiseParams != noiseParams)
                        {
                            runtimeMaterial.SetVector(NoiseParamsId, noiseParams);
                            materialNoiseParams = noiseParams;
                        }
                        if (!materialStateInitialized || materialPlanetPosition != planetPosition)
                        {
                            runtimeMaterial.SetVector(PlanetWorldPositionId, planetPosition);
                            materialPlanetPosition = planetPosition;
                        }
                        if (!materialStateInitialized || materialObjectToWorld != planetObjectToWorld)
                        {
                            runtimeMaterial.SetMatrix(PlanetObjectToWorldId, planetObjectToWorld);
                            materialObjectToWorld = planetObjectToWorld;
                        }
                        runtimeMaterial.SetFloat(LodTimeId, frameLodTime);
                        materialStateInitialized = true;
                    }
                }
                preparedFrame = Application.isPlaying ? Time.frameCount : -1;
            }
            if (leaves.Count == 0) return;

            if (!cameraMaterialStateInitialized || materialCameraRelativeCenter != relativeCenter)
            {
                runtimeMaterial.SetVector(CameraRelativeId, relativeCenter);
                materialCameraRelativeCenter = relativeCenter;
            }
            if (!cameraMaterialStateInitialized || materialCameraPositionOnPlanet != cameraOnPlanet)
            {
                runtimeMaterial.SetVector(CameraPositionId, cameraOnPlanet);
                materialCameraPositionOnPlanet = cameraOnPlanet;
            }
            cameraMaterialStateInitialized = true;
            using (DrawSubmissionMarker.Auto())
            {
                var drawBounds = new Bounds(planetPosition,
                    Vector3.one * (2f * (ActiveRenderRadius() + ActiveRenderMaxHeight())));
                global::UnityEngine.Graphics.DrawMeshInstancedIndirect(gridMesh, 0, runtimeMaterial, drawBounds, argsBuffer,
                    0, null, castUnityShadows ? UnityEngine.Rendering.ShadowCastingMode.On :
                    UnityEngine.Rendering.ShadowCastingMode.Off, receiveUnityShadows, gameObject.layer, camera);
            }
        }

        private void GetDecisionCameras(Camera observerCamera)
        {
            decisionCameras.Clear();
            int cameraCount = Camera.allCamerasCount;
            // The common gameplay case needs no global-camera array query.
            if (cameraCount == 1 && observerCamera != null && observerCamera.enabled &&
                observerCamera.cameraType == CameraType.Game)
            {
                decisionCameras.Add(observerCamera);
                return;
            }
            if (allCameras.Length < cameraCount)
                Array.Resize(ref allCameras, cameraCount);
            Camera.GetAllCameras(allCameras);
            for (int i = 0; i < cameraCount; i++)
            {
                Camera candidate = allCameras[i];
                if (candidate != null && candidate.enabled && candidate.cameraType == CameraType.Game)
                    decisionCameras.Add(candidate);
            }
        }

        private void UpdateLodCameras(List<Camera> cameras, Vector3 planetPosition)
        {
            lodCameras.Clear();
            float horizonRadius = Mathf.Max(1f, ActiveRenderRadius() - ActiveRenderMaxHeight());
            for (int i = 0; i < cameras.Count; i++)
                lodCameras.Add(new LodCameraData(cameras[i], planetPosition, horizonRadius));
        }

        private bool LodSnapshotMatchesCommitted(Vector3 planetPosition)
        {
            if (!lodStateInitialized || cachedLodPlanetPosition != planetPosition ||
                cachedLodRadius != radius || cachedLodMaxHeight != maxHeight ||
                cachedMaxLod != maxLod || cachedScreenSpaceError != screenSpaceError ||
                cachedLodHysteresis != lodHysteresis || cachedLodCameras.Count != lodCameras.Count)
                return false;

            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                LodCameraState cached = cachedLodCameras[i];
                if (cached.instanceId != decisionCameras[i].GetInstanceID())
                    return false;

                // The LOD hysteresis already makes tiny camera changes unable to
                // alter most split decisions. Treat them as the same snapshot so
                // a high-LOD traversal is not continuously restarted/replayed.
                float movementThreshold = Mathf.Max(1f, radius * LodRebuildDistanceRadiusFraction);
                if ((cached.position - camera.position).sqrMagnitude >=
                    movementThreshold * movementThreshold)
                    return false;
                float projectionDenominator = Mathf.Max(1f, Mathf.Abs(cached.projectionScale));
                if (Mathf.Abs(camera.projectionScale - cached.projectionScale) / projectionDenominator >=
                    LodRebuildProjectionChange)
                    return false;
            }
            return true;
        }

        private bool LodTraversalConfigurationMatchesCurrent()
        {
            // Planet translation is motion, not a LOD configuration change. It is
            // covered by the per-frame teleport check below so smooth motion can
            // be coalesced just like smooth camera movement.
            if (!traversalActive ||
                traversalRadius != radius || traversalMaxHeight != maxHeight ||
                traversalMaxLod != maxLod || traversalScreenSpaceError != screenSpaceError ||
                traversalLodHysteresis != lodHysteresis)
                return false;
            return true;
        }

        private bool LodTraversalCameraSetMatchesCurrent()
        {
            if (!traversalActive || traversalCameras.Count != lodCameras.Count)
                return false;
            for (int i = 0; i < lodCameras.Count; i++)
            {
                if (traversalCameraIds[i] != decisionCameras[i].GetInstanceID())
                    return false;
            }
            return true;
        }

        private bool HasImmediateLodInvalidation(Vector3 planetPosition)
        {
            if (!observedLodStateInitialized || observedLodCameras.Count != lodCameras.Count)
                return true;

            float teleportDistance = Mathf.Max(1f, Mathf.Max(radius * 0.1f, maxHeight * 4f));
            if ((observedLodPlanetPosition - planetPosition).sqrMagnitude > teleportDistance * teleportDistance)
                return true;

            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                LodCameraState observed = observedLodCameras[i];
                if (observed.instanceId != decisionCameras[i].GetInstanceID())
                    return true;
                if ((observed.position - camera.position).sqrMagnitude > teleportDistance * teleportDistance)
                    return true;
                float projectionDenominator = Mathf.Max(1f, Mathf.Abs(observed.projectionScale));
                if (Mathf.Abs(camera.projectionScale - observed.projectionScale) /
                    projectionDenominator >= LargeProjectionChange)
                    return true;
            }
            return false;
        }

        private void CacheObservedLodState(Vector3 planetPosition)
        {
            observedLodPlanetPosition = planetPosition;
            observedLodCameras.Clear();
            for (int i = 0; i < lodCameras.Count; i++)
            {
                observedLodCameras.Add(new LodCameraState
                {
                    instanceId = decisionCameras[i].GetInstanceID(),
                    position = lodCameras[i].position,
                    projectionScale = lodCameras[i].projectionScale
                });
            }
            observedLodStateInitialized = true;
        }

        private void UploadCullingCameras()
        {
            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                gpuCullingCameras[i] = new GpuCullingCamera
                {
                    frustumPlane0 = camera.frustumPlane0,
                    frustumPlane1 = camera.frustumPlane1,
                    frustumPlane2 = camera.frustumPlane2,
                    frustumPlane3 = camera.frustumPlane3,
                    frustumPlane4 = camera.frustumPlane4,
                    frustumPlane5 = camera.frustumPlane5,
                    horizonData = camera.horizonEnabled
                        ? new Vector4(camera.horizonCos, camera.horizonSin, 1f, 0f)
                        : Vector4.zero,
                    directionOnPlanet = new Vector4(camera.directionOnPlanet.x, camera.directionOnPlanet.y,
                        camera.directionOnPlanet.z, 0f)
                };
            }
            cullingCameraBuffer.SetData(gpuCullingCameras, 0, 0, lodCameras.Count);
        }

        private static Vector4 NormalizePlane(Vector4 plane)
        {
            float inverseLength = 1f / Mathf.Sqrt(plane.x * plane.x + plane.y * plane.y + plane.z * plane.z);
            return plane * inverseLength;
        }

        private bool NeedsCullingRefresh(Vector3 planetPosition)
        {
            if (!cullingStateInitialized || cachedCullingPlanetPosition != planetPosition ||
                cachedCullingRadius != ActiveRenderRadius() || cachedCullingMaxHeight != ActiveRenderMaxHeight() ||
                cachedCullingPadding != cullingPadding || cachedHorizonPadding != horizonPadding ||
                cachedCullingCameras.Count != lodCameras.Count)
                return true;

            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                CullingCameraState cached = cachedCullingCameras[i];
                if (cached.instanceId != decisionCameras[i].GetInstanceID() ||
                    cached.positionOnPlanet != camera.positionOnPlanet ||
                    cached.viewProjection != camera.viewProjection)
                    return true;
            }
            return false;
        }

        private void CacheCullingState(Vector3 planetPosition)
        {
            cachedCullingPlanetPosition = planetPosition;
            cachedCullingRadius = ActiveRenderRadius();
            cachedCullingMaxHeight = ActiveRenderMaxHeight();
            cachedCullingPadding = cullingPadding;
            cachedHorizonPadding = horizonPadding;
            cachedCullingCameras.Clear();
            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                cachedCullingCameras.Add(new CullingCameraState
                {
                    instanceId = decisionCameras[i].GetInstanceID(),
                    positionOnPlanet = camera.positionOnPlanet,
                    viewProjection = camera.viewProjection
                });
            }
            cullingStateInitialized = true;
        }

        private bool UpdateLodTraversal(Vector3 planetPosition)
        {
            // The active traversal owns an immutable camera/configuration snapshot.
            // Ordinary motion only updates lodCameras, which is the coalesced newest
            // pending state; it must not invalidate work already in progress.
            bool hardInvalidation = HasImmediateLodInvalidation(planetPosition);
            bool activeSnapshotInvalid = traversalActive &&
                (!LodTraversalConfigurationMatchesCurrent() ||
                 !LodTraversalCameraSetMatchesCurrent() || hardInvalidation);
            if (activeSnapshotInvalid)
            {
                using (LodTraversalCancelMarker.Auto())
                    CancelLodTraversal();
                StartLodTraversal(planetPosition);
            }
            else if (!traversalActive && !LodSnapshotMatchesCommitted(planetPosition))
            {
                StartLodTraversal(planetPosition);
            }

            long traversalStartTimestamp = Stopwatch.GetTimestamp();
            long traversalBudgetTicks = Math.Max(1L,
                (Stopwatch.Frequency * (long)LodTraversalBudgetMicroseconds) / 1000000L);
            bool patchDataChanged = traversalActive &&
                ProcessLodTraversalJob(traversalStartTimestamp, traversalBudgetTicks);

            // A traversal may have completed against an older camera state. Commit
            // that complete topology first, then retain only the newest state for
            // the next traversal. Starting here avoids replaying intermediate
            // camera snapshots that arrived while the job was running.
            if (!traversalActive && !LodSnapshotMatchesCommitted(planetPosition))
            {
                StartLodTraversal(planetPosition);
                if (Stopwatch.GetTimestamp() - traversalStartTimestamp < traversalBudgetTicks)
                    patchDataChanged |= ProcessLodTraversalJob(traversalStartTimestamp, traversalBudgetTicks);
            }

            CacheObservedLodState(planetPosition);
            return patchDataChanged;
        }

        private void StartLodTraversal(Vector3 planetPosition)
        {
            traversalVersion++;
            activeTraversalVersion = traversalVersion;
            traversalActive = true;
            traversalPlanetPosition = planetPosition;
            traversalRadius = radius;
            traversalMaxHeight = maxHeight;
            traversalMaxLod = maxLod;
            traversalScreenSpaceError = screenSpaceError;
            traversalLodHysteresis = lodHysteresis;
            traversalSplitThreshold = traversalScreenSpaceError * GridResolution * 2f;
            traversalExistingLeafSplitThresholdInverse =
                1f / (traversalSplitThreshold * (1f + traversalLodHysteresis));
            traversalNewLeafSplitThresholdInverse =
                1f / (traversalSplitThreshold * (1f - traversalLodHysteresis));
            traversalSnapshotTime = CurrentLodTime();

            traversalCameras.Clear();
            if (traversalCameraIds.Length < lodCameras.Count)
                Array.Resize(ref traversalCameraIds, Mathf.NextPowerOfTwo(lodCameras.Count));
            for (int i = 0; i < lodCameras.Count; i++)
            {
                traversalCameras.Add(lodCameras[i]);
                traversalCameraIds[i] = decisionCameras[i].GetInstanceID();
            }

            // Give the renderer a valid coarse topology on the first frame. It
            // remains the committed source while the first detailed traversal
            // is spread across subsequent frames.
            if (!lodStateInitialized && leaves.Count == 0)
                SeedRootTopology();

            // Everything below is candidate state. The active topology and its
            // lookup tables remain renderable until this job reaches the commit.
            candidateLeaves.Clear();
            candidateLeafKeys.Clear();
            nextPatchHistory.Clear();
            candidateLeafLookup.Clear();
            candidateRegionHistory.Clear();
            traversalCount = 0;
            for (int face = 5; face >= 0; face--)
                PushTraversal(new TraversalNode
                {
                    key = new PatchKey { face = face, x = 0, y = 0, size = PatchKeyResolution },
                    level = 0
                });
        }

        private void SeedRootTopology()
        {
            float now = CurrentLodTime();
            for (int face = 0; face < 6; face++)
            {
                PatchKey key = new PatchKey { face = face, x = 0, y = 0, size = PatchKeyResolution };
                PatchGeometry geometry = GetPatchGeometry(key, Vector2.zero, 1f);
                Vector4 bounds = new Vector4(0f, 0f, 1f, 1f);
                Patch patch = new Patch
                {
                    faceLevel = new Vector4(face, 0f, 0f, now),
                    uvBounds = bounds,
                    previousUvBounds = bounds,
                    centerRadius = new Vector4(geometry.centerDirection.x * traversalRadius,
                        geometry.centerDirection.y * traversalRadius,
                        geometry.centerDirection.z * traversalRadius,
                        geometry.normalizedRadius * traversalRadius)
                };
                leaves.Add(patch);
                leafKeys.Add(key);
                activeLeafLookup[key] = patch;
                patchHistory[key] = new PatchHistory
                {
                    previousUvBounds = bounds,
                    previousLevel = 0f,
                    transitionStart = now
                };
                AddRegionHistory(activeRegionHistory, key, bounds, bounds, 0f);
            }
            renderRadius = traversalRadius;
            renderMaxHeight = traversalMaxHeight;
            renderStateInitialized = true;
        }

        private void CancelLodTraversal()
        {
            traversalVersion++;
            activeTraversalVersion = traversalVersion;
            traversalActive = false;
            traversalCount = 0;
            candidateLeaves.Clear();
            candidateLeafKeys.Clear();
            nextPatchHistory.Clear();
            candidateLeafLookup.Clear();
            candidateRegionHistory.Clear();
        }

        private bool ProcessLodTraversalJob(long startTimestamp, long budgetTicks)
        {
            int version = activeTraversalVersion;
            using (LodTraversalWorkMarker.Auto())
            {
                while (traversalCount > 0 && Stopwatch.GetTimestamp() - startTimestamp < budgetTicks)
                    ProcessTraversalNode();
            }

            if (version != activeTraversalVersion || version != traversalVersion || traversalCount > 0)
                return false;
            return CommitLodTraversal(version);
        }

        private void ProcessTraversalNode()
        {
            TraversalNode node = traversalStack[--traversalCount];
            PatchKey key = node.key;
            float size = (float)key.size / PatchKeyResolution;
            Vector2 min = new Vector2((float)key.x / PatchKeyResolution,
                (float)key.y / PatchKeyResolution);
            PatchGeometry geometry = GetPatchGeometry(key, min, size);
            float patchSize = traversalRadius * size * 1.45f;
            bool wasLeaf = activeLeafLookup.ContainsKey(key);
            float splitDistanceScale = patchSize *
                (wasLeaf ? traversalExistingLeafSplitThresholdInverse : traversalNewLeafSplitThresholdInverse);
            Vector3 patchCenter = traversalPlanetPosition + geometry.centerDirection * traversalRadius;
            bool split = false;
            for (int i = 0; i < traversalCameras.Count; i++)
            {
                LodCameraData camera = traversalCameras[i];
                float splitDistance = splitDistanceScale * camera.projectionScale + traversalMaxHeight;
                Vector3 delta = camera.position - patchCenter;
                if (delta.sqrMagnitude < splitDistance * splitDistance)
                {
                    split = true;
                    break;
                }
            }
            split &= node.level < traversalMaxLod;
            if (!split)
            {
                AddCandidateLeaf(min, size, node.level, geometry, key);
                return;
            }

            int half = key.size / 2;
            int childLevel = node.level + 1;
            PushTraversal(new TraversalNode { key = new PatchKey { face = key.face, x = key.x + half, y = key.y + half, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { key = new PatchKey { face = key.face, x = key.x, y = key.y + half, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { key = new PatchKey { face = key.face, x = key.x + half, y = key.y, size = half }, level = childLevel });
            PushTraversal(new TraversalNode { key = new PatchKey { face = key.face, x = key.x, y = key.y, size = half }, level = childLevel });
        }

        private bool CommitLodTraversal(int version)
        {
            if (!traversalActive || version != activeTraversalVersion || version != traversalVersion)
                return false;

            bool topologyChanged = leafKeys.Count != candidateLeafKeys.Count;
            if (!topologyChanged)
                for (int i = 0; i < leafKeys.Count; i++)
                    if (!leafKeys[i].Equals(candidateLeafKeys[i])) { topologyChanged = true; break; }
            bool geometryChanged = !lodStateInitialized || cachedLodRadius != traversalRadius ||
                cachedLodMaxHeight != traversalMaxHeight;
            bool patchDataChanged = topologyChanged || geometryChanged;

            if (patchDataChanged)
            {
                using (LodTopologyCommitMarker.Auto())
                {
                    float commitTime = CurrentLodTime();
                    FinalizeCandidateTransitionStarts(commitTime);

                    List<Patch> oldLeaves = leaves;
                    leaves = candidateLeaves;
                    candidateLeaves = oldLeaves;
                    candidateLeaves.Clear();
                    List<PatchKey> oldLeafKeys = leafKeys;
                    leafKeys = candidateLeafKeys;
                    candidateLeafKeys = oldLeafKeys;
                    candidateLeafKeys.Clear();

                    Dictionary<PatchKey, PatchHistory> oldHistory = patchHistory;
                    patchHistory = nextPatchHistory;
                    nextPatchHistory = oldHistory;
                    nextPatchHistory.Clear();
                    Dictionary<PatchKey, Patch> oldLeafLookup = activeLeafLookup;
                    activeLeafLookup = candidateLeafLookup;
                    candidateLeafLookup = oldLeafLookup;
                    candidateLeafLookup.Clear();
                    Dictionary<PatchKey, PatchRegionHistory> oldRegionHistory = activeRegionHistory;
                    activeRegionHistory = candidateRegionHistory;
                    candidateRegionHistory = oldRegionHistory;
                    candidateRegionHistory.Clear();

                    renderRadius = traversalRadius;
                    renderMaxHeight = traversalMaxHeight;
                    renderStateInitialized = true;
                    lodTransitionTime = commitTime;
                }
            }
            else
            {
                candidateLeaves.Clear();
                candidateLeafKeys.Clear();
                nextPatchHistory.Clear();
                candidateLeafLookup.Clear();
                candidateRegionHistory.Clear();
            }

            CacheLodState();
            traversalActive = false;
            traversalCount = 0;
            return patchDataChanged;
        }

        private void FinalizeCandidateTransitionStarts(float commitTime)
        {
            for (int i = 0; i < candidateLeafKeys.Count; i++)
            {
                PatchKey key = candidateLeafKeys[i];
                PatchHistory history = nextPatchHistory[key];
                if (history.transitionStart < 0f)
                {
                    history.transitionStart = commitTime;
                    nextPatchHistory[key] = history;
                    Patch patch = candidateLeaves[i];
                    patch.faceLevel.w = commitTime;
                    candidateLeaves[i] = patch;
                }
            }
        }

        private void PushTraversal(TraversalNode node)
        {
            if (traversalCount == traversalStack.Length)
                Array.Resize(ref traversalStack, traversalStack.Length * 2);
            traversalStack[traversalCount++] = node;
        }

        private static float CurrentLodTime()
        {
            return Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        }

        private float ActiveRenderRadius()
        {
            return renderStateInitialized ? renderRadius : radius;
        }

        private float ActiveRenderMaxHeight()
        {
            return renderStateInitialized ? renderMaxHeight : maxHeight;
        }

        private void CacheLodState()
        {
            cachedLodPlanetPosition = traversalPlanetPosition;
            cachedLodRadius = traversalRadius;
            cachedLodMaxHeight = traversalMaxHeight;
            cachedMaxLod = traversalMaxLod;
            cachedScreenSpaceError = traversalScreenSpaceError;
            cachedLodHysteresis = traversalLodHysteresis;
            cachedLodCameras.Clear();
            for (int i = 0; i < traversalCameras.Count; i++)
            {
                LodCameraData camera = traversalCameras[i];
                cachedLodCameras.Add(new LodCameraState
                {
                    instanceId = traversalCameraIds[i],
                    position = camera.position,
                    projectionScale = camera.projectionScale
                });
            }
            lodStateInitialized = true;
        }

        private void AddCandidateLeaf(Vector2 min, float size, int level, PatchGeometry geometry, PatchKey key)
        {
            Vector4 currentBounds = new Vector4(min.x, min.y, min.x + size, min.y + size);
            PatchHistory history;
            bool geometryChanged = !lodStateInitialized || cachedLodRadius != traversalRadius ||
                cachedLodMaxHeight != traversalMaxHeight;
            // A history entry is only reusable while this exact patch remains in
            // the leaf set. If the patch disappeared because of a split/merge,
            // rebuild its transition from the active topology's current geometry.
            if (!patchHistory.TryGetValue(key, out history) || geometryChanged)
            {
                history.previousUvBounds = FindPreviousPlacement(key, currentBounds, out float sourceLevel);
                history.previousLevel = sourceLevel;
                // The exact start time is assigned at commit, so a traversal
                // spanning multiple frames cannot make early leaves animate first.
                history.transitionStart = -1f;
            }
            nextPatchHistory[key] = history;
            Patch candidate = new Patch
            {
                faceLevel = new Vector4(key.face, level, history.previousLevel, history.transitionStart),
                uvBounds = currentBounds,
                previousUvBounds = history.previousUvBounds,
                centerRadius = new Vector4(geometry.centerDirection.x * traversalRadius,
                    geometry.centerDirection.y * traversalRadius,
                    geometry.centerDirection.z * traversalRadius,
                    geometry.normalizedRadius * traversalRadius)
            };
            candidateLeaves.Add(candidate);
            candidateLeafKeys.Add(key);
            candidateLeafLookup[key] = candidate;
            AddCandidateRegionHistory(key, history.previousUvBounds, currentBounds, history.previousLevel);
        }

        private void AddCandidateRegionHistory(PatchKey leafKey, Vector4 previousUvBounds,
            Vector4 currentUvBounds, float sourceLevel)
        {
            AddRegionHistory(candidateRegionHistory, leafKey, previousUvBounds, currentUvBounds, sourceLevel);
        }

        private static void AddRegionHistory(Dictionary<PatchKey, PatchRegionHistory> regionHistory,
            PatchKey leafKey, Vector4 previousUvBounds, Vector4 currentUvBounds, float sourceLevel)
        {
            PatchKey region = leafKey;
            while (true)
            {
                PatchRegionHistory aggregate;
                if (!regionHistory.TryGetValue(region, out aggregate))
                {
                    aggregate.previousUvBounds = previousUvBounds;
                    aggregate.currentUvBounds = currentUvBounds;
                    aggregate.sourceLevel = sourceLevel;
                }
                else
                {
                    aggregate.previousUvBounds = UnionBounds(aggregate.previousUvBounds, previousUvBounds);
                    aggregate.currentUvBounds = UnionBounds(aggregate.currentUvBounds, currentUvBounds);
                    aggregate.sourceLevel = Mathf.Max(aggregate.sourceLevel, sourceLevel);
                }
                regionHistory[region] = aggregate;
                if (region.size >= PatchKeyResolution) break;
                int parentSize = region.size * 2;
                region.x = (region.x / parentSize) * parentSize;
                region.y = (region.y / parentSize) * parentSize;
                region.size = parentSize;
            }
        }

        private static Vector4 UnionBounds(Vector4 a, Vector4 b)
        {
            return new Vector4(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y),
                Mathf.Max(a.z, b.z), Mathf.Max(a.w, b.w));
        }

        private PatchGeometry GetPatchGeometry(PatchKey key, Vector2 min, float size)
        {
            PatchGeometry geometry;
            if (patchGeometryCache.TryGetValue(key, out geometry))
                return geometry;
            geometry.centerDirection = CubeToSphere(key.face, min + Vector2.one * (size * 0.5f));
            geometry.normalizedRadius = PatchRadius(key.face, min, size, geometry.centerDirection);
            if (patchGeometryCache.Count < MaxCachedPatchGeometry)
                patchGeometryCache.Add(key, geometry);
            return geometry;
        }

        private Vector4 GetCurrentUvBounds(Patch patch, float time)
        {
            float transition = Mathf.Clamp01((time - patch.faceLevel.w) / LodTransitionDuration);
            return Vector4.Lerp(patch.previousUvBounds, patch.uvBounds, transition);
        }

        private bool TryGetPreviousAncestor(PatchKey key, out Patch source)
        {
            int x = key.x;
            int y = key.y;
            int size = key.size;
            while (size < PatchKeyResolution)
            {
                x = (x / (size * 2)) * (size * 2);
                y = (y / (size * 2)) * (size * 2);
                size *= 2;
                PatchKey ancestor = new PatchKey { face = key.face, x = x, y = y, size = size };
                if (activeLeafLookup.TryGetValue(ancestor, out source))
                {
                    return true;
                }
            }
            source = default(Patch);
            return false;
        }

        private Vector4 FindPreviousPlacement(PatchKey key, Vector4 fallback, out float sourceLevel)
        {
            Patch source;
            if (TryGetPreviousAncestor(key, out source))
            {
                sourceLevel = source.faceLevel.y;
                return GetCurrentUvBounds(source, traversalSnapshotTime);
            }

            PatchRegionHistory aggregate;
            if (activeRegionHistory.TryGetValue(key, out aggregate))
            {
                sourceLevel = aggregate.sourceLevel;
                // The exact per-leaf transition times can differ. The union of
                // both endpoints is conservative and keeps a merge covered
                // while the new parent transitions in.
                return UnionBounds(aggregate.previousUvBounds, aggregate.currentUvBounds);
            }

            sourceLevel = 0f;
            return fallback;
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
            if (inputBuffer != null && inputBuffer.count >= count) return false;
            ReleasePatchBuffers();
            int capacity = Mathf.NextPowerOfTwo(count);
            inputBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Structured);
            visibleBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Append);
            runtimeMaterial.SetBuffer(PatchBufferId, visibleBuffer);
            BindCullingBuffers();
            return true;
        }

        private void EnsureCullingCameraBuffer(int count)
        {
            if (gpuCullingCameras.Length < count)
                Array.Resize(ref gpuCullingCameras, Mathf.NextPowerOfTwo(count));
            if (cullingCameraBuffer != null && cullingCameraBuffer.count >= count) return;
            if (cullingCameraBuffer != null) cullingCameraBuffer.Release();
            cullingCameraBuffer = new ComputeBuffer(Mathf.NextPowerOfTwo(count), CullingCameraStride,
                ComputeBufferType.Structured);
            BindCullingBuffers();
        }

        private void BindCullingBuffers()
        {
            if (inputBuffer != null) cullingShader.SetBuffer(cullVisibleKernel, "_InputPatches", inputBuffer);
            if (visibleBuffer != null) cullingShader.SetBuffer(cullVisibleKernel, "_VisiblePatches", visibleBuffer);
            if (cullingCameraBuffer != null)
                cullingShader.SetBuffer(cullVisibleKernel, CullingCamerasId, cullingCameraBuffer);
        }

        private Mesh BuildGridMesh()
        {
            var mesh = new Mesh { name = "Planet Reusable Grid" };
            int baseVertexCount = GridResolution * GridResolution;
            // Reuse the perimeter vertices of the main grid as the upper skirt
            // edge. The old mesh duplicated both top and bottom edge vertices,
            // making the vertex shader evaluate the same procedural terrain
            // noise twice at every skirt-top position. Only the lower edge needs
            // unique vertices.
            int skirtVertexCount = GridResolution * 4;
            var vertices = new Vector3[baseVertexCount + skirtVertexCount];
            var uv = new Vector2[vertices.Length];
            int mainIndexCount = (GridResolution - 1) * (GridResolution - 1) * 6;
            int skirtIndexCount = (GridResolution - 1) * 4 * 6;
            int[] indices = new int[mainIndexCount + skirtIndexCount];
            for (int y = 0; y < GridResolution; y++) for (int x = 0; x < GridResolution; x++)
            {
                int i = y * GridResolution + x;
                uv[i] = new Vector2((float)x / (GridResolution - 1), (float)y / (GridResolution - 1));
                bool perimeter = x == 0 || x == GridResolution - 1 || y == 0 || y == GridResolution - 1;
                // The shader only offsets vertices marked as skirt bottoms. A
                // nonzero edge marker therefore lets these vertices serve both
                // their main-grid and skirt-top indices at no visual cost.
                vertices[i] = new Vector3(uv[i].x, uv[i].y, perimeter ? 1f : 0f);
            }
            int k = 0;
            for (int y = 0; y < GridResolution - 1; y++) for (int x = 0; x < GridResolution - 1; x++)
            // Unity treats clockwise triangles as front-facing. Reverse the grid
            // winding so the six cube-face mappings render from outside the sphere.
            { int i = y * GridResolution + x; indices[k++] = i; indices[k++] = i + 1; indices[k++] = i + GridResolution; indices[k++] = i + 1; indices[k++] = i + GridResolution + 1; indices[k++] = i + GridResolution; }
            int vertex = baseVertexCount;
            for (int edge = 0; edge < 4; edge++)
            {
                for (int point = 0; point < GridResolution; point++)
                {
                    Vector2 edgeUv = EdgeUv(edge, point, GridResolution - 1);
                    vertices[vertex] = new Vector3(edgeUv.x, edgeUv.y, edge + 5f);
                    uv[vertex++] = edgeUv;
                }
                for (int segment = 0; segment < GridResolution - 1; segment++)
                {
                    int topA;
                    int topB;
                    switch (edge)
                    {
                        case 0:
                            topA = segment;
                            topB = segment + 1;
                            break;
                        case 1:
                            topA = segment * GridResolution + GridResolution - 1;
                            topB = (segment + 1) * GridResolution + GridResolution - 1;
                            break;
                        case 2:
                            topA = (GridResolution - 1) * GridResolution + GridResolution - 1 - segment;
                            topB = (GridResolution - 1) * GridResolution + GridResolution - 2 - segment;
                            break;
                        default:
                            topA = (GridResolution - 1 - segment) * GridResolution;
                            topB = (GridResolution - 2 - segment) * GridResolution;
                            break;
                    }
                    int bottomA = baseVertexCount + edge * GridResolution + segment;
                    int bottomB = bottomA + 1;
                    indices[k++] = topA; indices[k++] = topB; indices[k++] = bottomA;
                    indices[k++] = topB; indices[k++] = bottomB; indices[k++] = bottomA;
                }
            }
            mesh.vertices = vertices; mesh.uv = uv; mesh.SetIndices(indices, MeshTopology.Triangles, 0); mesh.UploadMeshData(true); return mesh;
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

        private static Vector2 EdgeUv(int edge, int segment, int last)
        {
            float t = (float)segment / last;
            switch (edge)
            {
                case 0: return new Vector2(t, 0f);
                case 1: return new Vector2(1f, t);
                case 2: return new Vector2(1f - t, 1f);
                default: return new Vector2(0f, 1f - t);
            }
        }

        private void ReleasePatchBuffers()
        {
            if (inputBuffer != null) { inputBuffer.Release(); inputBuffer = null; }
            if (visibleBuffer != null) { visibleBuffer.Release(); visibleBuffer = null; }
        }
        private void ReleaseBuffers()
        {
            ReleasePatchBuffers();
            if (cullingCameraBuffer != null) { cullingCameraBuffer.Release(); cullingCameraBuffer = null; }
            if (argsBuffer != null) { argsBuffer.Release(); argsBuffer = null; }
        }
    }
}
