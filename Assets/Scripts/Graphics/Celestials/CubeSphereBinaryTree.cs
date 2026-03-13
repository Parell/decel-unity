using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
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
        [SerializeField] private float morphSpeed = 2f;
        [SerializeField] private bool updateCollider;

        [SerializeField] private double[] thresholdsSquared;
        private List<Triangle> faces, trianglesToSplit = new List<Triangle>(), trianglesToMerge = new List<Triangle>();
        private NativeArray<int> triangles;
        private NativeArray<Vector3> vertices, normals;
        private int vertexCapacity, triangleCapacity, vertexCount, indexCount;
        private List<Vector3> vertexPool = new List<Vector3>();
        private List<float> vertexHighHeights = new List<float>(), vertexLowHeights = new List<float>(), vertexMorphs = new List<float>();
        private Dictionary<Vector3, int> allVertices = new Dictionary<Vector3, int>();
        private HashSet<int> activeVertices = new HashSet<int>();
        private Mesh mesh;
        private MeshCollider meshCollider;
        private Transform cameraTransform;
        private Vector3 previousCameraPosition;
        private FastNoiseLite noise;
        private Task meshUpdateTask;

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            mesh = GetComponent<MeshFilter>().mesh;
            mesh.indexFormat = IndexFormat.UInt32;
            meshCollider = GetComponent<MeshCollider>();

            noise = new FastNoiseLite();
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalLacunarity(2);
            noise.SetFractalOctaves(3);
            noise.SetFractalGain(0.5f);
            noise.SetFrequency(0.05f);

            CreateThresholds();
            CreateCubeSphere();
            GetMeshData();
            CreateMesh();
        }

        [ContextMenu("Create Thresholds")]
        private void CreateThresholds()
        {
            thresholdsSquared = new double[maxDepth];
            float ratio = Mathf.Log(maxDistance / minDistance);
            for (int i = 0; i < maxDepth; i++)
            {
                float t = i / (float)(maxDepth - 1);
                float d = minDistance * Mathf.Exp(ratio * t * exponent);
                double threshold = Mathf.Round(d);
                thresholdsSquared[maxDepth - 1 - i] = threshold * threshold;
            }
        }

        private void CreateCubeSphere()
        {
            int v0 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, -1, -1)));
            int v1 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(1, -1, -1)));
            int v2 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, 1, -1)));
            int v3 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(1, 1, -1)));
            int v4 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, -1, 1)));
            int v5 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(1, -1, 1)));
            int v6 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, 1, 1)));
            int v7 = CreateVertex(MathExtentions.FastNorimalize(new Vector3(1, 1, 1)));

            faces = new List<Triangle>
            {
                new Triangle(0, null, 0, v0, v2, v3), new Triangle(1, null, 0, v3, v1, v0),
                new Triangle(2, null, 0, v6, v5, v7), new Triangle(3, null, 0, v4, v5, v6),
                new Triangle(4, null, 0, v6, v2, v0), new Triangle(5, null, 0, v0, v4, v6),
                new Triangle(6, null, 0, v1, v3, v5), new Triangle(7, null, 0, v3, v7, v5),
                new Triangle(8, null, 0, v6, v3, v2), new Triangle(9, null, 0, v6, v7, v3),
                new Triangle(10, null, 0, v5, v4, v0), new Triangle(11, null, 0, v1, v5, v0)
            };

            for (int i = 0; i < faces.Count; i++) { faces[i].Initialize(vertexPool); }
        }

        private void OnDestroy()
        {
            if (vertices.IsCreated) { vertices.Dispose(); }
            if (normals.IsCreated) { normals.Dispose(); }
            if (triangles.IsCreated) { triangles.Dispose(); }
        }

        private void Update()
        {
            bool updateMesh = false;

            if (meshUpdateTask != null && !meshUpdateTask.IsCompleted)
            {
                foreach (int i in activeVertices)
                {
                    vertexMorphs[i] = Mathf.MoveTowards(vertexMorphs[i], 1f, morphSpeed * Time.deltaTime);
                }
                return;
            }

            if ((cameraTransform.position - previousCameraPosition).sqrMagnitude > 5)
            {
                for (int i = 0; i < faces.Count; i++)
                {
                    Triangle triangle = faces[i];
                    if (!triangle.active) { continue; }
                    Vector3 center = (vertexPool[triangle.v1] + vertexPool[triangle.v2] + vertexPool[triangle.v3]) * (0.33333f * radius);
                    int wantedDepth = FindWantedDepth(thresholdsSquared, (cameraTransform.position - (transform.position + center)).sqrMagnitude, 0, thresholdsSquared.Length - 1);
                    if (wantedDepth > triangle.depth) { trianglesToSplit.Add(triangle); }
                    else if (wantedDepth < triangle.depth && triangle.parent != null) { trianglesToMerge.Add(triangle.parent); }
                }

                foreach (Triangle triangle in trianglesToSplit)
                {
                    SplitFace(triangle);
                    updateMesh = true;
                }

                foreach (Triangle triangle in trianglesToMerge)
                {
                    MergeFace(triangle);
                    updateMesh = true;
                }

                activeVertices.Clear();
                trianglesToSplit.Clear();
                for (int i = 0; i < faces.Count; i++)
                {
                    Triangle triangle = faces[i];
                    if (!triangle.active) { continue; }
                    activeVertices.Add(triangle.v1);
                    activeVertices.Add(triangle.v2);
                    activeVertices.Add(triangle.v3);
                    trianglesToSplit.Add(triangle);
                }

                foreach (Triangle triangle in trianglesToSplit)
                {
                    int midIndex = GetLongestEdgeMidpoint(triangle.v1, triangle.v2, triangle.v3, out _, out _, out _);
                    if (midIndex != -1 && activeVertices.Contains(midIndex))
                    {
                        SplitFace(triangle);
                        updateMesh = true;
                    }
                }
                if (updateMesh == true && (meshUpdateTask == null || meshUpdateTask.IsCompleted)) { meshUpdateTask = UpdateMeshAsync(); }

                previousCameraPosition = cameraTransform.position;

                trianglesToSplit.Clear();
                trianglesToMerge.Clear();
            }
        }

        private async Task UpdateMeshAsync()
        {
            await Task.Run(() => GetMeshData());
            CreateMesh();
        }

        private int FindWantedDepth(double[] thresholdsSquared, float distanceSquared, int top, int bottom)
        {
            while (top <= bottom)
            {
                int mid = (top + bottom) >> 1;
                double midThresholds = thresholdsSquared[mid];
                if (distanceSquared > midThresholds) { bottom = mid - 1; }
                else if (distanceSquared < midThresholds) { top = mid + 1; }
                else { return mid; }
            }
            return Mathf.Clamp(bottom, 0, thresholdsSquared.Length - 1);
        }

        private void GetMeshData()
        {
            vertexCount = vertexPool.Count;
            int indicesCount = faces.Count * 3;

            if (vertexCapacity < vertexCount)
            {
                int newCapacity = Mathf.Max(vertexCount, vertexCapacity * 2);
                if (vertices.IsCreated) { vertices.Dispose(); }
                if (normals.IsCreated) { normals.Dispose(); }
                vertices = new NativeArray<Vector3>(newCapacity, Allocator.Persistent);
                normals = new NativeArray<Vector3>(newCapacity, Allocator.Persistent);
                vertexCapacity = newCapacity;
            }

            if (triangleCapacity < indicesCount)
            {
                int newCapacity = Mathf.Max(indicesCount, triangleCapacity * 2);
                if (triangles.IsCreated) { triangles.Dispose(); }
                triangles = new NativeArray<int>(newCapacity, Allocator.Persistent);
                triangleCapacity = newCapacity;
            }

            for (int i = 0; i < vertexCount; i++)
            {
                float height = Mathf.Lerp(vertexLowHeights[i], vertexHighHeights[i], vertexMorphs[i]);
                vertices[i] = vertexPool[i] * height;
                normals[i] = vertexPool[i];
            }

            indexCount = 0;
            for (int i = 0; i < faces.Count; i++)
            {
                Triangle triangle = faces[i];
                if (!triangle.active) { continue; }
                triangles[indexCount++] = triangle.v1;
                triangles[indexCount++] = triangle.v2;
                triangles[indexCount++] = triangle.v3;
            }
        }

        private void CreateMesh()
        {
            mesh.SetVertexBufferParams(vertexCount,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3, 1));
            mesh.SetVertexBufferData(vertices, 0, 0, vertexCount, 0, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetVertexBufferData(normals, 0, 0, vertexCount, 1, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetIndexBufferParams(indexCount, IndexFormat.UInt32);
            mesh.SetIndexBufferData(triangles, 0, 0, indexCount, MeshUpdateFlags.DontRecalculateBounds);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indexCount, MeshTopology.Triangles), MeshUpdateFlags.DontRecalculateBounds);
            mesh.RecalculateBounds();
            //mesh.MarkDynamic();

            if (updateCollider)
            {
                if (!meshCollider) { meshCollider = GetComponent<MeshCollider>(); }
                if (meshCollider)
                {
                    meshCollider.sharedMesh = null;
                    meshCollider.sharedMesh = mesh;
                }
            }
        }

        private float GetHeight(int index)
        {
            return Mathf.Lerp(vertexLowHeights[index], vertexHighHeights[index], vertexMorphs[index]);
        }

        private int CreateVertex(Vector3 position, float lowHeight = float.NaN)
        {
            if (allVertices.TryGetValue(position, out int index))
            {
                return index;
            }

            index = vertexPool.Count;
            vertexPool.Add(position);
            allVertices[position] = index;
            float high = Height(position * radius);
            float low = float.IsNaN(lowHeight) ? high : lowHeight;
            vertexLowHeights.Add(low);
            vertexHighHeights.Add(high);
            vertexMorphs.Add(float.IsNaN(lowHeight) ? 1f : 0f);
            return index;
        }

        private int GetLongestEdgeMidpoint(int v1, int v2, int v3, out Vector3 midpoint, out int edge, out float lowHeight)
        {
            Vector3 a = vertexPool[v1];
            Vector3 b = vertexPool[v2];
            Vector3 c = vertexPool[v3];

            float edge1 = (a - b).sqrMagnitude;
            float edge2 = (b - c).sqrMagnitude;
            float edge3 = (c - a).sqrMagnitude;

            if (edge1 >= edge2 && edge1 >= edge3)
            {
                midpoint = MathExtentions.FastNorimalize((a + b) * 0.5f);
                lowHeight = (GetHeight(v1) + GetHeight(v2)) * 0.5f;
                edge = 1;
            }
            else if (edge2 >= edge1 && edge2 >= edge3)
            {
                midpoint = MathExtentions.FastNorimalize((b + c) * 0.5f);
                lowHeight = (GetHeight(v2) + GetHeight(v3)) * 0.5f;
                edge = 2;
            }
            else
            {
                midpoint = MathExtentions.FastNorimalize((c + a) * 0.5f);
                lowHeight = (GetHeight(v3) + GetHeight(v1)) * 0.5f;
                edge = 3;
            }

            return allVertices.TryGetValue(midpoint, out int index) ? index : -1;
        }

        private void MergeFace(Triangle parent)
        {
            if (parent.leftChild != null) { vertexMorphs[parent.leftChild.v3] = 0f; }

            parent.leftChild.active = false;
            parent.rightChild.active = false;
            parent.active = true;
        }

        private void SplitFace(Triangle triangle)
        {
            if (triangle.depth >= thresholdsSquared.Length - 1) { return; }

            if (triangle.leftChild != null || triangle.rightChild != null)
            {
                triangle.active = false;
                triangle.leftChild.active = true;
                triangle.rightChild.active = true;
                return;
            }

            Triangle leftChild, rightChild;
            Vector3 midpoint;
            int edge;
            float lowHeight;
            int midIndex = GetLongestEdgeMidpoint(triangle.v1, triangle.v2, triangle.v3, out midpoint, out edge, out lowHeight);
            if (midIndex == -1) { midIndex = CreateVertex(midpoint, lowHeight); }
            int nextIndex = faces.Count;
            switch (edge)
            {
                case 1:
                    leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midIndex);
                    rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midIndex);
                    break;
                case 2:
                    leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midIndex);
                    rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midIndex);
                    break;
                default:
                    leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midIndex);
                    rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midIndex);
                    break;
            }

            leftChild.Initialize(vertexPool);
            rightChild.Initialize(vertexPool);

            faces.Add(leftChild);
            faces.Add(rightChild);

            triangle.leftChild = leftChild;
            triangle.rightChild = rightChild;

            triangle.active = false;
        }

        private float Height(Vector3 vertex)
        {
            return radius * (1 + noise.GetNoise(vertex.x, vertex.y, vertex.z) * 0.05f);
        }

        private class Triangle
        {
            public int index, depth, v1, v2, v3;
            public bool active;
            public Triangle parent = null, leftChild = null, rightChild = null;
            public Vector3 normal;

            public Triangle(int index, Triangle parent, int depth, int v1, int v2, int v3)
            {
                this.index = index;
                active = true;
                this.depth = depth;
                this.parent = parent;
                this.v1 = v1;
                this.v2 = v2;
                this.v3 = v3;
            }

            public void Initialize(List<Vector3> vertices)
            {
                normal = MathExtentions.FastNorimalize(Vector3.Cross(vertices[v2] - vertices[v1], vertices[v3] - vertices[v1]));
            }
        }
    }
}