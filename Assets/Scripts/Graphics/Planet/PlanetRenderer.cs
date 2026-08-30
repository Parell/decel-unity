using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;
#if UNITY_EDITOR
using UnityEditor;
#endif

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

        // Eight quads per side keeps the patch topology compact while reducing
        // the procedural vertex work for every visible patch.
        private const int GridResolution = 9;
        // Three float4 values; keep this in sync with the GPU patch structs.
        private const int PatchStride = 48;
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
        private static readonly int TerrainTilePoolId = Shader.PropertyToID("_TerrainTilePool");
        private static readonly int TerrainMinMaxPyramidId = Shader.PropertyToID("_TerrainMinMaxPyramid");
        private static readonly int TerrainMipCountId = Shader.PropertyToID("_TerrainMipCount");
        [Header("Assets")]
        [FormerlySerializedAs("visibilityCompute")][SerializeField] private ComputeShader cullingCompute;
        [FormerlySerializedAs("terrainCompute")][SerializeField] private ComputeShader terrainGenerationCompute;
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
        [FormerlySerializedAs("drawInEditMode")][SerializeField] private bool renderInEditor;

        [Header("Culling")]
        [FormerlySerializedAs("cullingPadding")][SerializeField] private float visibilityPadding = 0f;
        [FormerlySerializedAs("horizonPadding")][SerializeField] private float nearHorizonPaddingDegrees = 0f;
        [Tooltip("Camera altitude above the planet surface where far horizon padding starts.")]
        [Min(0f)][SerializeField] private float horizonPaddingSwitchAltitude = 10000f;
        [Tooltip("Horizon padding used at or above the switch altitude.")]
        [SerializeField] private float farHorizonPaddingDegrees = 0f;

        [Header("Rendering")]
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
        private Mesh gridMesh;
        private Material terrainDrawMaterial;
        private readonly PlanetTerrainTilePool terrainTilePool = new PlanetTerrainTilePool();
        private RenderTexture terrainMinMaxPyramid;
        private int cullKernel;
        private int generateTilePoolKernel;
        private int generateMinMaxBaseKernel;
        private int reduceMinMaxKernel;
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
        private Coroutine terrainGenerationRoutine;
        private Camera cachedMainGameCamera;
        private int cachedMainGameCameraFrame = -1;

        private void OnEnable()
        {
            Initialize();
            Camera.onPreCull += RenderForCamera;
#if UNITY_EDITOR
            EditorApplication.update += RepaintSceneViews;
#endif
        }

        private void OnDisable()
        {
            Camera.onPreCull -= RenderForCamera;
#if UNITY_EDITOR
            EditorApplication.update -= RepaintSceneViews;
#endif
            ReleaseBuffers();
            if (terrainGenerationRoutine != null)
            {
                StopCoroutine(terrainGenerationRoutine);
                terrainGenerationRoutine = null;
            }
            if (gridMesh != null) DestroyImmediate(gridMesh);
            if (terrainDrawMaterial != null) DestroyImmediate(terrainDrawMaterial);
            ReleaseTerrainResources();
            initialized = false;
            terrainPatches.Clear();
            lodLeaves.Clear();
            balanceSplitKeys.Clear();
            traversalCount = 0;
            preparedFrame = -1;
            lodTraversalInitialized = false;
            cachedMainGameCamera = null;
            cachedMainGameCameraFrame = -1;
        }

        private void Initialize()
        {
            if (initialized || terrainGenerationRoutine != null || cullingCompute == null || terrainSurfaceMaterial == null) return;
            if (terrainGenerationCompute == null) return;
            cullKernel = cullingCompute.FindKernel("CullVisible");
            generateTilePoolKernel = terrainGenerationCompute.FindKernel("GenerateTilePool");
            generateMinMaxBaseKernel = terrainGenerationCompute.FindKernel("GenerateMinMaxBase");
            reduceMinMaxKernel = terrainGenerationCompute.FindKernel("ReduceMinMax");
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
            if ((!Application.isPlaying && !renderInEditor) || isRendering || camera == null) return;
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            Camera mainGameCamera = GetMainGameCamera();
            bool isMainGameCamera = camera == mainGameCamera && camera.cameraType == CameraType.Game;
            bool isSceneViewCamera = camera.cameraType == CameraType.SceneView;
            // The main Game camera is the sole authoritative source for terrain
            // state during Play Mode. Scene View is only a preview of that state.
            if (!isMainGameCamera && (!isSceneViewCamera ||
                (Application.isPlaying && mainGameCamera == null))) return;
            if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
            isRendering = true;
            // In edit mode the Scene view is the only camera that is reliably
            // rendered. Let it prepare its own LOD state instead of waiting for
            // the Game view to be selected first. During play, keep the Game
            // camera authoritative so both views share one culling result.
            Camera stateCamera = Application.isPlaying ? mainGameCamera : camera;
            try { RenderPlanet(camera, stateCamera); }
            finally { isRendering = false; }
        }

#if UNITY_EDITOR
        private void RepaintSceneViews()
        {
            if (this == null || !isActiveAndEnabled || (!Application.isPlaying && !renderInEditor))
                return;

            SceneView.RepaintAll();
        }
#endif

        private Camera GetMainGameCamera()
        {
            if (cachedMainGameCameraFrame == Time.frameCount && cachedMainGameCamera != null &&
                cachedMainGameCamera.enabled && cachedMainGameCamera.cameraType == CameraType.Game)
                return cachedMainGameCamera;

            Camera camera = Camera.main;
            cachedMainGameCamera = camera != null && camera.enabled && camera.cameraType == CameraType.Game
                ? camera
                : null;
            cachedMainGameCameraFrame = Time.frameCount;
            return cachedMainGameCamera;
        }

        private void RenderPlanet(Camera camera, Camera stateCamera)
        {
            if (camera == null || stateCamera == null) return;
            Initialize();
            if (!initialized) return;

            Vector3 planetPosition = transform.position;
            Vector3 cameraPosition = camera.transform.position;
            Vector3 relativeCenter = planetPosition - cameraPosition;
            // During Play Mode, use the main Game camera as the state source even
            // when Scene View is the first camera to render this frame. This is
            // important while moving the main camera in Scene View: the Game
            // camera may not receive a pre-cull if no Game view is open.
            bool prepare = !Application.isPlaying || preparedFrame != Time.frameCount;
            if (prepare)
            {
                Matrix4x4 planetObjectToWorld = transform.localToWorldMatrix;
                lodCamera = new LodCameraData(stateCamera, planetPosition,
                    Mathf.Max(1f, planetRadius - terrainMaxHeight));
                if (ShouldRebuildLod(planetPosition))
                {
                    RebuildLod();
                    CacheLodTraversalState(planetPosition);
                }
                UpdateGeomorphWeights(planetPosition);
                EnsureBuffers(Mathf.Max(1, terrainPatches.Count));
                if (terrainPatches.Count > 0)
                {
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
                    terrainDrawMaterial.SetMatrix(PlanetObjectToWorldId, planetObjectToWorld);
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
                        geometry.normalizedRadius * planetRadius)
                });
            }
        }

        private void UpdateGeomorphWeights(Vector3 planetPosition)
        {
            float threshold = Mathf.Max(0.01f, screenSpaceErrorPixels);
            for (int i = 0; i < terrainPatches.Count; i++)
            {
                TerrainPatch patch = terrainPatches[i];
                float geomorph = 1f;
                if (patch.faceLevel.y > 0f && patch.centerRadius.w > 0f)
                {
                    Vector3 center = planetPosition + new Vector3(patch.centerRadius.x,
                        patch.centerRadius.y, patch.centerRadius.z);
                    float error = CalculateScreenSpaceError(patch.centerRadius.w,
                        (lodCamera.position - center).magnitude, lodCamera.orthographic,
                        lodCamera.orthographicSize, lodCamera.fieldOfView, lodCamera.pixelHeight);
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
            for (int level = 0; level <= maxLod; level++)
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
            terrainTilePool.Create(resolution, PlanetTerrainTilePool.CubeFaceTileCount,
                FilterMode.Trilinear, "Runtime Terrain Tile Pool");
            terrainMinMaxPyramid = CreateArrayTexture(resolution,
                PlanetTerrainTilePool.CubeFaceTileCount, true, FilterMode.Point,
                "Runtime Terrain Min Max Pyramid");
            terrainGenerationCompute.SetInt("_Resolution", resolution);
            terrainGenerationCompute.SetVector("_NoiseParams", terrainNoise);
        }

        private IEnumerator GenerateTerrainResourcesAsync()
        {
            int resolution = GetTerrainResolution();
            terrainGenerationCompute.SetTexture(generateTilePoolKernel, "_TilePool", terrainTilePool.Texture);
            terrainGenerationCompute.Dispatch(generateTilePoolKernel, Groups(resolution), Groups(resolution),
                PlanetTerrainTilePool.CubeFaceTileCount);
            yield return null;

            // The terrain shader selects a mip based on patch LOD and camera
            // distance. Populate the tile pool's mip chain before
            // any draw can sample an undefined coarse level.
            terrainTilePool.Texture.GenerateMips();
            yield return null;

            terrainGenerationCompute.SetTexture(generateMinMaxBaseKernel, "_TilePoolSource", terrainTilePool.Texture);
            terrainGenerationCompute.SetTexture(generateMinMaxBaseKernel, "_MinMaxPyramid", terrainMinMaxPyramid);
            terrainGenerationCompute.Dispatch(generateMinMaxBaseKernel, Groups(resolution), Groups(resolution),
                PlanetTerrainTilePool.CubeFaceTileCount);
            yield return null;

            for (int mip = 1, size = resolution >> 1; mip < MipCount(resolution); mip++, size >>= 1)
            {
                terrainGenerationCompute.SetInt("_Resolution", size);
                terrainGenerationCompute.SetTexture(reduceMinMaxKernel, "_MinMaxSource", terrainMinMaxPyramid, mip - 1);
                terrainGenerationCompute.SetTexture(reduceMinMaxKernel, "_MinMaxPyramid", terrainMinMaxPyramid, mip);
                terrainGenerationCompute.Dispatch(reduceMinMaxKernel, Groups(size), Groups(size),
                    PlanetTerrainTilePool.CubeFaceTileCount);
                yield return null;
            }

            terrainGenerationRoutine = null;
            initialized = true;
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

        private static RenderTexture CreateArrayTexture(int size, int slices, bool mipMap,
            FilterMode filter, string name)
        {
            var texture = new RenderTexture(size, size, 0,
                RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            {
                name = name,
                dimension = TextureDimension.Tex2DArray,
                volumeDepth = slices,
                useMipMap = mipMap,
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
            if (indirectArgumentsBuffer != null) { indirectArgumentsBuffer.Release(); indirectArgumentsBuffer = null; }
        }
    }
}
