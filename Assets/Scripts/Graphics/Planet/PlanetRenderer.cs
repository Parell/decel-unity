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
            public Vector4 faceLevel;
            public Vector4 uvBounds;
            public Vector4 centerRadius;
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
        private const int PatchStride = 48;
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
        private static readonly int NoiseParamsId = Shader.PropertyToID("_NoiseParams");
        private static readonly int DetailNoiseParamsId = Shader.PropertyToID("_DetailNoiseParams");
        private static readonly int DetailMaxHeightId = Shader.PropertyToID("_DetailMaxHeight");
        private static readonly int PlanetObjectToWorldId = Shader.PropertyToID("_PlanetObjectToWorld");
        private static readonly int SkirtSettingsId = Shader.PropertyToID("_SkirtSettings");
        [Header("Assets")]
        [FormerlySerializedAs("visibilityCompute")][SerializeField] private ComputeShader cullingCompute;
        [SerializeField] private Material terrainMaterial;

        [Header("Planet")]
        [FormerlySerializedAs("radius")][Min(1f)][SerializeField] private float planetRadius = 1000f;
        [FormerlySerializedAs("maxHeight")][Min(0f)][SerializeField] private float terrainMaxHeight = 30f;
        [FormerlySerializedAs("noiseParams")][SerializeField] private Vector4 terrainNoise = new Vector4(2.5f, 4f, 0.5f, 1f);
        [Tooltip("Resolution of each face in the generated mipmapped terrain height cache.")]
        [Range(32, 512)][SerializeField] private int terrainHeightmapResolution = 256;

        [Header("High-Frequency Detail")]
        [Tooltip("Maximum additional vertex displacement generated after the cached terrain height.")]
        [Min(0f)][SerializeField] private float detailMaxHeight = 3f;
        [Tooltip("Base frequency of the supplemental detail noise on the unit sphere.")]
        [Min(0.0001f)][SerializeField] private float detailFrequency = 32f;
        [Tooltip("Frequency multiplier between supplemental detail octaves.")]
        [Min(1.5f)][SerializeField] private float detailLacunarity = 2f;
        [Tooltip("Amplitude multiplier between supplemental detail octaves.")]
        [Range(0f, 1f)][SerializeField] private float detailGain = 0.5f;
        [Tooltip("Number of supplemental detail octaves evaluated by the vertex shader.")]
        [Range(1, 8)][SerializeField] private int detailOctaves = 4;

        [Header("LOD")]
        [FormerlySerializedAs("maximumLod")][Range(0, 30)][SerializeField] private int maxLod = 8;
        [Tooltip("Approximate projected patch error in pixels at which the patch splits.")]
        [Min(0.01f)][SerializeField] private float screenSpaceErrorPixels = 2f;
        [Tooltip("Minimum camera movement in world units before the LOD traversal is rebuilt.")]
        [Min(0.01f)][SerializeField] private float lodUpdateDistance = 10f;
        [Tooltip("Minimum camera rotation in degrees before the LOD traversal is rebuilt.")]
        [Range(0f, 180f)][SerializeField] private float lodUpdateRotationDegrees = 2f;
        [FormerlySerializedAs("drawInEditMode")][SerializeField] private bool renderInEditMode;

        [Header("Culling")]
        [FormerlySerializedAs("cullingPadding")][SerializeField] private float visibilityPadding = 0f;
        [FormerlySerializedAs("horizonPadding")][SerializeField] private float nearHorizonPaddingDegrees = 0f;
        [Tooltip("Camera altitude above the planet surface where far horizon padding starts.")]
        [Min(0f)][SerializeField] private float horizonPaddingSwitchAltitude = 10000f;
        [Tooltip("Horizon padding used at or above the switch altitude.")]
        [SerializeField] private float farHorizonPaddingDegrees = 0f;

        [Header("Skirts")]
        [Tooltip("LOD level at which skirts stop being rendered. Set above Maximum LOD to keep them everywhere.")]
        [Range(0, 30)][SerializeField] private int skirtsDisabledAtLod = 30;
        [Tooltip("Terrain error that the skirt must cover in world units, before LOD scaling.")]
        [Min(0f)][SerializeField] private float skirtMaxTerrainError = 30f;
        [Tooltip("Per-LOD depth multiplier. Values below 1 make high-detail skirts smaller.")]
        [Range(0f, 1f)][SerializeField] private float skirtLodScale = 1f;

        [Header("Rendering")]
        // Terrain illumination and eclipse shadows are handled by PlanetTerrain's
        // custom pass. Avoid submitting this very high-instance draw into Unity's
        // shadow maps unless the planet must cast conventional light shadows.
        [FormerlySerializedAs("castUnityShadows")][SerializeField] private bool castShadows;
        [FormerlySerializedAs("receiveUnityShadows")][SerializeField] private bool receiveShadows;

        private readonly List<TerrainPatch> patches = new List<TerrainPatch>(4096);
        private LodCameraData lodCamera;
        private TraversalNode[] traversalStack = new TraversalNode[128];
        private int traversalCount;
        private ComputeBuffer inputBuffer;
        private ComputeBuffer visibleBuffer;
        private ComputeBuffer argsBuffer;
        private Mesh gridMesh;
        private Material runtimeMaterial;
        private Texture2DArray terrainHeightmap;
        private int cullVisibleKernel;
        private bool initialized;
        private bool rendering;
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
        private Vector4 lastTerrainCacheNoise;
        private int lastTerrainCacheResolution;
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
            if (terrainHeightmap != null) DestroyImmediate(terrainHeightmap);
            initialized = false;
            patches.Clear();
            traversalCount = 0;
            preparedFrame = -1;
            lodTraversalInitialized = false;
        }

        private void Initialize()
        {
            if (initialized || cullingCompute == null || terrainMaterial == null) return;
            cullVisibleKernel = cullingCompute.FindKernel("CullVisible");
            gridMesh = BuildGridMesh();
            runtimeMaterial = new Material(terrainMaterial);
            runtimeMaterial.name = "Planet Terrain (Runtime)";
            runtimeMaterial.enableInstancing = true;
            EnsureTerrainHeightmap();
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
            if ((!Application.isPlaying && !renderInEditMode) || rendering || camera == null) return;
            Camera mainGameCamera = GetMainGameCamera();
            bool isMainGameCamera = camera == mainGameCamera && camera.cameraType == CameraType.Game;
            bool isSceneViewCamera = camera.cameraType == CameraType.SceneView;
            // The main Game camera is the sole authoritative source for terrain
            // state. Scene View is only a preview of that state.
            if (!isMainGameCamera && (!isSceneViewCamera || mainGameCamera == null)) return;
            if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
            rendering = true;
            try { RenderPlanet(camera, mainGameCamera); }
            finally { rendering = false; }
        }

        private Camera GetMainGameCamera()
        {
            Camera camera = Camera.main;
            return camera != null && camera.enabled && camera.cameraType == CameraType.Game ? camera : null;
        }

        private void RenderPlanet(Camera camera, Camera stateCamera)
        {
            if (camera == null || stateCamera == null) return;
            Initialize();
            if (!initialized) return;

            Vector3 planetPosition = transform.position;
            Vector3 cameraPosition = camera.transform.position;
            Vector3 relativeCenter = planetPosition - cameraPosition;
            // Only the main Game camera may advance LOD/culling state. Scene View
            // uses the main camera as its state source and only changes the draw
            // camera uniforms below.
            bool isStateCamera = camera == stateCamera;
            bool prepare = isStateCamera && (!Application.isPlaying || preparedFrame != Time.frameCount);
            if (prepare)
            {
                EnsureTerrainHeightmap();
                Matrix4x4 planetObjectToWorld = transform.localToWorldMatrix;
                lodCamera = new LodCameraData(stateCamera, planetPosition,
                    Mathf.Max(1f, planetRadius - terrainMaxHeight));
                if (ShouldRebuildLod(planetPosition))
                {
                    RebuildLod();
                    CacheLodTraversalState(planetPosition);
                }
                EnsureBuffers(Mathf.Max(1, patches.Count));
                BindCullingBuffers();
                if (patches.Count > 0)
                {
                    inputBuffer.SetData(patches);
                    // Culling is prepared once for the authoritative game
                    // camera each frame.
                    int dispatchGroups = (patches.Count + 63) / 64;
                    SetCullingCamera();
                    cullingCompute.SetInt(PatchCountId, patches.Count);
                    cullingCompute.SetFloat(PlanetRadiusId, planetRadius);
                    // Include the full terrain envelope so elevated terrain cannot pop at the horizon.
                    cullingCompute.SetFloat(MaxHeightId, terrainMaxHeight + Mathf.Max(0f, detailMaxHeight));
                    cullingCompute.SetFloat(CullingPaddingId, visibilityPadding);
                    float cameraAltitude = Mathf.Max(0f,
                        (lodCamera.position - planetPosition).magnitude - planetRadius);
                    float horizonPaddingDegrees = cameraAltitude < horizonPaddingSwitchAltitude
                        ? nearHorizonPaddingDegrees
                        : farHorizonPaddingDegrees;
                    float paddingRadians = horizonPaddingDegrees * Mathf.Deg2Rad;
                    cullingCompute.SetVector(HorizonPaddingSinCosId,
                        new Vector4(Mathf.Cos(paddingRadians), Mathf.Sin(paddingRadians), 0f, 0f));
                    visibleBuffer.SetCounterValue(0);
                    cullingCompute.Dispatch(cullVisibleKernel, dispatchGroups, 1, 1);
                    ComputeBuffer.CopyCount(visibleBuffer, argsBuffer, sizeof(uint));

                    runtimeMaterial.SetFloat(PlanetRadiusId, planetRadius);
                    runtimeMaterial.SetFloat(MaxHeightId, terrainMaxHeight);
                    runtimeMaterial.SetVector(NoiseParamsId, terrainNoise);
                    runtimeMaterial.SetVector(DetailNoiseParamsId, new Vector4(detailFrequency,
                        detailLacunarity, detailGain, detailOctaves));
                    runtimeMaterial.SetFloat(DetailMaxHeightId, Mathf.Max(0f, detailMaxHeight));
                    runtimeMaterial.SetTexture("_TerrainHeightmap", terrainHeightmap);
                    runtimeMaterial.SetVector("_TerrainCacheSettings", new Vector4(
                        terrainHeightmapResolution, Mathf.Max(1, Mathf.FloorToInt(Mathf.Log(terrainHeightmapResolution, 2f))),
                        terrainHeightmap != null ? 1f : 0f, 0f));
                    runtimeMaterial.SetMatrix(PlanetObjectToWorldId, planetObjectToWorld);
                    runtimeMaterial.SetVector(SkirtSettingsId, new Vector4(skirtsDisabledAtLod,
                        0f, skirtMaxTerrainError, skirtLodScale));
                }
                preparedFrame = Application.isPlaying ? Time.frameCount : -1;
            }
            if (patches.Count == 0) return;

            runtimeMaterial.SetVector(CameraRelativeId, relativeCenter);
            var drawBounds = new Bounds(planetPosition,
                    Vector3.one * (2f * (planetRadius + terrainMaxHeight + Mathf.Max(0f, detailMaxHeight))));
            global::UnityEngine.Graphics.DrawMeshInstancedIndirect(gridMesh, 0, runtimeMaterial, drawBounds, argsBuffer,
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
            patches.Clear();
            traversalCount = 0;
            for (int face = 5; face >= 0; face--)
                PushTraversal(new TraversalNode
                {
                    coordinate = new PatchCoordinate { face = face, x = 0, y = 0, size = CoordinateResolution },
                    level = 0
                });
            while (traversalCount > 0)
                ProcessTraversalNode();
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
            TraversalNode node = traversalStack[--traversalCount];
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
                AddLeaf(min, size, node.level, geometry, coordinate);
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
            if (traversalCount == traversalStack.Length)
                Array.Resize(ref traversalStack, traversalStack.Length * 2);
            traversalStack[traversalCount++] = node;
        }

        private void AddLeaf(Vector2 min, float size, int level, PatchGeometry geometry, PatchCoordinate coordinate)
        {
            Vector4 currentBounds = new Vector4(min.x, min.y, min.x + size, min.y + size);
            TerrainPatch candidate = new TerrainPatch
            {
                faceLevel = new Vector4(coordinate.face, level, 0f, 0f),
                uvBounds = currentBounds,
                centerRadius = new Vector4(geometry.centerDirection.x * planetRadius,
                    geometry.centerDirection.y * planetRadius,
                    geometry.centerDirection.z * planetRadius,
                    geometry.normalizedRadius * planetRadius)
            };
            patches.Add(candidate);
        }

        private static PatchGeometry GetPatchGeometry(int face, Vector2 min, float size)
        {
            PatchGeometry geometry = new PatchGeometry();
            geometry.centerDirection = CubeToSphere(face, min + Vector2.one * (size * 0.5f));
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
            if (inputBuffer != null && inputBuffer.count >= count) return false;
            ReleasePatchBuffers();
            int capacity = Mathf.NextPowerOfTwo(count);
            inputBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Structured);
            visibleBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Append);
            visibleBuffer.SetCounterValue(0);
            runtimeMaterial.SetBuffer(PatchBufferId, visibleBuffer);
            BindCullingBuffers();
            return true;
        }

        private void BindCullingBuffers()
        {
            if (inputBuffer != null) cullingCompute.SetBuffer(cullVisibleKernel, "_InputPatches", inputBuffer);
            if (visibleBuffer != null)
            {
                cullingCompute.SetBuffer(cullVisibleKernel, "_VisiblePatches", visibleBuffer);
            }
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
            int skirtVertexCount = GridResolution * 8;
            var vertices = new Vector3[baseVertexCount + skirtVertexCount];
            var uv = new Vector2[vertices.Length];
            int mainIndexCount = (GridResolution - 1) * (GridResolution - 1) * 6;
            int skirtIndexCount = (GridResolution - 1) * 4 * 6;
            int[] indices = new int[mainIndexCount + skirtIndexCount];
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
            int vertex = baseVertexCount;
            for (int edge = 0; edge < 4; edge++)
            {
                for (int point = 0; point < GridResolution; point++)
                {
                    Vector2 edgeUv = EdgeUv(edge, point, GridResolution - 1);
                    // Keep a separate top vertex so the complete skirt can be
                    // disabled by LOD without affecting the terrain edge.
                    vertices[vertex] = new Vector3(edgeUv.x, edgeUv.y, 1f);
                    uv[vertex++] = edgeUv;
                }
                for (int point = 0; point < GridResolution; point++)
                {
                    Vector2 edgeUv = EdgeUv(edge, point, GridResolution - 1);
                    vertices[vertex] = new Vector3(edgeUv.x, edgeUv.y, 6f);
                    uv[vertex++] = edgeUv;
                }
                for (int segment = 0; segment < GridResolution - 1; segment++)
                {
                    int edgeOffset = baseVertexCount + edge * GridResolution * 2;
                    int topOffset = edgeOffset;
                    int bottomOffset = edgeOffset + GridResolution;
                    int topA = topOffset + segment;
                    int topB = topA + 1;
                    int bottomA = bottomOffset + segment;
                    int bottomB = bottomA + 1;
                    // Wind the skirt faces outward from the patch perimeter.
                    indices[k++] = topA; indices[k++] = bottomA; indices[k++] = topB;
                    indices[k++] = topB; indices[k++] = bottomA; indices[k++] = bottomB;
                }
            }
            mesh.vertices = vertices; mesh.uv = uv; mesh.SetIndices(indices, MeshTopology.Triangles, 0); mesh.UploadMeshData(true); return mesh;
        }

        private void EnsureTerrainHeightmap()
        {
            int resolution = Mathf.ClosestPowerOfTwo(Mathf.Clamp(terrainHeightmapResolution, 32, 512));
            if (terrainHeightmap != null && resolution == lastTerrainCacheResolution &&
                terrainNoise == lastTerrainCacheNoise)
                return;

            if (terrainHeightmap != null)
                DestroyImmediate(terrainHeightmap);
            terrainHeightmapResolution = resolution;
            terrainHeightmap = new Texture2DArray(resolution, resolution, 6, TextureFormat.RHalf, true, true)
            {
                name = "Planet Terrain Height Clipmap",
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0
            };

            Color[] pixels = new Color[resolution * resolution];
            for (int face = 0; face < 6; face++)
            {
                for (int y = 0; y < resolution; y++)
                {
                    for (int x = 0; x < resolution; x++)
                    {
                        Vector2 uv = new Vector2((x + 0.5f) / resolution, (y + 0.5f) / resolution);
                        pixels[y * resolution + x] = new Color(CachedTerrainNoise(CubeToSphere(face, uv)), 0f, 0f, 1f);
                    }
                }
                terrainHeightmap.SetPixels(pixels, face, 0);
            }
            terrainHeightmap.Apply(true, true);
            lastTerrainCacheNoise = terrainNoise;
            lastTerrainCacheResolution = resolution;
        }

        private float CachedTerrainNoise(Vector3 normal)
        {
            float frequency = Mathf.Max(0.0001f, terrainNoise.x);
            float lacunarity = Mathf.Max(1.5f, terrainNoise.y);
            float gain = Mathf.Clamp01(terrainNoise.z);
            float amplitude = 0.5f;
            float total = ValueNoise(normal * frequency) * amplitude;
            float weight = amplitude;
            frequency *= lacunarity;
            amplitude *= gain;
            total += ValueNoise(normal * frequency) * amplitude;
            weight += amplitude;
            for (int octave = 0; octave < 3; octave++)
            {
                frequency *= lacunarity;
                amplitude *= gain;
                total += ValueNoise(normal * frequency) * amplitude;
                weight += amplitude;
            }
            return total / Mathf.Max(weight, 0.001f);
        }

        private static float ValueNoise(Vector3 p)
        {
            Vector3 cell = new Vector3(Mathf.Floor(p.x), Mathf.Floor(p.y), Mathf.Floor(p.z));
            Vector3 f = p - cell;
            f = Vector3.Scale(f, Vector3.one * 1f);
            f.x = f.x * f.x * (3f - 2f * f.x);
            f.y = f.y * f.y * (3f - 2f * f.y);
            f.z = f.z * f.z * (3f - 2f * f.z);
            float n000 = Hash(cell), n100 = Hash(cell + Vector3.right);
            float n010 = Hash(cell + Vector3.up), n110 = Hash(cell + Vector3.right + Vector3.up);
            float n001 = Hash(cell + Vector3.forward), n101 = Hash(cell + Vector3.right + Vector3.forward);
            float n011 = Hash(cell + Vector3.up + Vector3.forward), n111 = Hash(cell + Vector3.one);
            return Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(n000, n100, f.x), Mathf.Lerp(n010, n110, f.x), f.y),
                Mathf.Lerp(Mathf.Lerp(n001, n101, f.x), Mathf.Lerp(n011, n111, f.x), f.y), f.z);
        }

        private static float Hash(Vector3 p)
        {
            p = new Vector3(Frac(p.x * 0.3183099f + 0.1f), Frac(p.y * 0.3183099f + 0.1f),
                Frac(p.z * 0.3183099f + 0.1f)) * 17f;
            return Frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        private static float Frac(float value)
        {
            return value - Mathf.Floor(value);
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
            if (argsBuffer != null) { argsBuffer.Release(); argsBuffer = null; }
        }
    }
}
