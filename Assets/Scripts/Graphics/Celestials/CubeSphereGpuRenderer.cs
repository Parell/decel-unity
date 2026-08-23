using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Decel
{
    /// <summary>
    /// GPU-only counterpart to CubeSphereBinaryTree. CPU work is limited to LOD selection
    /// and compact patch records; terrain vertices and displacement are generated in the shader.
    /// </summary>
    public class CubeSphereGpuRenderer : MonoBehaviour
    {
        [SerializeField] private float radius = 1;
        [SerializeField] private int maxDepth = 20;
        [SerializeField] private int minDistance = 2;
        [SerializeField] private int maxDistance = 10000;
        [SerializeField] private float exponent = 1;
        [SerializeField, Range(2, 64)] private int gridResolution = 16;
        [SerializeField] private Material terrainMaterial;

        [Header("LOD Geomorphing")]
        [SerializeField, Min(0f)] private float morphDuration = 0.25f;
        [SerializeField, Range(0f, 0.5f)] private float lodHysteresis = 0.15f;
        [SerializeField] private bool debugSeamConstraints;

        [Header("GPU Terrain Noise")]
        [SerializeField] private int noiseSeed = 1337;
        [SerializeField, Min(0.00001f)] private float noiseFrequency = 0.005f;
        [SerializeField, Min(0f)] private float noiseAmplitude = 0.05f;

        [Header("GPU Patch Culling")]
        [SerializeField] private bool frustumCulling = true;
        [SerializeField] private bool horizonCulling = true;
        [SerializeField, Min(0f)] private float horizonClearance = 0.01f;
        [SerializeField] private ComputeShader horizonCullingShader;

        private readonly List<Triangle> faces = new List<Triangle>();
        private readonly HashSet<Triangle> activeFaces = new HashSet<Triangle>();
        private readonly List<Triangle> pendingMerges = new List<Triangle>();
        private readonly List<Triangle> trianglesToSplit = new List<Triangle>();
        private readonly List<Triangle> trianglesToMerge = new List<Triangle>();
        private readonly List<Vector3> vertexPool = new List<Vector3>();
        private readonly Dictionary<Vector3, int> allVertices = new Dictionary<Vector3, int>();
        private readonly HashSet<int> activeVertices = new HashSet<int>();
        private double[] thresholdsSquared;
        private Camera renderingCamera;
        private Transform cameraTransform;
        private Vector3 previousCameraPosition;
        private Mesh patchMesh;
        private MeshRenderer meshRenderer;
        private ComputeBuffer instanceBuffer;
        private ComputeBuffer visiblePatchIndexBuffer;
        private ComputeBuffer argsBuffer;
        private Material runtimeMaterial;
        private ComputeShader runtimeHorizonCullingShader;
        private MaterialPropertyBlock properties;
        private readonly uint[] drawArgs = new uint[5];
        private readonly Plane[] frustumPlanes = new Plane[6];
        private readonly Vector4[] frustumPlaneVectors = new Vector4[6];
        private int horizonCullKernel = -1;
        private int activePatchCount;
        private bool argsContainCulledCount;
        private bool lodDirty = true;

        [StructLayout(LayoutKind.Sequential)]
        private struct GpuPatch
        {
            public Vector3 a;
            public Vector3 b;
            public Vector3 c;
            public float depth;
            public Vector3 parentA;
            public Vector3 parentB;
            public Vector3 parentC;
            public Vector2 parentUvA;
            public Vector2 parentUvB;
            public Vector2 parentUvC;
            public float morphStart;
            public float morphFrom;
            public float morphTo;
        }

        private void Start()
        {
            renderingCamera = Camera.main;
            if (!renderingCamera) { enabled = false; return; }
            cameraTransform = renderingCamera.transform;
            meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer) { meshRenderer.enabled = false; }

            Shader shader = Shader.Find("Decel/CubeSphereGpuTerrain");
            runtimeMaterial = terrainMaterial ? terrainMaterial : (shader ? new Material(shader) : null);
            if (!runtimeMaterial)
            {
                Debug.LogError("CubeSphereGpuRenderer requires Decel/CubeSphereGpuTerrain.", this);
                enabled = false;
                return;
            }

            CreateThresholds();
            CreateCubeSphere();
            patchMesh = CreatePatchMesh(gridResolution);
            properties = new MaterialPropertyBlock();
            runtimeMaterial.SetFloat("_Radius", radius);
            runtimeMaterial.SetFloat("_NoiseFrequency", noiseFrequency);
            runtimeMaterial.SetFloat("_NoiseAmplitude", noiseAmplitude);
            runtimeMaterial.SetFloat("_NoiseSeed", noiseSeed);
            runtimeMaterial.SetFloat("_PatchResolution", gridResolution);
            runtimeMaterial.SetFloat("_MorphDuration", morphDuration);
            runtimeMaterial.SetMatrix("_PlanetLocalToWorld", transform.localToWorldMatrix);

            ComputeShader cullingAsset = horizonCullingShader
                ? horizonCullingShader
                : Resources.Load<ComputeShader>("Shaders/CubeSphereHorizonCulling");
            if ((frustumCulling || horizonCulling) && SystemInfo.supportsComputeShaders && cullingAsset)
            {
                runtimeHorizonCullingShader = Instantiate(cullingAsset);
                horizonCullKernel = runtimeHorizonCullingShader.FindKernel("HorizonCull");
            }
            else if (frustumCulling || horizonCulling)
            {
                Debug.LogWarning("GPU patch culling is unavailable; all terrain patches will be drawn.", this);
            }
            UpdateGpuInstances();
        }

        private void Update()
        {
            if (CompletePendingMerges())
            {
                lodDirty = true;
                UpdateGpuInstances();
            }
            if (HasActiveMorphs()) { return; }
            if (!lodDirty && (cameraTransform.position - previousCameraPosition).sqrMagnitude <= 5f) { return; }

            bool updateInstances = false;
            foreach (Triangle triangle in activeFaces)
            {
                Vector3 center = (vertexPool[triangle.v1] + vertexPool[triangle.v2] + vertexPool[triangle.v3]) * (0.33333f * radius);
                float distanceSquared = (cameraTransform.position - (transform.position + center)).sqrMagnitude;
                if (ShouldSplit(triangle, distanceSquared)) { trianglesToSplit.Add(triangle); }
                else if (triangle.parent != null && ShouldMerge(triangle.parent)) { trianglesToMerge.Add(triangle.parent); }
            }

            float transitionStart = Time.time;
            if (trianglesToSplit.Count > 0)
            {
                HashSet<Triangle> activatedThisBatch = new HashSet<Triangle>();
                for (int i = 0; i < trianglesToSplit.Count; i++)
                {
                    updateInstances |= SplitFace(trianglesToSplit[i], transitionStart, activatedThisBatch);
                }
                updateInstances |= EnforceSeamConstraints(transitionStart, activatedThisBatch);
            }
            else if (trianglesToMerge.Count > 0)
            {
                updateInstances = BeginSafeMerges(transitionStart);
            }

            trianglesToSplit.Clear();
            trianglesToMerge.Clear();
            previousCameraPosition = cameraTransform.position;
            lodDirty = updateInstances;
            if (updateInstances)
            {
                if (debugSeamConstraints) { ValidateSeamConstraints(); }
                UpdateGpuInstances();
            }
        }

        private void LateUpdate()
        {
            DrawGpuInstances();
        }

        private void CreateThresholds()
        {
            thresholdsSquared = new double[Mathf.Max(1, maxDepth)];
            float ratio = Mathf.Log(maxDistance / (float)minDistance);
            for (int i = 0; i < thresholdsSquared.Length; i++)
            {
                float t = thresholdsSquared.Length == 1 ? 0f : i / (float)(thresholdsSquared.Length - 1);
                float distance = minDistance * Mathf.Exp(ratio * t * exponent);
                double threshold = Mathf.Round(distance);
                thresholdsSquared[thresholdsSquared.Length - 1 - i] = threshold * threshold;
            }
        }

        private void CreateCubeSphere()
        {
            int v0 = CreateVertex(new Vector3(-1, -1, -1).normalized);
            int v1 = CreateVertex(new Vector3(1, -1, -1).normalized);
            int v2 = CreateVertex(new Vector3(-1, 1, -1).normalized);
            int v3 = CreateVertex(new Vector3(1, 1, -1).normalized);
            int v4 = CreateVertex(new Vector3(-1, -1, 1).normalized);
            int v5 = CreateVertex(new Vector3(1, -1, 1).normalized);
            int v6 = CreateVertex(new Vector3(-1, 1, 1).normalized);
            int v7 = CreateVertex(new Vector3(1, 1, 1).normalized);
            faces.AddRange(new[]
            {
                new Triangle(0, null, 0, v0, v2, v3), new Triangle(1, null, 0, v3, v1, v0),
                new Triangle(2, null, 0, v6, v5, v7), new Triangle(3, null, 0, v4, v5, v6),
                new Triangle(4, null, 0, v6, v2, v0), new Triangle(5, null, 0, v0, v4, v6),
                new Triangle(6, null, 0, v1, v3, v5), new Triangle(7, null, 0, v3, v7, v5),
                new Triangle(8, null, 0, v6, v3, v2), new Triangle(9, null, 0, v6, v7, v3),
                new Triangle(10, null, 0, v5, v4, v0), new Triangle(11, null, 0, v1, v5, v0)
            });
            for (int i = 0; i < faces.Count; i++)
            {
                Triangle face = faces[i];
                GetLongestEdgeMidpoint(face.v1, face.v2, face.v3, out _, out face.splitEdge);
                activeFaces.Add(face);
            }
        }

        private bool ShouldSplit(Triangle triangle, float distanceSquared)
        {
            if (triangle.depth >= thresholdsSquared.Length - 1) { return false; }
            double splitScale = 1.0 - lodHysteresis;
            return distanceSquared < thresholdsSquared[triangle.depth + 1] * splitScale * splitScale;
        }

        private bool ShouldMerge(Triangle parent)
        {
            int childDepth = parent.depth + 1;
            if (childDepth >= thresholdsSquared.Length) { return false; }
            Vector3 center = (vertexPool[parent.v1] + vertexPool[parent.v2] + vertexPool[parent.v3]) * (0.33333f * radius);
            float distanceSquared = (cameraTransform.position - (transform.position + center)).sqrMagnitude;
            double mergeScale = 1.0 + lodHysteresis;
            return distanceSquared > thresholdsSquared[childDepth] * mergeScale * mergeScale;
        }

        private bool HasActiveMorphs()
        {
            if (morphDuration <= 0f) { return false; }
            float now = Time.time;
            if (pendingMerges.Count > 0) { return true; }
            foreach (Triangle face in activeFaces)
            {
                if (face.IsMorphing(now, morphDuration)) { return true; }
            }
            return false;
        }

        private bool CompletePendingMerges()
        {
            bool changed = false;
            float now = Time.time;
            for (int i = pendingMerges.Count - 1; i >= 0; i--)
            {
                Triangle parent = pendingMerges[i];
                if (now - parent.morphStart < morphDuration) { continue; }
                parent.leftChild.active = false;
                parent.rightChild.active = false;
                parent.active = true;
                parent.mergePending = false;
                parent.SetMorph(1f, 1f, now);
                activeFaces.Remove(parent.leftChild);
                activeFaces.Remove(parent.rightChild);
                activeFaces.Add(parent);
                pendingMerges.RemoveAt(i);
                changed = true;
            }
            return changed;
        }

        private bool BeginSafeMerges(float transitionStart)
        {
            HashSet<Triangle> candidates = new HashSet<Triangle>();
            for (int i = 0; i < trianglesToMerge.Count; i++)
            {
                Triangle parent = trianglesToMerge[i];
                if (CanMerge(parent)) { candidates.Add(parent); }
            }

            Dictionary<Triangle, int> candidateMidpoints = new Dictionary<Triangle, int>(candidates.Count);
            Dictionary<int, bool> seamSafety = new Dictionary<int, bool>(candidates.Count);
            foreach (Triangle candidate in candidates)
            {
                int midpoint = GetSplitEdgeMidpoint(candidate, out _);
                if (midpoint == -1) { continue; }
                candidateMidpoints[candidate] = midpoint;
                seamSafety[midpoint] = true;
            }

            foreach (Triangle face in activeFaces)
            {
                CheckMergeSeam(face.v1, face, seamSafety, candidates);
                CheckMergeSeam(face.v2, face, seamSafety, candidates);
                CheckMergeSeam(face.v3, face, seamSafety, candidates);
            }

            List<Triangle> safe = new List<Triangle>(candidates.Count);
            foreach (KeyValuePair<Triangle, int> entry in candidateMidpoints)
            {
                if (seamSafety[entry.Value]) { safe.Add(entry.Key); }
            }

            for (int i = 0; i < safe.Count; i++)
            {
                Triangle parent = safe[i];
                parent.mergePending = true;
                parent.morphStart = transitionStart;
                ConfigureMergeMorph(parent.leftChild, parent);
                ConfigureMergeMorph(parent.rightChild, parent);
                parent.leftChild.SetMorph(1f, 0f, transitionStart);
                parent.rightChild.SetMorph(1f, 0f, transitionStart);
                pendingMerges.Add(parent);
            }
            return safe.Count > 0;
        }

        private static void CheckMergeSeam(int vertex, Triangle face, Dictionary<int, bool> seamSafety,
            HashSet<Triangle> candidates)
        {
            if (!seamSafety.TryGetValue(vertex, out bool safe) || !safe) { return; }
            if (face.parent == null || !candidates.Contains(face.parent)) { seamSafety[vertex] = false; }
        }

        private static bool CanMerge(Triangle parent)
        {
            if (parent == null || parent.mergePending || parent.leftChild == null || parent.rightChild == null) { return false; }
            if (!parent.leftChild.active || !parent.rightChild.active) { return false; }
            bool leftIsLeaf = parent.leftChild.leftChild == null
                || (!parent.leftChild.leftChild.active && !parent.leftChild.rightChild.active);
            bool rightIsLeaf = parent.rightChild.leftChild == null
                || (!parent.rightChild.leftChild.active && !parent.rightChild.rightChild.active);
            return leftIsLeaf && rightIsLeaf;
        }

        private bool EnforceSeamConstraints(float transitionStart, HashSet<Triangle> activatedThisBatch)
        {
            bool changed = false;
            bool splitAnother;
            do
            {
                splitAnother = false;
                activeVertices.Clear();
                trianglesToSplit.Clear();
                foreach (Triangle face in activeFaces)
                {
                    activeVertices.Add(face.v1);
                    activeVertices.Add(face.v2);
                    activeVertices.Add(face.v3);
                    trianglesToSplit.Add(face);
                }
                for (int i = 0; i < trianglesToSplit.Count; i++)
                {
                    Triangle face = trianglesToSplit[i];
                    if (!HasActiveEdgeMidpoint(face.v1, face.v2)
                        && !HasActiveEdgeMidpoint(face.v2, face.v3)
                        && !HasActiveEdgeMidpoint(face.v3, face.v1)) { continue; }
                    if (SplitFace(face, transitionStart, activatedThisBatch))
                    {
                        changed = true;
                        splitAnother = true;
                    }
                }
            }
            while (splitAnother);
            return changed;
        }

        private void ValidateSeamConstraints()
        {
            activeVertices.Clear();
            foreach (Triangle face in activeFaces)
            {
                activeVertices.Add(face.v1);
                activeVertices.Add(face.v2);
                activeVertices.Add(face.v3);
            }
            foreach (Triangle face in activeFaces)
            {
                if (HasActiveEdgeMidpoint(face.v1, face.v2)
                    || HasActiveEdgeMidpoint(face.v2, face.v3)
                    || HasActiveEdgeMidpoint(face.v3, face.v1))
                {
                    Debug.LogWarning("Cube-sphere geomorph seam constraint left a T-junction.", this);
                    return;
                }
            }
        }

        private bool HasActiveEdgeMidpoint(int v1, int v2)
        {
            Vector3 midpoint = ((vertexPool[v1] + vertexPool[v2]) * 0.5f).normalized;
            return allVertices.TryGetValue(midpoint, out int index) && activeVertices.Contains(index);
        }

        private void UpdateGpuInstances()
        {
            GpuPatch[] patches = new GpuPatch[activeFaces.Count];
            int count = 0;
            foreach (Triangle face in activeFaces)
            {
                Vector3 a = vertexPool[face.v1], b = vertexPool[face.v2], c = vertexPool[face.v3];
                Triangle parent = face.morphSource;
                patches[count++] = new GpuPatch
                {
                    a = a,
                    b = b,
                    c = c,
                    depth = face.depth,
                    parentA = parent == null ? a : vertexPool[parent.v1],
                    parentB = parent == null ? b : vertexPool[parent.v2],
                    parentC = parent == null ? c : vertexPool[parent.v3],
                    parentUvA = face.morphUv1,
                    parentUvB = face.morphUv2,
                    parentUvC = face.morphUv3,
                    morphStart = face.morphStart,
                    morphFrom = face.morphFrom,
                    morphTo = face.morphTo
                };
            }
            EnsureBuffers(count);
            if (count > 0) { instanceBuffer.SetData(patches, 0, 0, count); }
            activePatchCount = count;
            drawArgs[0] = patchMesh.GetIndexCount(0);
            drawArgs[1] = (uint)count;
            drawArgs[2] = patchMesh.GetIndexStart(0);
            drawArgs[3] = patchMesh.GetBaseVertex(0);
            drawArgs[4] = 0;
            argsBuffer.SetData(drawArgs);
            argsContainCulledCount = false;
            Profiler.BeginSample("CubeSphereGpuRenderer.PatchUpload");
            Profiler.EndSample();
        }

        private void DrawGpuInstances()
        {
            if (!patchMesh || !runtimeMaterial || argsBuffer == null) { return; }
            bool usesVisiblePatchIndices = CullVisiblePatches();
            properties.SetBuffer("_Patches", instanceBuffer);
            properties.SetBuffer("_VisiblePatchIndices", visiblePatchIndexBuffer);
            properties.SetFloat("_UseVisiblePatchIndices", usesVisiblePatchIndices ? 1f : 0f);
            properties.SetMatrix("_PlanetLocalToWorld", transform.localToWorldMatrix);
            float outerRadius = Mathf.Abs(radius) * (1f + Mathf.Max(0f, noiseAmplitude));
            Vector3 scale = transform.lossyScale;
            float maxWorldScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            Bounds drawBounds = new Bounds(transform.position, Vector3.one * (outerRadius * maxWorldScale * 2f));
            Graphics.DrawMeshInstancedIndirect(patchMesh, 0, runtimeMaterial, drawBounds, argsBuffer, 0, properties, ShadowCastingMode.Off, false, gameObject.layer, null, LightProbeUsage.Off);
        }

        private bool CullVisiblePatches()
        {
            if (runtimeHorizonCullingShader == null || activePatchCount == 0)
            {
                RestoreUnculledInstanceCount();
                return false;
            }

            float terrainRadius = Mathf.Abs(radius);
            float amplitude = Mathf.Max(0f, noiseAmplitude);
            float innerRadius = terrainRadius * Mathf.Max(0f, 1f - amplitude);
            float outerRadius = terrainRadius * (1f + amplitude);
            Vector3 cameraLocalPosition = transform.InverseTransformPoint(cameraTransform.position);
            float cameraDistance = cameraLocalPosition.magnitude;
            float occluderRadius = Mathf.Min(innerRadius, cameraDistance - horizonClearance);
            bool useHorizonCulling = horizonCulling && occluderRadius > Mathf.Epsilon && cameraDistance > Mathf.Epsilon;
            bool useFrustumCulling = frustumCulling && renderingCamera;

            if (!useHorizonCulling && !useFrustumCulling)
            {
                RestoreUnculledInstanceCount();
                return false;
            }

            float innerOverCamera = useHorizonCulling ? Mathf.Clamp01(occluderRadius / cameraDistance) : 0f;
            float innerOverOuter = useHorizonCulling ? Mathf.Clamp01(occluderRadius / outerRadius) : 0f;
            float horizonDot = innerOverCamera * innerOverOuter
                - Mathf.Sqrt(1f - innerOverCamera * innerOverCamera)
                * Mathf.Sqrt(1f - innerOverOuter * innerOverOuter);

            if (useFrustumCulling)
            {
                GeometryUtility.CalculateFrustumPlanes(renderingCamera, frustumPlanes);
                for (int i = 0; i < frustumPlanes.Length; i++)
                {
                    Plane plane = frustumPlanes[i];
                    frustumPlaneVectors[i] = new Vector4(plane.normal.x, plane.normal.y, plane.normal.z, plane.distance);
                }
            }

            Vector3 scale = transform.lossyScale;
            float maxWorldScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            visiblePatchIndexBuffer.SetCounterValue(0);
            runtimeHorizonCullingShader.SetInt("_PatchCount", activePatchCount);
            runtimeHorizonCullingShader.SetInt("_UseFrustumCulling", useFrustumCulling ? 1 : 0);
            runtimeHorizonCullingShader.SetInt("_UseHorizonCulling", useHorizonCulling ? 1 : 0);
            runtimeHorizonCullingShader.SetFloat("_InnerTerrainRadius", innerRadius);
            runtimeHorizonCullingShader.SetFloat("_OuterTerrainRadius", outerRadius);
            runtimeHorizonCullingShader.SetFloat("_MaxWorldScale", maxWorldScale);
            runtimeHorizonCullingShader.SetFloat("_HorizonDot", horizonDot);
            runtimeHorizonCullingShader.SetVector("_CameraDirection", useHorizonCulling
                ? cameraLocalPosition / cameraDistance
                : Vector3.forward);
            runtimeHorizonCullingShader.SetMatrix("_PlanetLocalToWorld", transform.localToWorldMatrix);
            runtimeHorizonCullingShader.SetVectorArray("_FrustumPlanes", frustumPlaneVectors);
            runtimeHorizonCullingShader.SetBuffer(horizonCullKernel, "_SourcePatches", instanceBuffer);
            runtimeHorizonCullingShader.SetBuffer(horizonCullKernel, "_VisiblePatchIndices", visiblePatchIndexBuffer);
            runtimeHorizonCullingShader.Dispatch(horizonCullKernel, (activePatchCount + 63) / 64, 1, 1);
            ComputeBuffer.CopyCount(visiblePatchIndexBuffer, argsBuffer, sizeof(uint));
            argsContainCulledCount = true;
            return true;
        }

        private void RestoreUnculledInstanceCount()
        {
            if (!argsContainCulledCount) { return; }
            drawArgs[1] = (uint)activePatchCount;
            argsBuffer.SetData(drawArgs);
            argsContainCulledCount = false;
        }

        private void EnsureBuffers(int count)
        {
            int capacity = Mathf.Max(1, count);
            if (instanceBuffer == null || instanceBuffer.count < capacity)
            {
                if (instanceBuffer != null) { instanceBuffer.Release(); }
                if (visiblePatchIndexBuffer != null) { visiblePatchIndexBuffer.Release(); }
                instanceBuffer = new ComputeBuffer(capacity, Marshal.SizeOf(typeof(GpuPatch)), ComputeBufferType.Structured);
                visiblePatchIndexBuffer = new ComputeBuffer(capacity, sizeof(uint), ComputeBufferType.Append);
            }
            if (argsBuffer == null) { argsBuffer = new ComputeBuffer(1, sizeof(uint) * 5, ComputeBufferType.IndirectArguments); }
        }


        private Mesh CreatePatchMesh(int resolution)
        {
            resolution = Mathf.Max(2, resolution);
            List<Vector3> positions = new List<Vector3>();
            List<Vector2> coordinates = new List<Vector2>();
            List<int> indices = new List<int>();
            int[,] vertexIndices = new int[resolution + 1, resolution + 1];
            for (int row = 0; row <= resolution; row++)
            {
                for (int column = 0; column <= resolution - row; column++)
                {
                    vertexIndices[row, column] = positions.Count;
                    positions.Add(Vector3.zero);
                    coordinates.Add(new Vector2(column / (float)resolution, row / (float)resolution));
                }
            }
            for (int row = 0; row < resolution; row++)
            {
                for (int column = 0; column < resolution - row; column++)
                {
                    int a = vertexIndices[row, column], b = vertexIndices[row, column + 1], c = vertexIndices[row + 1, column];
                    indices.Add(a); indices.Add(b); indices.Add(c);
                    if (column < resolution - row - 1) { int d = vertexIndices[row + 1, column + 1]; indices.Add(b); indices.Add(d); indices.Add(c); }
                }
            }
            Mesh result = new Mesh { name = "CubeSphere GPU Patch Grid", indexFormat = IndexFormat.UInt32 };
            result.SetVertices(positions); result.SetUVs(0, coordinates); result.SetIndices(indices, MeshTopology.Triangles, 0, false);
            result.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            return result;
        }

        private int CreateVertex(Vector3 position)
        {
            if (allVertices.TryGetValue(position, out int index)) { return index; }
            index = vertexPool.Count;
            vertexPool.Add(position);
            allVertices[position] = index;
            return index;
        }

        private int GetLongestEdgeMidpoint(int v1, int v2, int v3, out Vector3 midpoint, out int edge)
        {
            Vector3 a = vertexPool[v1], b = vertexPool[v2], c = vertexPool[v3];
            float edge1 = (a - b).sqrMagnitude, edge2 = (b - c).sqrMagnitude, edge3 = (c - a).sqrMagnitude;
            if (edge1 >= edge2 && edge1 >= edge3) { midpoint = ((a + b) * 0.5f).normalized; edge = 1; }
            else if (edge2 >= edge1 && edge2 >= edge3) { midpoint = ((b + c) * 0.5f).normalized; edge = 2; }
            else { midpoint = ((c + a) * 0.5f).normalized; edge = 3; }
            return allVertices.TryGetValue(midpoint, out int index) ? index : -1;
        }

        private int GetSplitEdgeMidpoint(Triangle triangle, out Vector3 midpoint)
        {
            int edgeV1;
            int edgeV2;
            if (triangle.splitEdge == 1) { edgeV1 = triangle.v1; edgeV2 = triangle.v2; }
            else if (triangle.splitEdge == 2) { edgeV1 = triangle.v2; edgeV2 = triangle.v3; }
            else { edgeV1 = triangle.v3; edgeV2 = triangle.v1; }
            midpoint = ((vertexPool[edgeV1] + vertexPool[edgeV2]) * 0.5f).normalized;
            return allVertices.TryGetValue(midpoint, out int index) ? index : -1;
        }

        private static Vector2 MapToMorphSource(Triangle triangle, Vector2 uv)
        {
            return triangle.morphUv1 * (1f - uv.x - uv.y)
                + triangle.morphUv2 * uv.x + triangle.morphUv3 * uv.y;
        }

        private static void ConfigureMergeMorph(Triangle child, Triangle parent)
        {
            child.morphSource = parent;
            child.morphUv1 = child.parentUv1;
            child.morphUv2 = child.parentUv2;
            child.morphUv3 = child.parentUv3;
        }

        private static void ConfigureSplitMorph(Triangle child, Triangle parent, bool inheritSource)
        {
            if (inheritSource)
            {
                child.morphSource = parent.morphSource;
                child.morphUv1 = MapToMorphSource(parent, child.parentUv1);
                child.morphUv2 = MapToMorphSource(parent, child.parentUv2);
                child.morphUv3 = MapToMorphSource(parent, child.parentUv3);
                return;
            }
            child.morphSource = parent;
            child.morphUv1 = child.parentUv1;
            child.morphUv2 = child.parentUv2;
            child.morphUv3 = child.parentUv3;
        }

        private bool SplitFace(Triangle triangle, float transitionStart, HashSet<Triangle> activatedThisBatch)
        {
            if (!triangle.active || triangle.depth >= thresholdsSquared.Length - 1) { return false; }
            bool inheritSource = activatedThisBatch.Contains(triangle);
            if (triangle.leftChild != null)
            {
                triangle.active = false;
                triangle.leftChild.active = true;
                triangle.rightChild.active = true;
                activeFaces.Remove(triangle);
                activeFaces.Add(triangle.leftChild);
                activeFaces.Add(triangle.rightChild);
                ConfigureSplitMorph(triangle.leftChild, triangle, inheritSource);
                ConfigureSplitMorph(triangle.rightChild, triangle, inheritSource);
                triangle.leftChild.SetMorph(0f, 1f, transitionStart);
                triangle.rightChild.SetMorph(0f, 1f, transitionStart);
                activatedThisBatch.Add(triangle.leftChild);
                activatedThisBatch.Add(triangle.rightChild);
                return true;
            }
            Vector3 midpoint;
            int edge = triangle.splitEdge;
            int midIndex = GetSplitEdgeMidpoint(triangle, out midpoint);
            if (midIndex == -1) { midIndex = CreateVertex(midpoint); }
            int nextIndex = faces.Count;
            Triangle leftChild, rightChild;
            if (edge == 1)
            {
                leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midIndex,
                    new Vector2(0f, 1f), Vector2.zero, new Vector2(0.5f, 0f));
                rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midIndex,
                    new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0f));
            }
            else if (edge == 2)
            {
                leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midIndex,
                    Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f));
                rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midIndex,
                    new Vector2(0f, 1f), Vector2.zero, new Vector2(0.5f, 0.5f));
            }
            else
            {
                leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midIndex,
                    new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f));
                rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midIndex,
                    Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 0.5f));
            }
            faces.Add(leftChild); faces.Add(rightChild);
            triangle.leftChild = leftChild; triangle.rightChild = rightChild; triangle.active = false;
            activeFaces.Remove(triangle);
            activeFaces.Add(leftChild);
            activeFaces.Add(rightChild);
            ConfigureSplitMorph(leftChild, triangle, inheritSource);
            ConfigureSplitMorph(rightChild, triangle, inheritSource);
            leftChild.SetMorph(0f, 1f, transitionStart);
            rightChild.SetMorph(0f, 1f, transitionStart);
            activatedThisBatch.Add(leftChild);
            activatedThisBatch.Add(rightChild);
            return true;
        }

        private void OnDestroy()
        {
            if (instanceBuffer != null) { instanceBuffer.Release(); }
            if (visiblePatchIndexBuffer != null) { visiblePatchIndexBuffer.Release(); }
            if (argsBuffer != null) { argsBuffer.Release(); }
            if (patchMesh) { Destroy(patchMesh); }
            if (runtimeMaterial && runtimeMaterial != terrainMaterial) { Destroy(runtimeMaterial); }
            if (runtimeHorizonCullingShader) { Destroy(runtimeHorizonCullingShader); }
        }

        private class Triangle
        {
            public int v1, v2, v3, depth, splitEdge = 1;
            public bool active = true;
            public bool mergePending;
            public Triangle parent, leftChild, rightChild;
            public Triangle morphSource;
            public Vector2 parentUv1, parentUv2, parentUv3;
            public Vector2 morphUv1, morphUv2, morphUv3;
            public float morphStart;
            public float morphFrom = 1f;
            public float morphTo = 1f;

            public Triangle(int index, Triangle parent, int depth, int v1, int v2, int v3,
                Vector2? parentUv1 = null, Vector2? parentUv2 = null, Vector2? parentUv3 = null)
            {
                this.parent = parent;
                this.depth = depth;
                this.v1 = v1;
                this.v2 = v2;
                this.v3 = v3;
                this.parentUv1 = parentUv1 ?? Vector2.zero;
                this.parentUv2 = parentUv2 ?? new Vector2(1f, 0f);
                this.parentUv3 = parentUv3 ?? new Vector2(0f, 1f);
                morphSource = parent;
                morphUv1 = this.parentUv1;
                morphUv2 = this.parentUv2;
                morphUv3 = this.parentUv3;
            }

            public void SetMorph(float from, float to, float start)
            {
                morphFrom = from;
                morphTo = to;
                morphStart = start;
            }

            public bool IsMorphing(float now, float duration)
            {
                return !Mathf.Approximately(morphFrom, morphTo) && now - morphStart < duration;
            }
        }
    }
}
