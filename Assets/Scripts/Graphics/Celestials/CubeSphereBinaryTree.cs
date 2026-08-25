using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Decel
{
    public class CubeSphereBinaryTree : MonoBehaviour
    {
        [SerializeField] private float radius = 1;
        [SerializeField] private int maxDepth = 20;
        [SerializeField] private int minDistance = 2;
        [SerializeField] private int maxDistance = 10000;
        [SerializeField] private float exponent = 1;
        [SerializeField] private bool updateCollider;

        [Header("Procedural Terrain Noise")]
        [SerializeField] private int noiseSeed = 1337;
        [SerializeField] private FastNoiseLite.NoiseType noiseType = FastNoiseLite.NoiseType.OpenSimplex2;
        [SerializeField] private FastNoiseLite.RotationType3D noiseRotation = FastNoiseLite.RotationType3D.None;
        [SerializeField] private FastNoiseLite.FractalType fractalType = FastNoiseLite.FractalType.FBm;
        [SerializeField, Min(1)] private int fractalOctaves = 3;
        [SerializeField, Min(0.01f)] private float fractalLacunarity = 2f;
        [SerializeField] private float fractalGain = 0.5f;
        [SerializeField] private float fractalWeightedStrength;
        [SerializeField, Min(0f)] private float fractalPingPongStrength = 2f;
        [SerializeField, Min(0.00001f)] private float noiseFrequency = 0.005f;
        [SerializeField, Min(0f)] private float noiseAmplitude = 0.05f;
        [SerializeField] private double[] thresholdsSquared;

        private const int RootLevel = 4;
        private const int MaximumSparseCbtDepth = 40;
        private readonly List<Triangle> activeTriangles = new List<Triangle>();
        private readonly List<long> splitNodes = new List<long>();
        private readonly List<long> mergeNodes = new List<long>();
        private readonly List<Vector3> vertexPool = new List<Vector3>();
        private readonly List<float> vertexHeights = new List<float>();
        private readonly Dictionary<Vector3, int> allVertices = new Dictionary<Vector3, int>();
        private readonly HashSet<int> activeVertices = new HashSet<int>();

        private ConcurrentBinaryTree cbt;
        private RootTriangle[] roots;
        private NativeArray<int> triangles;
        private NativeArray<Vector3> vertices, normals;
        private int vertexCapacity, triangleCapacity, vertexCount, indexCount;
        private Mesh mesh;
        private MeshCollider meshCollider;
        private Transform cameraTransform;
        private Vector3 previousCameraPosition;
        private FastNoiseLite noise;
        private Task meshUpdateTask;

        private int EffectiveMaxDepth => Mathf.Clamp(maxDepth, 1, MaximumSparseCbtDepth);

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            mesh = GetComponent<MeshFilter>().mesh;
            mesh.indexFormat = IndexFormat.UInt32;
            meshCollider = GetComponent<MeshCollider>();
            noise = new FastNoiseLite(noiseSeed);
            ApplyNoiseSettings();
            CreateThresholds();
            CreateCubeSphere();
            RebuildActiveTriangles();
            GetMeshData();
            CreateMesh();
        }

        private void ApplyNoiseSettings()
        {
            noise.SetSeed(noiseSeed);
            noise.SetNoiseType(noiseType);
            noise.SetRotationType3D(noiseRotation);
            noise.SetFractalType(fractalType);
            noise.SetFractalOctaves(fractalOctaves);
            noise.SetFractalLacunarity(fractalLacunarity);
            noise.SetFractalGain(fractalGain);
            noise.SetFractalWeightedStrength(fractalWeightedStrength);
            noise.SetFractalPingPongStrength(fractalPingPongStrength);
            noise.SetFrequency(noiseFrequency);
        }

        [ContextMenu("Create Thresholds")]
        private void CreateThresholds()
        {
            int depthCount = EffectiveMaxDepth;
            thresholdsSquared = new double[depthCount];
            float ratio = Mathf.Log(Mathf.Max(1.00001f, maxDistance / (float)Mathf.Max(1, minDistance)));
            for (int i = 0; i < depthCount; i++)
            {
                float t = depthCount == 1 ? 0 : i / (float)(depthCount - 1);
                float d = minDistance * Mathf.Exp(ratio * t * exponent);
                double threshold = Mathf.Round(d);
                thresholdsSquared[depthCount - 1 - i] = threshold * threshold;
            }
        }

        private void CreateCubeSphere()
        {
            if (maxDepth > MaximumSparseCbtDepth)
            {
                Debug.LogWarning($"{nameof(CubeSphereBinaryTree)} maxDepth {maxDepth} exceeds the sparse CBT limit; using {MaximumSparseCbtDepth}.", this);
            }
            int v0 = CreateVertex(new Vector3(-1, -1, -1).normalized);
            int v1 = CreateVertex(new Vector3(1, -1, -1).normalized);
            int v2 = CreateVertex(new Vector3(-1, 1, -1).normalized);
            int v3 = CreateVertex(new Vector3(1, 1, -1).normalized);
            int v4 = CreateVertex(new Vector3(-1, -1, 1).normalized);
            int v5 = CreateVertex(new Vector3(1, -1, 1).normalized);
            int v6 = CreateVertex(new Vector3(-1, 1, 1).normalized);
            int v7 = CreateVertex(new Vector3(1, 1, 1).normalized);
            roots = new[]
            {
                new RootTriangle(v0, v2, v3), new RootTriangle(v3, v1, v0),
                new RootTriangle(v6, v5, v7), new RootTriangle(v4, v5, v6),
                new RootTriangle(v6, v2, v0), new RootTriangle(v0, v4, v6),
                new RootTriangle(v1, v3, v5), new RootTriangle(v3, v7, v5),
                new RootTriangle(v6, v3, v2), new RootTriangle(v6, v7, v3),
                new RootTriangle(v5, v4, v0), new RootTriangle(v1, v5, v0)
            };
            int cbtDepth = RootLevel + EffectiveMaxDepth - 1;
            cbt = new ConcurrentBinaryTree(cbtDepth);
            // A CBT bitfield needs a complete depth-RootLevel partition. The
            // four unused slots are sentinel leaves so the final real root has
            // the correct zero-run encoding.
            for (int i = 0; i < (1 << RootLevel); i++) { cbt.SetLeaf((1L << RootLevel) + i); }
            cbt.Reduce();
        }

        private void OnDestroy()
        {
            if (vertices.IsCreated) { vertices.Dispose(); }
            if (normals.IsCreated) { normals.Dispose(); }
            if (triangles.IsCreated) { triangles.Dispose(); }
        }

        private void Update()
        {
            if (meshUpdateTask != null && !meshUpdateTask.IsCompleted) { return; }
            if ((cameraTransform.position - previousCameraPosition).sqrMagnitude <= 5) { return; }
            RebuildActiveTriangles();
            splitNodes.Clear();
            mergeNodes.Clear();
            for (int i = 0; i < activeTriangles.Count; i++)
            {
                Triangle triangle = activeTriangles[i];
                Vector3 center = (vertexPool[triangle.v1] + vertexPool[triangle.v2] + vertexPool[triangle.v3]) * (0.33333f * radius);
                int wantedDepth = FindWantedDepth((cameraTransform.position - (transform.position + center)).sqrMagnitude);
                if (wantedDepth > triangle.depth) { splitNodes.Add(triangle.heapId); }
                else if (wantedDepth < triangle.depth) { mergeNodes.Add(triangle.heapId >> 1); }
            }
            for (int i = 0; i < splitNodes.Count; i++) { cbt.SplitNode(splitNodes[i]); }
            for (int i = 0; i < mergeNodes.Count; i++) { TryMerge(mergeNodes[i]); }
            cbt.Reduce();
            EnsureConforming();
            RebuildActiveTriangles();
            meshUpdateTask = UpdateMeshAsync();
            previousCameraPosition = cameraTransform.position;
            splitNodes.Clear();
            mergeNodes.Clear();
        }

        private async Task UpdateMeshAsync()
        {
            await Task.Run(() => GetMeshData());
            CreateMesh();
        }

        private int FindWantedDepth(float distanceSquared)
        {
            int top = 0, bottom = thresholdsSquared.Length - 1;
            while (top <= bottom)
            {
                int mid = (top + bottom) >> 1;
                if (distanceSquared > thresholdsSquared[mid]) { bottom = mid - 1; }
                else if (distanceSquared < thresholdsSquared[mid]) { top = mid + 1; }
                else { return mid; }
            }
            return Mathf.Clamp(bottom, 0, thresholdsSquared.Length - 1);
        }

        private void RebuildActiveTriangles()
        {
            activeTriangles.Clear();
            cbt.EnumerateLeaves(heapId =>
            {
                long rootId = heapId >> (FindMSB(heapId) - RootLevel);
                long rootIndex = rootId - (1L << RootLevel);
                if (rootIndex < 0 || rootIndex >= roots.Length) { return; }
                activeTriangles.Add(DecodeTriangle(heapId));
            });
        }

        private void EnsureConforming()
        {
            bool changed;
            int guard = 0;
            do
            {
                changed = false;
                RebuildActiveTriangles();
                activeVertices.Clear();
                for (int i = 0; i < activeTriangles.Count; i++)
                {
                    Triangle triangle = activeTriangles[i];
                    activeVertices.Add(triangle.v1);
                    activeVertices.Add(triangle.v2);
                    activeVertices.Add(triangle.v3);
                }
                for (int i = 0; i < activeTriangles.Count; i++)
                {
                    Triangle triangle = activeTriangles[i];
                    int midpoint = GetLongestEdgeMidpoint(triangle.v1, triangle.v2, triangle.v3, out _, out _);
                    if (midpoint != -1 && activeVertices.Contains(midpoint) && cbt.SplitNode(triangle.heapId)) { changed = true; }
                }
                if (changed) { cbt.Reduce(); }
            }
            while (changed && ++guard < EffectiveMaxDepth + 2);
        }

        private void TryMerge(long parentId)
        {
            if (parentId < (1L << RootLevel) || !cbt.IsLeaf(parentId * 2) || !cbt.IsLeaf(parentId * 2 + 1)) { return; }
            cbt.MergeNode(parentId);
        }

        private Triangle DecodeTriangle(long heapId)
        {
            int globalDepth = FindMSB(heapId);
            int localDepth = globalDepth - RootLevel;
            long rootId = localDepth == 0 ? heapId : heapId >> localDepth;
            RootTriangle root = roots[(int)(rootId - (1L << RootLevel))];
            int v1 = root.v1, v2 = root.v2, v3 = root.v3;
            for (int bit = localDepth - 1; bit >= 0; bit--)
            {
                int midpoint = GetLongestEdgeMidpoint(v1, v2, v3, out Vector3 midpointPosition, out int edge);
                if (midpoint == -1) { midpoint = CreateVertex(midpointPosition); }
                bool right = (heapId & (1L << bit)) != 0;
                int nextV1, nextV2, nextV3;
                if (!right)
                {
                    if (edge == 1) { nextV1 = v3; nextV2 = v1; nextV3 = midpoint; }
                    else if (edge == 2) { nextV1 = v1; nextV2 = v2; nextV3 = midpoint; }
                    else { nextV1 = v2; nextV2 = v3; nextV3 = midpoint; }
                }
                else
                {
                    if (edge == 1) { nextV1 = v2; nextV2 = v3; nextV3 = midpoint; }
                    else if (edge == 2) { nextV1 = v3; nextV2 = v1; nextV3 = midpoint; }
                    else { nextV1 = v1; nextV2 = v2; nextV3 = midpoint; }
                }
                v1 = nextV1; v2 = nextV2; v3 = nextV3;
            }
            return new Triangle(heapId, localDepth, v1, v2, v3);
        }

        private void GetMeshData()
        {
            vertexCount = vertexPool.Count;
            int indicesCount = activeTriangles.Count * 3;
            if (vertexCapacity < vertexCount)
            {
                int newCapacity = Mathf.Max(vertexCount, Mathf.Max(1, vertexCapacity * 2));
                if (vertices.IsCreated) { vertices.Dispose(); }
                if (normals.IsCreated) { normals.Dispose(); }
                vertices = new NativeArray<Vector3>(newCapacity, Allocator.Persistent);
                normals = new NativeArray<Vector3>(newCapacity, Allocator.Persistent);
                vertexCapacity = newCapacity;
            }
            if (triangleCapacity < indicesCount)
            {
                int newCapacity = Mathf.Max(indicesCount, Mathf.Max(3, triangleCapacity * 2));
                if (triangles.IsCreated) { triangles.Dispose(); }
                triangles = new NativeArray<int>(newCapacity, Allocator.Persistent);
                triangleCapacity = newCapacity;
            }
            for (int i = 0; i < vertexCount; i++)
            {
                vertices[i] = vertexPool[i] * vertexHeights[i];
                normals[i] = vertexPool[i];
            }
            indexCount = 0;
            for (int i = 0; i < activeTriangles.Count; i++)
            {
                Triangle triangle = activeTriangles[i];
                triangles[indexCount++] = triangle.v1;
                triangles[indexCount++] = triangle.v2;
                triangles[indexCount++] = triangle.v3;
            }
        }

        private void CreateMesh()
        {
            Profiler.BeginSample("CubeSphereBinaryTree.MeshUpload");
            mesh.SetVertexBufferParams(vertexCount,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 1));
            if (vertexCount > 0)
            {
                mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, MeshUpdateFlags.DontRecalculateBounds);
                mesh.SetVertexBufferData(normals, 0, 0, vertexCount, 1, MeshUpdateFlags.DontRecalculateBounds);
            }
            mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
            if (indexCount > 0)
            {
                mesh.SetIndexBufferData(triangles, 0, 0, indexCount, MeshUpdateFlags.DontRecalculateBounds);
            }
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indexCount, MeshTopology.Triangles), MeshUpdateFlags.DontRecalculateBounds);
            mesh.RecalculateBounds();
            if (updateCollider)
            {
                if (!meshCollider) { meshCollider = GetComponent<MeshCollider>(); }
                if (meshCollider) { meshCollider.sharedMesh = null; meshCollider.sharedMesh = mesh; }
            }
            Profiler.EndSample();
        }

        private int CreateVertex(Vector3 position)
        {
            if (allVertices.TryGetValue(position, out int index)) { return index; }
            index = vertexPool.Count;
            vertexPool.Add(position);
            allVertices[position] = index;
            vertexHeights.Add(Height(position * radius));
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

        private float Height(Vector3 vertex)
        {
            return radius * (1 + noise.GetNoise(vertex.x, vertex.y, vertex.z) * noiseAmplitude);
        }

        private static int FindMSB(long value)
        {
            int result = 0;
            while ((value >>= 1) != 0) { result++; }
            return result;
        }

        private readonly struct RootTriangle
        {
            public readonly int v1, v2, v3;
            public RootTriangle(int v1, int v2, int v3) { this.v1 = v1; this.v2 = v2; this.v3 = v3; }
        }

        private readonly struct Triangle
        {
            public readonly long heapId;
            public readonly int depth, v1, v2, v3;
            public Triangle(long heapId, int depth, int v1, int v2, int v3)
            {
                this.heapId = heapId; this.depth = depth; this.v1 = v1; this.v2 = v2; this.v3 = v3;
            }
        }

        private sealed class ConcurrentBinaryTree
        {
            private readonly int depth;
            private readonly long leafBase;
            private readonly Dictionary<long, int> heap = new Dictionary<long, int>();
            private readonly SortedSet<long> bits = new SortedSet<long>();

            public ConcurrentBinaryTree(int depth)
            {
                this.depth = depth;
                leafBase = 1L << depth;
            }

            public void SetLeaf(long heapId)
            {
                long bitIndex = GetBitIndex(heapId);
                if (bits.Add(bitIndex)) { AddToReduction(bitIndex, 1); }
            }

            public bool IsLeaf(long heapId)
            {
                int depthOfNode = FindMSB(heapId);
                if (depthOfNode > depth) { return false; }
                return GetReductionSum(heapId << (depth - depthOfNode)) == 1;
            }

            public bool SplitNode(long heapId)
            {
                int nodeDepth = FindMSB(heapId);
                if (nodeDepth >= depth) { return false; }
                long bitIndex = GetBitIndex(heapId * 2 + 1);
                if (!bits.Add(bitIndex)) { return false; }
                AddToReduction(bitIndex, 1);
                return true;
            }

            public bool MergeNode(long parentId)
            {
                long left = parentId * 2, right = left + 1;
                if (!IsLeaf(left) || !IsLeaf(right)) { return false; }
                long bitIndex = GetBitIndex(right);
                if (!bits.Remove(bitIndex)) { return false; }
                AddToReduction(bitIndex, -1);
                return true;
            }

            public void Reduce() { }

            public void EnumerateLeaves(Action<long> callback)
            {
                long previousBitIndex = -1;
                foreach (long bitIndex in bits)
                {
                    if (previousBitIndex >= 0)
                    {
                        DecodeBit(previousBitIndex, bitIndex, callback);
                    }
                    previousBitIndex = bitIndex;
                }
                if (previousBitIndex >= 0) { DecodeBit(previousBitIndex, leafBase, callback); }
            }

            private void DecodeBit(long bitIndex, long nextBitIndex, Action<long> callback)
            {
                long zeroCount = nextBitIndex - bitIndex - 1;
                int encodedDepth = depth - FindMSB(zeroCount + 1);
                long heapId = (bitIndex + leafBase) >> (depth - encodedDepth);
                callback(heapId);
            }

            private long GetBitIndex(long heapId)
            {
                int nodeDepth = FindMSB(heapId);
                return (heapId << (depth - nodeDepth)) - leafBase;
            }

            private int GetReductionSum(long node)
            {
                return heap.TryGetValue(node, out int sum) ? sum : 0;
            }

            private void AddToReduction(long bitIndex, int delta)
            {
                long node = leafBase + bitIndex;
                while (node > 0)
                {
                    int value = GetReductionSum(node) + delta;
                    if (value == 0) { heap.Remove(node); }
                    else { heap[node] = value; }
                    node >>= 1;
                }
            }
        }
    }
}
