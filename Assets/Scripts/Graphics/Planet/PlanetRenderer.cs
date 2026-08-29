using System;
using System.Collections.Generic;
using UnityEngine;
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

            public LodCameraData(Camera camera, Vector3 planetPosition, float horizonRadius)
            {
                position = camera.transform.position;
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
        private static readonly int PlanetObjectToWorldId = Shader.PropertyToID("_PlanetObjectToWorld");
        private static readonly int SkirtSettingsId = Shader.PropertyToID("_SkirtSettings");

        [Header("Assets")]
        [FormerlySerializedAs("cullingShader")][SerializeField] private ComputeShader visibilityCompute;
        [SerializeField] private Material terrainMaterial;

        [Header("Planet")]
        [FormerlySerializedAs("radius")][Min(1f)][SerializeField] private float planetRadius = 1000f;
        [FormerlySerializedAs("maxHeight")][Min(0f)][SerializeField] private float terrainMaxHeight = 30f;
        [FormerlySerializedAs("noiseParams")][SerializeField] private Vector4 terrainNoise = new Vector4(2.5f, 4f, 0.5f, 1f);

        [Header("LOD")]
        [FormerlySerializedAs("maximumLod")][Range(0, 30)][SerializeField] private int maxLod = 8;
        [Tooltip("Distance at which LOD 0 splits. Zero uses twice the planet radius.")]
        [Min(0f)][SerializeField] private float lodBaseDistance = 0f;
        [Tooltip("Smallest split distance allowed for the exponential LOD curve.")]
        [Min(0f)][SerializeField] private float lodMinimumDistance = 1f;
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
        private int cullVisibleKernel;
        private bool initialized;
        private bool rendering;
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
            patches.Clear();
            traversalCount = 0;
            preparedFrame = -1;
        }

        private void Initialize()
        {
            if (initialized || visibilityCompute == null || terrainMaterial == null) return;
            cullVisibleKernel = visibilityCompute.FindKernel("CullVisible");
            gridMesh = BuildGridMesh();
            runtimeMaterial = new Material(terrainMaterial);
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
                Matrix4x4 planetObjectToWorld = transform.localToWorldMatrix;
                lodCamera = new LodCameraData(stateCamera, planetPosition,
                    Mathf.Max(1f, planetRadius - terrainMaxHeight));
                RebuildLod();
                EnsureBuffers(Mathf.Max(1, patches.Count));
                BindCullingBuffers();
                if (patches.Count > 0)
                {
                    inputBuffer.SetData(patches);
                    // Culling is prepared once for the authoritative game
                    // camera each frame.
                    int dispatchGroups = (patches.Count + 63) / 64;
                    SetCullingCamera();
                    visibilityCompute.SetInt(PatchCountId, patches.Count);
                    visibilityCompute.SetFloat(PlanetRadiusId, planetRadius);
                    // Include the full terrain envelope so elevated terrain cannot pop at the horizon.
                    visibilityCompute.SetFloat(MaxHeightId, terrainMaxHeight);
                    visibilityCompute.SetFloat(CullingPaddingId, visibilityPadding);
                    float cameraAltitude = Mathf.Max(0f,
                        (lodCamera.position - planetPosition).magnitude - planetRadius);
                    float horizonPaddingDegrees = cameraAltitude < horizonPaddingSwitchAltitude
                        ? nearHorizonPaddingDegrees
                        : farHorizonPaddingDegrees;
                    float paddingRadians = horizonPaddingDegrees * Mathf.Deg2Rad;
                    visibilityCompute.SetVector(HorizonPaddingSinCosId,
                        new Vector4(Mathf.Cos(paddingRadians), Mathf.Sin(paddingRadians), 0f, 0f));
                    visibleBuffer.SetCounterValue(0);
                    visibilityCompute.Dispatch(cullVisibleKernel, dispatchGroups, 1, 1);
                    ComputeBuffer.CopyCount(visibleBuffer, argsBuffer, sizeof(uint));

                    runtimeMaterial.SetFloat(PlanetRadiusId, planetRadius);
                    runtimeMaterial.SetFloat(MaxHeightId, terrainMaxHeight);
                    runtimeMaterial.SetVector(NoiseParamsId, terrainNoise);
                    runtimeMaterial.SetMatrix(PlanetObjectToWorldId, planetObjectToWorld);
                    runtimeMaterial.SetVector(SkirtSettingsId, new Vector4(skirtsDisabledAtLod,
                        0f, skirtMaxTerrainError, skirtLodScale));
                }
                preparedFrame = Application.isPlaying ? Time.frameCount : -1;
            }
            if (patches.Count == 0) return;

            runtimeMaterial.SetVector(CameraRelativeId, relativeCenter);
            var drawBounds = new Bounds(planetPosition,
                    Vector3.one * (2f * (planetRadius + terrainMaxHeight)));
            global::UnityEngine.Graphics.DrawMeshInstancedIndirect(gridMesh, 0, runtimeMaterial, drawBounds, argsBuffer,
                      0, null, castShadows ? UnityEngine.Rendering.ShadowCastingMode.On :
                      UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows, gameObject.layer, camera);
        }

        private void SetCullingCamera()
        {
            visibilityCompute.SetVector(FrustumPlane0Id, lodCamera.frustumPlane0);
            visibilityCompute.SetVector(FrustumPlane1Id, lodCamera.frustumPlane1);
            visibilityCompute.SetVector(FrustumPlane2Id, lodCamera.frustumPlane2);
            visibilityCompute.SetVector(FrustumPlane3Id, lodCamera.frustumPlane3);
            visibilityCompute.SetVector(FrustumPlane4Id, lodCamera.frustumPlane4);
            visibilityCompute.SetVector(FrustumPlane5Id, lodCamera.frustumPlane5);
            visibilityCompute.SetVector(HorizonDataId, lodCamera.horizonEnabled
                ? new Vector4(lodCamera.horizonCos, lodCamera.horizonSin, 1f, 0f)
                : Vector4.zero);
            visibilityCompute.SetVector(DirectionOnPlanetId, lodCamera.directionOnPlanet);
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

        private void ProcessTraversalNode()
        {
            TraversalNode node = traversalStack[--traversalCount];
            PatchCoordinate coordinate = node.coordinate;
            float size = (float)coordinate.size / CoordinateResolution;
            Vector2 min = new Vector2((float)coordinate.x / CoordinateResolution,
                (float)coordinate.y / CoordinateResolution);
            PatchGeometry geometry = GetPatchGeometry(coordinate.face, min, size);
            Vector3 patchCenter = transform.position + geometry.centerDirection * planetRadius;
            bool split = node.level < maxLod &&
                (lodCamera.position - patchCenter).sqrMagnitude <
                LodSplitDistance(node.level) * LodSplitDistance(node.level);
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

        private float LodSplitDistance(int level)
        {
            float baseDistance = lodBaseDistance > 0f ? lodBaseDistance : planetRadius * 2f;
            float exponentialDistance = baseDistance * Mathf.Pow(0.5f, level);
            return Mathf.Max(0f, lodMinimumDistance, exponentialDistance);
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
            if (inputBuffer != null) visibilityCompute.SetBuffer(cullVisibleKernel, "_InputPatches", inputBuffer);
            if (visibleBuffer != null)
            {
                visibilityCompute.SetBuffer(cullVisibleKernel, "_VisiblePatches", visibleBuffer);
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
