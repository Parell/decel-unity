using System;
using System.Collections.Generic;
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

        private const int GridResolution = 11;
        private const int PatchStride = 64;
        private const int PatchKeyResolution = 1 << 12;
        private const int MaxCachedPatchRadii = 16384;
        private const float LodTransitionDuration = 0.25f;
        private static readonly int PatchBufferId = Shader.PropertyToID("_Patches");
        private static readonly int PatchCountId = Shader.PropertyToID("_PatchCount");
        private static readonly int CameraRelativeId = Shader.PropertyToID("_CameraRelativePlanetCenter");
        private static readonly int CameraPositionId = Shader.PropertyToID("_CameraPositionOnPlanet");
        private static readonly int PlanetRadiusId = Shader.PropertyToID("_PlanetRadius");
        private static readonly int MaxHeightId = Shader.PropertyToID("_MaxHeight");
        private static readonly int CullingPaddingId = Shader.PropertyToID("_CullingPadding");
        private static readonly int FrustumPlane0Id = Shader.PropertyToID("_FrustumPlane0");
        private static readonly int FrustumPlane1Id = Shader.PropertyToID("_FrustumPlane1");
        private static readonly int FrustumPlane2Id = Shader.PropertyToID("_FrustumPlane2");
        private static readonly int FrustumPlane3Id = Shader.PropertyToID("_FrustumPlane3");
        private static readonly int FrustumPlane4Id = Shader.PropertyToID("_FrustumPlane4");
        private static readonly int FrustumPlane5Id = Shader.PropertyToID("_FrustumPlane5");
        private static readonly int HorizonDataId = Shader.PropertyToID("_HorizonData");
        private static readonly int HorizonPaddingSinCosId = Shader.PropertyToID("_HorizonPaddingSinCos");
        private static readonly int CameraDirectionOnPlanetId = Shader.PropertyToID("_CameraDirectionOnPlanet");
        private static readonly int NoiseParamsId = Shader.PropertyToID("_NoiseParams");
        private static readonly int PlanetObjectToWorldId = Shader.PropertyToID("_PlanetObjectToWorld");
        private static readonly int PlanetWorldPositionId = Shader.PropertyToID("_PlanetWorldPosition");
        private static readonly int VisibilityFlagsId = Shader.PropertyToID("_VisibilityFlags");
        private static readonly int LodTimeId = Shader.PropertyToID("_LodTime");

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

        [Header("Culling")]
        [SerializeField] private float cullingPadding = 0f;
        [SerializeField] private float horizonPadding = 0f;
        [Range(0f, 0.5f)][SerializeField] private float lodHysteresis = 0.15f;

        private readonly List<Patch> leaves = new List<Patch>(4096);
        // Kept in lockstep with leaves for CPU-side topology/history lookups.
        // The GPU patch layout stays unchanged.
        private readonly List<PatchKey> leafKeys = new List<PatchKey>(4096);
        private readonly List<Camera> decisionCameras = new List<Camera>(4);
        private readonly List<LodCameraData> lodCameras = new List<LodCameraData>(4);
        private readonly List<LodCameraState> cachedLodCameras = new List<LodCameraState>(4);
        private readonly List<CullingCameraState> cachedCullingCameras = new List<CullingCameraState>(4);
        private Camera[] allCameras = new Camera[4];
        private Vector3 lodPlanetPosition;
        private float lodSplitThreshold;
        private float existingLeafSplitThresholdInverse;
        private float newLeafSplitThresholdInverse;
        private float lodTransitionTime;
        private bool lodStateInitialized;
        private Vector3 cachedLodPlanetPosition;
        private float cachedLodRadius;
        private float cachedLodMaxHeight;
        private int cachedMaxLod;
        private float cachedScreenSpaceError;
        private float cachedLodHysteresis;
        private bool cullingStateInitialized;
        private Vector3 cachedCullingPlanetPosition;
        private float cachedCullingRadius;
        private float cachedCullingMaxHeight;
        private float cachedCullingPadding;
        private float cachedHorizonPadding;
        // Rebuilt and swapped each frame so history for distant terrain does not accumulate indefinitely.
        private Dictionary<PatchKey, PatchHistory> patchHistory = new Dictionary<PatchKey, PatchHistory>(4096);
        private Dictionary<PatchKey, PatchHistory> nextPatchHistory = new Dictionary<PatchKey, PatchHistory>(4096);
        private readonly Dictionary<PatchKey, Patch> previousPatchLookup = new Dictionary<PatchKey, Patch>(4096);
        private readonly Dictionary<PatchKey, Vector3> patchCenterDirectionCache = new Dictionary<PatchKey, Vector3>(4096);
        private readonly Dictionary<PatchKey, float> patchRadiusCache = new Dictionary<PatchKey, float>(4096);
        private ComputeBuffer inputBuffer;
        private ComputeBuffer visibleBuffer;
        private ComputeBuffer visibilityFlagsBuffer;
        private ComputeBuffer argsBuffer;
        private Mesh gridMesh;
        private Material runtimeMaterial;
        private int firstCameraVisibilityKernel;
        private int markVisibleKernel;
        private int compactVisibleKernel;
        private int cullAndCompactFirstCameraKernel;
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
            previousPatchLookup.Clear();
            leaves.Clear();
            leafKeys.Clear();
            patchCenterDirectionCache.Clear();
            patchRadiusCache.Clear();
            preparedFrame = -1;
            materialStateInitialized = false;
            cameraMaterialStateInitialized = false;
            lodStateInitialized = false;
            cullingStateInitialized = false;
            cachedLodCameras.Clear();
            cachedCullingCameras.Clear();
        }

        private void Initialize()
        {
            if (initialized || cullingShader == null || terrainShader == null) return;
            firstCameraVisibilityKernel = cullingShader.FindKernel("MarkFirstCameraVisible");
            markVisibleKernel = cullingShader.FindKernel("MarkVisible");
            compactVisibleKernel = cullingShader.FindKernel("CompactVisible");
            cullAndCompactFirstCameraKernel = cullingShader.FindKernel("CullAndCompactFirstCamera");
            gridMesh = BuildGridMesh();
            runtimeMaterial = terrainMaterial != null ? new Material(terrainMaterial) : new Material(terrainShader);
            runtimeMaterial.name = "Planet Terrain (Runtime)";
            runtimeMaterial.enableInstancing = true;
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
            bool prepare = !Application.isPlaying || preparedFrame != Time.frameCount;
            if (prepare)
            {
                Matrix4x4 planetObjectToWorld = transform.localToWorldMatrix;
                GetDecisionCameras(camera);
                UpdateLodCameras(decisionCameras, planetPosition);
                bool rebuildLod = NeedsLodTopologyRebuild(planetPosition);
                if (rebuildLod)
                    BuildVisibleLeafList();
                EnsureBuffers(Mathf.Max(1, leaves.Count));
                if (leaves.Count > 0)
                {
                    if (rebuildLod)
                        inputBuffer.SetData(leaves);
                    if (rebuildLod || NeedsCullingRefresh(planetPosition))
                    {
                        int dispatchGroups = (leaves.Count + 63) / 64;
                        BindCullingBuffers();
                        cullingShader.SetInt(PatchCountId, leaves.Count);
                        cullingShader.SetFloat(PlanetRadiusId, radius);
                        // Include the full terrain envelope in culling. This expands the
                        // geocentric horizon by the terrain height so elevated terrain does
                        // not pop at the horizon.
                        cullingShader.SetFloat(MaxHeightId, maxHeight);
                        cullingShader.SetFloat(CullingPaddingId, cullingPadding);
                        float horizonPaddingRadians = horizonPadding * Mathf.Deg2Rad;
                        cullingShader.SetVector(HorizonPaddingSinCosId,
                            new Vector4(Mathf.Cos(horizonPaddingRadians), Mathf.Sin(horizonPaddingRadians), 0f, 0f));
                        if (lodCameras.Count == 1)
                        {
                            visibleBuffer.SetCounterValue(0);
                            SetCullingCameraData(lodCameras[0]);
                            cullingShader.Dispatch(cullAndCompactFirstCameraKernel, dispatchGroups, 1, 1);
                        }
                        else
                        {
                            for (int i = 0; i < lodCameras.Count; i++)
                            {
                                LodCameraData decisionCamera = lodCameras[i];
                                SetCullingCameraData(decisionCamera);
                                // Initialize flags while culling the first camera, avoiding
                                // a separate full clear dispatch every frame.
                                cullingShader.Dispatch(i == 0 ? firstCameraVisibilityKernel : markVisibleKernel,
                                    dispatchGroups, 1, 1);
                            }
                            visibleBuffer.SetCounterValue(0);
                            cullingShader.Dispatch(compactVisibleKernel, dispatchGroups, 1, 1);
                        }
                        ComputeBuffer.CopyCount(visibleBuffer, argsBuffer, sizeof(uint));
                        CacheCullingState(planetPosition);
                    }

                    if (!materialStateInitialized || materialRadius != radius)
                    {
                        runtimeMaterial.SetFloat(PlanetRadiusId, radius);
                        materialRadius = radius;
                    }
                    if (!materialStateInitialized || materialMaxHeight != maxHeight)
                    {
                        runtimeMaterial.SetFloat(MaxHeightId, maxHeight);
                        materialMaxHeight = maxHeight;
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
                    runtimeMaterial.SetFloat(LodTimeId, CurrentLodTime());
                    materialStateInitialized = true;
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
            var drawBounds = new Bounds(planetPosition, Vector3.one * (2f * (radius + maxHeight)));
            global::UnityEngine.Graphics.DrawMeshInstancedIndirect(gridMesh, 0, runtimeMaterial, drawBounds, argsBuffer,
                0, null, UnityEngine.Rendering.ShadowCastingMode.On, true, gameObject.layer, camera);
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
            if (decisionCameras.Count == 0 && observerCamera != null)
                decisionCameras.Add(observerCamera);
        }

        private void UpdateLodCameras(List<Camera> cameras, Vector3 planetPosition)
        {
            lodCameras.Clear();
            float horizonRadius = Mathf.Max(1f, radius - maxHeight);
            for (int i = 0; i < cameras.Count; i++)
                lodCameras.Add(new LodCameraData(cameras[i], planetPosition, horizonRadius));
        }

        private bool NeedsLodTopologyRebuild(Vector3 planetPosition)
        {
            if (!lodStateInitialized || cachedLodPlanetPosition != planetPosition || cachedLodRadius != radius ||
                cachedLodMaxHeight != maxHeight || cachedMaxLod != maxLod ||
                cachedScreenSpaceError != screenSpaceError || cachedLodHysteresis != lodHysteresis ||
                cachedCullingPadding != cullingPadding || cachedHorizonPadding != horizonPadding ||
                cachedLodCameras.Count != lodCameras.Count)
                return true;

            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                LodCameraState cached = cachedLodCameras[i];
                if (cached.instanceId != decisionCameras[i].GetInstanceID() ||
                    cached.position != camera.position || cached.projectionScale != camera.projectionScale)
                    return true;
            }
            return false;
        }

        private void SetCullingCameraData(LodCameraData camera)
        {
            cullingShader.SetVector(FrustumPlane0Id, camera.frustumPlane0);
            cullingShader.SetVector(FrustumPlane1Id, camera.frustumPlane1);
            cullingShader.SetVector(FrustumPlane2Id, camera.frustumPlane2);
            cullingShader.SetVector(FrustumPlane3Id, camera.frustumPlane3);
            cullingShader.SetVector(FrustumPlane4Id, camera.frustumPlane4);
            cullingShader.SetVector(FrustumPlane5Id, camera.frustumPlane5);

            if (!camera.horizonEnabled)
            {
                cullingShader.SetVector(HorizonDataId, Vector4.zero);
                cullingShader.SetVector(CameraDirectionOnPlanetId, Vector3.zero);
                return;
            }

            cullingShader.SetVector(HorizonDataId,
                new Vector4(camera.horizonCos, camera.horizonSin, 1f, 0f));
            cullingShader.SetVector(CameraDirectionOnPlanetId, camera.directionOnPlanet);
        }

        private static Vector4 NormalizePlane(Vector4 plane)
        {
            float inverseLength = 1f / Mathf.Sqrt(plane.x * plane.x + plane.y * plane.y + plane.z * plane.z);
            return plane * inverseLength;
        }

        private bool NeedsCullingRefresh(Vector3 planetPosition)
        {
            if (!cullingStateInitialized || cachedCullingPlanetPosition != planetPosition ||
                cachedCullingRadius != radius || cachedCullingMaxHeight != maxHeight ||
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
            cachedCullingRadius = radius;
            cachedCullingMaxHeight = maxHeight;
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

        private void BuildVisibleLeafList()
        {
            lodPlanetPosition = transform.position;
            lodSplitThreshold = screenSpaceError * GridResolution * 2f;
            existingLeafSplitThresholdInverse = 1f / (lodSplitThreshold * (1f + lodHysteresis));
            newLeafSplitThresholdInverse = 1f / (lodSplitThreshold * (1f - lodHysteresis));
            lodTransitionTime = CurrentLodTime();
            nextPatchHistory.Clear();
            previousPatchLookup.Clear();
            for (int i = 0; i < leaves.Count; i++)
            {
                Patch patch = leaves[i];
                previousPatchLookup[leafKeys[i]] = patch;
            }
            leaves.Clear();
            leafKeys.Clear();
            for (int face = 0; face < 6; face++)
            {
                Subdivide(face, Vector2.zero, 1f, 0,
                    new PatchKey { face = face, x = 0, y = 0, size = PatchKeyResolution });
            }
            Dictionary<PatchKey, PatchHistory> oldHistory = patchHistory;
            patchHistory = nextPatchHistory;
            nextPatchHistory = oldHistory;
            CacheLodState();
        }

        private static float CurrentLodTime()
        {
            return Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        }

        private void CacheLodState()
        {
            cachedLodPlanetPosition = lodPlanetPosition;
            cachedLodRadius = radius;
            cachedLodMaxHeight = maxHeight;
            cachedMaxLod = maxLod;
            cachedScreenSpaceError = screenSpaceError;
            cachedLodHysteresis = lodHysteresis;
            cachedLodCameras.Clear();
            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                cachedLodCameras.Add(new LodCameraState
                {
                    instanceId = decisionCameras[i].GetInstanceID(),
                    position = camera.position,
                    projectionScale = camera.projectionScale
                });
            }
            lodStateInitialized = true;
        }

        private void Subdivide(int face, Vector2 min, float size, int level, PatchKey key)
        {
            Vector3 centerDir = GetPatchCenterDirection(key, face, min, size);
            float patchSize = radius * size * 1.45f;
            bool split = false;
            bool wasLeaf = previousPatchLookup.ContainsKey(key);
            // The hysteresis-adjusted threshold is shared by all patches in this
            // rebuild. Its inverse is prepared once, keeping division out of the
            // recursive LOD hot path entirely.
            float splitDistanceScale = patchSize * (wasLeaf ? existingLeafSplitThresholdInverse : newLeafSplitThresholdInverse);
            Vector3 patchCenter = lodPlanetPosition + centerDir * radius;
            for (int i = 0; i < lodCameras.Count; i++)
            {
                LodCameraData camera = lodCameras[i];
                // A leaf needs extra projected error before splitting, while a
                // previously split region is retained until its error drops
                // below the lower side of the band. This prevents a camera
                // hovering near a boundary from changing topology every frame.
                float splitDistance = splitDistanceScale * camera.projectionScale + maxHeight;
                Vector3 delta = camera.position - patchCenter;
                split |= delta.sqrMagnitude < splitDistance * splitDistance;
                if (split) break;
            }
            split &= level < maxLod;
            if (!split)
            {
                AddLeaf(face, min, size, level, centerDir, key);
                return;
            }
            float half = size * 0.5f;
            int halfKeySize = key.size / 2;
            Subdivide(face, min, half, level + 1,
                new PatchKey { face = face, x = key.x, y = key.y, size = halfKeySize });
            Subdivide(face, min + new Vector2(half, 0f), half, level + 1,
                new PatchKey { face = face, x = key.x + halfKeySize, y = key.y, size = halfKeySize });
            Subdivide(face, min + new Vector2(0f, half), half, level + 1,
                new PatchKey { face = face, x = key.x, y = key.y + halfKeySize, size = halfKeySize });
            Subdivide(face, min + new Vector2(half, half), half, level + 1,
                new PatchKey { face = face, x = key.x + halfKeySize, y = key.y + halfKeySize, size = halfKeySize });
        }

        private void AddLeaf(int face, Vector2 min, float size, int level, Vector3 centerDir, PatchKey key)
        {
            Vector4 currentBounds = new Vector4(min.x, min.y, min.x + size, min.y + size);
            float patchRadius;
            if (!patchRadiusCache.TryGetValue(key, out patchRadius))
            {
                patchRadius = PatchRadius(face, min, size, centerDir);
                if (patchRadiusCache.Count < MaxCachedPatchRadii)
                    patchRadiusCache.Add(key, patchRadius);
            }
            patchRadius *= radius;
            float now = lodTransitionTime;
            PatchHistory history;
            // A history entry is only reusable while this exact patch remains in
            // the leaf set. If the patch disappeared because of a split/merge,
            // rebuild its transition from the previous frame's current geometry.
            if (!patchHistory.TryGetValue(key, out history))
            {
                history.previousUvBounds = FindPreviousPlacement(key, currentBounds, out float sourceLevel);
                history.previousLevel = sourceLevel;
                history.transitionStart = now;
            }
            else if (history.previousUvBounds == Vector4.zero)
            {
                history.previousUvBounds = currentBounds;
                history.previousLevel = level;
                history.transitionStart = now;
            }
            // Retain history for current leaves only. The dictionaries are swapped
            // after the rebuild, naturally discarding stale entries.
            nextPatchHistory[key] = history;
            leaves.Add(new Patch
            {
                // w stores transition start, not progress. The shader advances it
                // without rewriting this buffer every frame.
                faceLevel = new Vector4(face, level, history.previousLevel, history.transitionStart),
                uvBounds = currentBounds,
                previousUvBounds = history.previousUvBounds,
                centerRadius = new Vector4(centerDir.x * radius, centerDir.y * radius, centerDir.z * radius, patchRadius)
            });
            leafKeys.Add(key);
        }

        private Vector3 GetPatchCenterDirection(PatchKey key, int face, Vector2 min, float size)
        {
            Vector3 centerDirection;
            if (patchCenterDirectionCache.TryGetValue(key, out centerDirection))
                return centerDirection;

            centerDirection = CubeToSphere(face, min + Vector2.one * (size * 0.5f));
            if (patchCenterDirectionCache.Count < MaxCachedPatchRadii)
                patchCenterDirectionCache.Add(key, centerDirection);
            return centerDirection;
        }

        private Vector4 GetCurrentUvBounds(Patch patch)
        {
            float transition = Mathf.Clamp01((lodTransitionTime - patch.faceLevel.w) / LodTransitionDuration);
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
                if (previousPatchLookup.TryGetValue(ancestor, out source))
                {
                    return true;
                }
            }
            source = default(Patch);
            return false;
        }

        private void AccumulatePreviousDescendants(PatchKey region, ref Vector4 union,
            ref float descendantLevel, ref bool found)
        {
            Patch candidate;
            if (previousPatchLookup.TryGetValue(region, out candidate))
            {
                Vector4 candidateBounds = GetCurrentUvBounds(candidate);
                if (!found) union = candidateBounds;
                else
                {
                    union.x = Mathf.Min(union.x, candidateBounds.x);
                    union.y = Mathf.Min(union.y, candidateBounds.y);
                    union.z = Mathf.Max(union.z, candidateBounds.z);
                    union.w = Mathf.Max(union.w, candidateBounds.w);
                }
                descendantLevel = candidate.faceLevel.y;
                found = true;
                return;
            }

            if (region.size <= 1) return;
            int half = region.size / 2;
            AccumulatePreviousDescendants(new PatchKey { face = region.face, x = region.x, y = region.y, size = half }, ref union, ref descendantLevel, ref found);
            AccumulatePreviousDescendants(new PatchKey { face = region.face, x = region.x + half, y = region.y, size = half }, ref union, ref descendantLevel, ref found);
            AccumulatePreviousDescendants(new PatchKey { face = region.face, x = region.x, y = region.y + half, size = half }, ref union, ref descendantLevel, ref found);
            AccumulatePreviousDescendants(new PatchKey { face = region.face, x = region.x + half, y = region.y + half, size = half }, ref union, ref descendantLevel, ref found);
        }

        private Vector4 FindPreviousPlacement(PatchKey key, Vector4 fallback, out float sourceLevel)
        {
            Patch source;
            if (TryGetPreviousAncestor(key, out source))
            {
                sourceLevel = source.faceLevel.y;
                return GetCurrentUvBounds(source);
            }

            bool foundDescendants = false;
            Vector4 union = new Vector4(1f, 1f, 0f, 0f);
            float descendantLevel = 0f;
            AccumulatePreviousDescendants(key, ref union, ref descendantLevel, ref foundDescendants);
            if (foundDescendants)
            {
                sourceLevel = descendantLevel;
                return union;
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

        private void EnsureBuffers(int count)
        {
            if (inputBuffer != null && inputBuffer.count >= count) return;
            ReleasePatchBuffers();
            int capacity = Mathf.NextPowerOfTwo(count);
            inputBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Structured);
            visibleBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Append);
            visibilityFlagsBuffer = new ComputeBuffer(capacity, sizeof(uint), ComputeBufferType.Structured);
            runtimeMaterial.SetBuffer(PatchBufferId, visibleBuffer);
            BindCullingBuffers();
        }

        private void BindCullingBuffers()
        {
            cullingShader.SetBuffer(firstCameraVisibilityKernel, "_InputPatches", inputBuffer);
            cullingShader.SetBuffer(firstCameraVisibilityKernel, VisibilityFlagsId, visibilityFlagsBuffer);
            cullingShader.SetBuffer(markVisibleKernel, "_InputPatches", inputBuffer);
            cullingShader.SetBuffer(markVisibleKernel, VisibilityFlagsId, visibilityFlagsBuffer);
            cullingShader.SetBuffer(compactVisibleKernel, "_InputPatches", inputBuffer);
            cullingShader.SetBuffer(compactVisibleKernel, VisibilityFlagsId, visibilityFlagsBuffer);
            cullingShader.SetBuffer(compactVisibleKernel, "_VisiblePatches", visibleBuffer);
            cullingShader.SetBuffer(cullAndCompactFirstCameraKernel, "_InputPatches", inputBuffer);
            cullingShader.SetBuffer(cullAndCompactFirstCameraKernel, "_VisiblePatches", visibleBuffer);
        }

        private Mesh BuildGridMesh()
        {
            var mesh = new Mesh { name = "Planet 33x33 Reusable Grid" };
            int baseVertexCount = GridResolution * GridResolution;
            int skirtVertexCount = (GridResolution - 1) * 4 * 4;
            var vertices = new Vector3[baseVertexCount + skirtVertexCount];
            var uv = new Vector2[vertices.Length];
            int mainIndexCount = (GridResolution - 1) * (GridResolution - 1) * 6;
            int skirtIndexCount = (GridResolution - 1) * 4 * 6;
            int[] indices = new int[mainIndexCount + skirtIndexCount];
            for (int y = 0; y < GridResolution; y++) for (int x = 0; x < GridResolution; x++)
            { int i = y * GridResolution + x; uv[i] = new Vector2((float)x / (GridResolution - 1), (float)y / (GridResolution - 1)); vertices[i] = new Vector3(uv[i].x, uv[i].y, 0f); }
            int k = 0;
            for (int y = 0; y < GridResolution - 1; y++) for (int x = 0; x < GridResolution - 1; x++)
            // Unity treats clockwise triangles as front-facing. Reverse the grid
            // winding so the six cube-face mappings render from outside the sphere.
            { int i = y * GridResolution + x; indices[k++] = i; indices[k++] = i + 1; indices[k++] = i + GridResolution; indices[k++] = i + 1; indices[k++] = i + GridResolution + 1; indices[k++] = i + GridResolution; }
            int vertex = baseVertexCount;
            for (int edge = 0; edge < 4; edge++)
            {
                for (int segment = 0; segment < GridResolution - 1; segment++)
                {
                    Vector2 a = EdgeUv(edge, segment, GridResolution - 1);
                    Vector2 b = EdgeUv(edge, segment + 1, GridResolution - 1);
                    int topA = vertex++; int bottomA = vertex++;
                    int topB = vertex++; int bottomB = vertex++;
                    vertices[topA] = new Vector3(a.x, a.y, edge + 1f); uv[topA] = a;
                    vertices[bottomA] = new Vector3(a.x, a.y, edge + 5f); uv[bottomA] = a;
                    vertices[topB] = new Vector3(b.x, b.y, edge + 1f); uv[topB] = b;
                    vertices[bottomB] = new Vector3(b.x, b.y, edge + 5f); uv[bottomB] = b;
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
            if (visibilityFlagsBuffer != null) { visibilityFlagsBuffer.Release(); visibilityFlagsBuffer = null; }
        }
        private void ReleaseBuffers()
        { ReleasePatchBuffers(); if (argsBuffer != null) { argsBuffer.Release(); argsBuffer = null; } }
    }
}
