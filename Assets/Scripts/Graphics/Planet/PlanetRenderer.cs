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
            public Vector4 offsetScale;
            public Vector4 centerRadius;
        }

        private const int GridResolution = 11;
        private const int PatchStride = 64;
        private static readonly int PatchBufferId = Shader.PropertyToID("_Patches");
        private static readonly int PatchCountId = Shader.PropertyToID("_PatchCount");
        private static readonly int CameraRelativeId = Shader.PropertyToID("_CameraRelativePlanetCenter");
        private static readonly int CameraPositionId = Shader.PropertyToID("_CameraPositionOnPlanet");
        private static readonly int CameraParamsId = Shader.PropertyToID("_CameraParams");
        private static readonly int PlanetRadiusId = Shader.PropertyToID("_PlanetRadius");
        private static readonly int MaxHeightId = Shader.PropertyToID("_MaxHeight");
        private static readonly int NoiseParamsId = Shader.PropertyToID("_NoiseParams");
        private static readonly int PlanetObjectToWorldId = Shader.PropertyToID("_PlanetObjectToWorld");
        private static readonly int PlanetWorldPositionId = Shader.PropertyToID("_PlanetWorldPosition");
        private static readonly int VisibilityFlagsId = Shader.PropertyToID("_VisibilityFlags");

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

        private readonly List<Patch> leaves = new List<Patch>(4096);
        private ComputeBuffer inputBuffer;
        private ComputeBuffer visibleBuffer;
        private ComputeBuffer visibilityFlagsBuffer;
        private ComputeBuffer argsBuffer;
        private Mesh gridMesh;
        private Material runtimeMaterial;
        private int clearVisibilityKernel;
        private int markVisibleKernel;
        private int compactVisibleKernel;
        private bool initialized;
        private bool rendering;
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
        }

        private void Initialize()
        {
            if (initialized || cullingShader == null || terrainShader == null) return;
            clearVisibilityKernel = cullingShader.FindKernel("ClearVisibility");
            markVisibleKernel = cullingShader.FindKernel("MarkVisible");
            compactVisibleKernel = cullingShader.FindKernel("CompactVisible");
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
            if ((!Application.isPlaying && !drawInEditMode) || rendering) return;
            rendering = true;
            try { RenderPlanet(camera); }
            finally { rendering = false; }
        }

        private void RenderPlanet(Camera camera)
        {
            if (camera == null) return;
            Initialize();
            if (!initialized) return;

            List<Camera> decisionCameras = GetDecisionCameras(camera);
            BuildVisibleLeafList(decisionCameras);
            EnsureBuffers(Mathf.Max(1, leaves.Count));
            if (leaves.Count == 0) return;
            inputBuffer.SetData(leaves);

            Vector3 cameraOnPlanet = camera.transform.position - transform.position;
            Vector3 relativeCenter = transform.position - camera.transform.position;
            cullingShader.SetBuffer(clearVisibilityKernel, "_VisibilityFlags", visibilityFlagsBuffer);
            cullingShader.SetInt(PatchCountId, leaves.Count);
            cullingShader.Dispatch(clearVisibilityKernel, (leaves.Count + 63) / 64, 1, 1);
            cullingShader.SetBuffer(markVisibleKernel, "_InputPatches", inputBuffer);
            cullingShader.SetBuffer(markVisibleKernel, VisibilityFlagsId, visibilityFlagsBuffer);
            cullingShader.SetInt(PatchCountId, leaves.Count);
            cullingShader.SetFloat(PlanetRadiusId, radius);
            cullingShader.SetFloat(MaxHeightId, maxHeight);
            for (int i = 0; i < decisionCameras.Count; i++)
            {
                Camera decisionCamera = decisionCameras[i];
                cullingShader.SetVector(CameraPositionId, decisionCamera.transform.position - transform.position);
                cullingShader.SetVector(CameraParamsId, new Vector4(decisionCamera.fieldOfView, decisionCamera.pixelHeight, decisionCamera.nearClipPlane, decisionCamera.farClipPlane));
                cullingShader.SetMatrix("_ViewProjection", decisionCamera.projectionMatrix * decisionCamera.worldToCameraMatrix * Matrix4x4.Translate(transform.position));
                cullingShader.Dispatch(markVisibleKernel, (leaves.Count + 63) / 64, 1, 1);
            }
            visibleBuffer.SetCounterValue(0);
            cullingShader.SetBuffer(compactVisibleKernel, "_InputPatches", inputBuffer);
            cullingShader.SetBuffer(compactVisibleKernel, VisibilityFlagsId, visibilityFlagsBuffer);
            cullingShader.SetBuffer(compactVisibleKernel, "_VisiblePatches", visibleBuffer);
            cullingShader.SetInt(PatchCountId, leaves.Count);
            cullingShader.Dispatch(compactVisibleKernel, (leaves.Count + 63) / 64, 1, 1);
            ComputeBuffer.CopyCount(visibleBuffer, argsBuffer, sizeof(uint));

            runtimeMaterial.SetBuffer(PatchBufferId, visibleBuffer);
            runtimeMaterial.SetVector(CameraRelativeId, relativeCenter);
            runtimeMaterial.SetFloat(PlanetRadiusId, radius);
            runtimeMaterial.SetFloat(MaxHeightId, maxHeight);
            runtimeMaterial.SetVector(NoiseParamsId, noiseParams);
            runtimeMaterial.SetVector(CameraPositionId, cameraOnPlanet);
            runtimeMaterial.SetMatrix(PlanetObjectToWorldId, transform.localToWorldMatrix);
            runtimeMaterial.SetVector(PlanetWorldPositionId, transform.position);
            runtimeMaterial.SetPass(0);
            var drawBounds = new Bounds(transform.position, Vector3.one * (2f * (radius + maxHeight)));
            global::UnityEngine.Graphics.DrawMeshInstancedIndirect(gridMesh, 0, runtimeMaterial, drawBounds, argsBuffer,
                0, null, UnityEngine.Rendering.ShadowCastingMode.On, true, gameObject.layer, camera);
        }

        private List<Camera> GetDecisionCameras(Camera observerCamera)
        {
            var cameras = new List<Camera>(4);
            Camera[] allCameras = Camera.allCameras;
            for (int i = 0; i < allCameras.Length; i++)
            {
                Camera candidate = allCameras[i];
                if (candidate != null && candidate.enabled && candidate.cameraType == CameraType.Game)
                    cameras.Add(candidate);
            }
            if (cameras.Count == 0 && observerCamera != null)
                cameras.Add(observerCamera);
            return cameras;
        }

        private void BuildVisibleLeafList(List<Camera> cameras)
        {
            leaves.Clear();
            for (int face = 0; face < 6; face++) Subdivide(face, Vector2.zero, 1f, 0, cameras);
            BalanceInternalLodTransitions();
        }

        private void BalanceInternalLodTransitions()
        {
            // Keep adjacent patches on the same face within one level. This gives
            // the edge morph in the terrain shader a valid coarser neighbour and
            // prevents T-junctions from becoming visible cracks.
            bool changed;
            do
            {
                changed = TryFindInternalLodImbalance(out int splitIndex);
                if (changed)
                {
                    SplitPatch(splitIndex);
                }
            }
            while (changed);
        }

        private struct EdgeKey : IEquatable<EdgeKey>
        {
            public int face, axis, coordinate, segment;

            public EdgeKey(int face, int axis, int coordinate, int segment)
            {
                this.face = face; this.axis = axis; this.coordinate = coordinate; this.segment = segment;
            }

            public bool Equals(EdgeKey other)
            { return face == other.face && axis == other.axis && coordinate == other.coordinate && segment == other.segment; }

            public override bool Equals(object obj)
            { return obj is EdgeKey && Equals((EdgeKey)obj); }

            public override int GetHashCode()
            { unchecked { return (((face * 397 + axis) * 397 + coordinate) * 397) + segment; } }
        }

        private struct EdgeInfo
        {
            public int index;
            public int level;
            public EdgeInfo(int index, int level) { this.index = index; this.level = level; }
        }

        private bool TryFindInternalLodImbalance(out int splitIndex)
        {
            splitIndex = -1;
            int gridSize = 1 << maxLod;
            var edges = new Dictionary<EdgeKey, EdgeInfo>(leaves.Count * 4);
            for (int i = 0; i < leaves.Count; i++)
            {
                Patch patch = leaves[i];
                int face = (int)patch.faceLevel.x;
                int level = (int)patch.faceLevel.y;
                int x0 = Mathf.RoundToInt(patch.uvBounds.x * gridSize);
                int y0 = Mathf.RoundToInt(patch.uvBounds.y * gridSize);
                int span = Mathf.Max(1, Mathf.RoundToInt((patch.uvBounds.z - patch.uvBounds.x) * gridSize));
                int x1 = x0 + span, y1 = y0 + span;
                if (TryRegisterEdges(edges, i, face, level, 0, x0, y0, span, out splitIndex) ||
                    TryRegisterEdges(edges, i, face, level, 0, x1, y0, span, out splitIndex) ||
                    TryRegisterEdges(edges, i, face, level, 1, y0, x0, span, out splitIndex) ||
                    TryRegisterEdges(edges, i, face, level, 1, y1, x0, span, out splitIndex))
                    return true;
            }
            return false;
        }

        private static bool TryRegisterEdges(Dictionary<EdgeKey, EdgeInfo> edges, int index, int face, int level,
            int axis, int coordinate, int segmentStart, int segmentCount, out int splitIndex)
        {
            splitIndex = -1;
            for (int segment = segmentStart; segment < segmentStart + segmentCount; segment++)
            {
                var key = new EdgeKey(face, axis, coordinate, segment);
                if (!edges.TryGetValue(key, out EdgeInfo other))
                {
                    edges.Add(key, new EdgeInfo(index, level));
                    continue;
                }
                if (Mathf.Abs(level - other.level) > 1)
                {
                    splitIndex = level < other.level ? index : other.index;
                    return true;
                }
            }
            return false;
        }

        private void SplitPatch(int index)
        {
            Patch patch = leaves[index];
            Vector2 min = new Vector2(patch.uvBounds.x, patch.uvBounds.y);
            float size = patch.uvBounds.z - patch.uvBounds.x;
            int level = (int)patch.faceLevel.y + 1;
            int face = (int)patch.faceLevel.x;
            leaves.RemoveAt(index);
            float half = size * 0.5f;
            AddLeaf(face, min, half, level);
            AddLeaf(face, min + new Vector2(half, 0f), half, level);
            AddLeaf(face, min + new Vector2(0f, half), half, level);
            AddLeaf(face, min + new Vector2(half, half), half, level);
        }

        private void Subdivide(int face, Vector2 min, float size, int level, List<Camera> cameras)
        {
            Vector3 centerDir = CubeToSphere(face, min + Vector2.one * (size * 0.5f));
            float patchSize = radius * size * 1.45f;
            bool split = false;
            for (int i = 0; i < cameras.Count; i++)
            {
                Camera camera = cameras[i];
                float distance = Mathf.Max(0.01f, Vector3.Distance(camera.transform.position, transform.position + centerDir * radius) - maxHeight);
                float projected = patchSize / distance * camera.pixelHeight / (2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f));
                split |= projected > screenSpaceError * GridResolution * 2f;
            }
            split &= level < maxLod;
            if (!split)
            {
                AddLeaf(face, min, size, level);
                return;
            }
            float half = size * 0.5f;
            Subdivide(face, min, half, level + 1, cameras);
            Subdivide(face, min + new Vector2(half, 0f), half, level + 1, cameras);
            Subdivide(face, min + new Vector2(0f, half), half, level + 1, cameras);
            Subdivide(face, min + new Vector2(half, half), half, level + 1, cameras);
        }

        private void AddLeaf(int face, Vector2 min, float size, int level)
        {
            Vector3 centerDir = CubeToSphere(face, min + Vector2.one * (size * 0.5f));
            float faceScale = 1f / (1 << level);
            float patchRadius = radius * size * 1.45f;
            leaves.Add(new Patch
            {
                faceLevel = new Vector4(face, level, 0f, 0f),
                uvBounds = new Vector4(min.x, min.y, min.x + size, min.y + size),
                offsetScale = new Vector4(min.x, min.y, faceScale, size),
                centerRadius = new Vector4(centerDir.x * radius, centerDir.y * radius, centerDir.z * radius, patchRadius)
            });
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
            if (inputBuffer != null && inputBuffer.count >= count) { visibleBuffer.SetCounterValue(0); return; }
            ReleasePatchBuffers();
            int capacity = Mathf.NextPowerOfTwo(count);
            inputBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Structured);
            visibleBuffer = new ComputeBuffer(capacity, PatchStride, ComputeBufferType.Append);
            visibilityFlagsBuffer = new ComputeBuffer(capacity, sizeof(uint), ComputeBufferType.Structured);
            visibleBuffer.SetCounterValue(0);
        }

        private Mesh BuildGridMesh()
        {
            var mesh = new Mesh { name = "Planet 33x33 Reusable Grid" };
            var vertices = new Vector3[GridResolution * GridResolution];
            var uv = new Vector2[vertices.Length];
            int[] indices = new int[(GridResolution - 1) * (GridResolution - 1) * 6];
            for (int y = 0; y < GridResolution; y++) for (int x = 0; x < GridResolution; x++)
            { int i = y * GridResolution + x; uv[i] = new Vector2((float)x / (GridResolution - 1), (float)y / (GridResolution - 1)); vertices[i] = new Vector3(uv[i].x, uv[i].y, 0f); }
            int k = 0;
            for (int y = 0; y < GridResolution - 1; y++) for (int x = 0; x < GridResolution - 1; x++)
            // Unity treats clockwise triangles as front-facing. Reverse the grid
            // winding so the six cube-face mappings render from outside the sphere.
            { int i = y * GridResolution + x; indices[k++] = i; indices[k++] = i + 1; indices[k++] = i + GridResolution; indices[k++] = i + 1; indices[k++] = i + GridResolution + 1; indices[k++] = i + GridResolution; }
            mesh.vertices = vertices; mesh.uv = uv; mesh.SetIndices(indices, MeshTopology.Triangles, 0); mesh.UploadMeshData(true); return mesh;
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
