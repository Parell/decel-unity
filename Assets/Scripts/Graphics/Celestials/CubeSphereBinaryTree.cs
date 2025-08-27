using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class CubeSphereBinaryTree : MonoBehaviour
    {
        [SerializeField] private float radius = 1;
        [SerializeField] private int maxDepth = 20;
        [SerializeField] private int[] thresholds;
        [SerializeField] private float exponent = 1;
        [SerializeField] private float minDistance = 2;
        [SerializeField] private float maxDistance = 40000;
        [SerializeField] private float positionUpdate = 5;
        [SerializeField] private float rotationUpdate = 10;
        [SerializeField] private bool culling;
        [SerializeField] private float cullingAngle;
        [SerializeField] private bool updateCollider;
        private Mesh mesh;
        private MeshCollider meshCollider;
        private Dictionary<int, Triangle> faces;
        private List<Triangle> trianglesToSplit = new List<Triangle>();
        private List<Triangle> trianglesToMerge = new List<Triangle>();
        private List<int> triangles = new List<int>();
        private List<Vector3> vertices = new List<Vector3>();
        private List<Vector3> normals = new List<Vector3>();
        private bool updateMesh;
        private Transform cameraTransfrom;
        private Vector3 previousCameraPosition;
        private Quaternion previousCameraRotation;
        private Camera mainCamera;
        private FastNoiseLite noise;

        private List<Vector3> vertexPool = new List<Vector3>();
        private List<float> vertexHeights = new List<float>();
        private Dictionary<Vector3, int> vertexLookup = new Dictionary<Vector3, int>();
        private HashSet<int> identityVertexHashSet = new HashSet<int>();

        private void Start()
        {
            mainCamera = Camera.main;
            cameraTransfrom = mainCamera.transform;
            mesh = GetComponent<MeshFilter>().mesh;
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            meshCollider = GetComponent<MeshCollider>();

            noise = new FastNoiseLite();
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalLacunarity(2);
            noise.SetFractalOctaves(3);
            noise.SetFractalGain(0.5f);
            noise.SetFrequency(0.1f);

            CreateCubeSphere();
            GetMeshData();
            CreateMesh();

            int[] MakeThresholds(int maxDepth, float minDistance, float maxDistance, float exponent)
            {
                var T = new int[maxDepth];
                float ratio = Mathf.Log(maxDistance / minDistance);
                for (int i = 0; i < maxDepth; i++)
                {
                    float t = i / (float)(maxDepth - 1);
                    float d = minDistance * Mathf.Exp(ratio * t * exponent);
                    T[maxDepth - 1 - i] = Mathf.RoundToInt(d);
                }
                return T;
            }

            thresholds = MakeThresholds(maxDepth, minDistance, maxDistance, exponent);
        }

        private void CreateCubeSphere()
        {
            int v0 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, -1, -1)));
            int v1 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(1, -1, -1)));
            int v2 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, 1, -1)));
            int v3 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(1, 1, -1)));
            int v4 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, -1, 1)));
            int v5 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(1, -1, 1)));
            int v6 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(-1, 1, 1)));
            int v7 = GetOrCreateVertex(MathExtentions.FastNorimalize(new Vector3(1, 1, 1)));

            faces = new Dictionary<int, Triangle> // Front(0,1) Back(2,3) Left(4,5) Right(6,7) Top(8,9) Bottom(10,11)
            {
                { 0, new Triangle(0, null, 0, v0, v2, v3) }, { 1, new Triangle(1, null, 0, v3, v1, v0) },
                { 2, new Triangle(2, null, 0, v6, v5, v7) }, { 3, new Triangle(3, null, 0, v4, v5, v6) },
                { 4, new Triangle(4, null, 0, v6, v2, v0) }, { 5, new Triangle(5, null, 0, v0, v4, v6) },
                { 6, new Triangle(6, null, 0, v1, v3, v5) }, { 7, new Triangle(7, null, 0, v3, v7, v5) },
                { 8, new Triangle(8, null, 0, v6, v3, v2) }, { 9, new Triangle(9, null, 0, v6, v7, v3) },
                { 10, new Triangle(10, null, 0, v5, v4, v0) }, { 11, new Triangle(11, null, 0, v1, v5, v0) }
            };

            foreach (var triangle in faces.Values)
            {
                triangle.Initialize(vertexPool);
            }
        }

        private int GetOrCreateVertex(Vector3 position)
        {
            if (vertexLookup.TryGetValue(position, out int index))
            {
                return index;
            }

            index = vertexPool.Count;
            vertexPool.Add(position);
            vertexLookup[position] = index;
            vertexHeights.Add(Height(position * radius));
            return index;
        }

        private void Update()
        {
            updateMesh = false;

            if ((cameraTransfrom.position - previousCameraPosition).sqrMagnitude > positionUpdate || Quaternion.Angle(cameraTransfrom.rotation, previousCameraRotation) > rotationUpdate)
            {
                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.active) { continue; }

                    int wantedDepth = FindWantedDepth(thresholds, (cameraTransfrom.position - (transform.position + (vertexPool[triangle.v3] * radius))).sqrMagnitude, 0, thresholds.Length - 1);

                    if (wantedDepth > triangle.depth) { trianglesToSplit.Add(triangle); }
                    else if (wantedDepth < triangle.depth && triangle.parent != null)
                    {
                        if (triangle.parent.leftChild.depth > triangle.parent.leftChild.wantedDepth && triangle.parent.rightChild.depth > triangle.parent.rightChild.wantedDepth)
                        {
                            trianglesToMerge.Add(triangle.parent);
                        }
                    }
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

                identityVertexHashSet.Clear();
                trianglesToSplit.Clear();
                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.active) { continue; }

                    identityVertexHashSet.Add(triangle.v3);
                    trianglesToSplit.Add(triangle);
                }

                foreach (Triangle triangle in trianglesToSplit)
                {
                    Vector3 v1 = vertexPool[triangle.v1];
                    Vector3 v2 = vertexPool[triangle.v2];
                    Vector3 v3 = vertexPool[triangle.v3];

                    float edge1 = (v1 - v2).sqrMagnitude;
                    float edge2 = (v2 - v3).sqrMagnitude;
                    float edge3 = (v3 - v1).sqrMagnitude;

                    Vector3 hypotenuseMidpoint;

                    if (edge1 >= edge2 && edge1 >= edge3)
                    {
                        hypotenuseMidpoint = MathExtentions.FastNorimalize((v1 + v2) * 0.5f);
                    }
                    else if (edge2 >= edge1 && edge2 >= edge3)
                    {
                        hypotenuseMidpoint = MathExtentions.FastNorimalize((v2 + v3) * 0.5f);
                    }
                    else
                    {
                        hypotenuseMidpoint = MathExtentions.FastNorimalize((v3 + v1) * 0.5f);
                    }

                    if (vertexLookup.TryGetValue(hypotenuseMidpoint, out int index) && identityVertexHashSet.Contains(index))
                    {
                        SplitFace(triangle);
                        updateMesh = true;
                    }
                }

                if (updateMesh == true)
                {
                    GetMeshData();
                    CreateMesh();
                }

                previousCameraPosition = cameraTransfrom.position;
                previousCameraRotation = cameraTransfrom.rotation;

                trianglesToSplit.Clear();
                trianglesToMerge.Clear();
            }
        }

        private int FindWantedDepth(int[] thresholds, float distanceSqr, int top, int bottom)
        {
            while (top <= bottom)
            {
                int mid = Mathf.FloorToInt((top + bottom) * 0.5f);
                float midThresholds = thresholds[mid] * thresholds[mid];
                if (distanceSqr > midThresholds) { bottom = mid - 1; }
                else if (distanceSqr < midThresholds) { top = mid + 1; }
                else { return mid; }
            }
            return Mathf.Clamp(bottom, 0, thresholds.Length - 1);
        }

        private void GetMeshData()
        {
            vertices.Clear();
            normals.Clear();
            triangles.Clear();
            vertices.Capacity = vertexPool.Count;
            normals.Capacity = vertexPool.Count;

            for (int i = 0; i < vertexPool.Count; i++)
            {
                vertices.Add(vertexPool[i] * vertexHeights[i]);
                normals.Add(vertexPool[i]);
            }

            foreach (Triangle triangle in faces.Values)
            {
                if (!triangle.active) { continue; }

                bool isFrontFacing = true;
                if (culling) { isFrontFacing = Vector3.Dot(triangle.normal, cameraTransfrom.position - (transform.position + (vertexPool[triangle.v1] * radius))) > cullingAngle; }

                if (isFrontFacing)
                {
                    triangles.Add(triangle.v1);
                    triangles.Add(triangle.v2);
                    triangles.Add(triangle.v3);
                }
            }
        }

        private void CreateMesh()
        {
            mesh.SetVertexBufferParams(vertices.Count,
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Position),
            new UnityEngine.Rendering.VertexAttributeDescriptor(UnityEngine.Rendering.VertexAttribute.Normal));
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetIndices(triangles, MeshTopology.Triangles, 0, false);
            mesh.RecalculateBounds();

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

        private void MergeFace(Triangle parent)
        {
            parent.leftChild.active = false;
            parent.rightChild.active = false;
            parent.active = true;
        }

        private void SplitFace(Triangle triangle)
        {
            if (triangle.depth >= thresholds.Length - 1) { return; }

            if (triangle.leftChild != null || triangle.rightChild != null)
            {
                triangle.active = false;
                triangle.leftChild.active = true;
                triangle.rightChild.active = true;
                return;
            }

            Triangle leftChild, rightChild;

            Vector3 v1 = vertexPool[triangle.v1];
            Vector3 v2 = vertexPool[triangle.v2];
            Vector3 v3 = vertexPool[triangle.v3];

            float edge1 = (v1 - v2).sqrMagnitude;
            float edge2 = (v2 - v3).sqrMagnitude;
            float edge3 = (v3 - v1).sqrMagnitude;

            Vector3 midpoint;
            int midIndex;
            int nextIndex = faces.Count;

            if (edge1 >= edge2 && edge1 >= edge3)
            {
                midpoint = MathExtentions.FastNorimalize((v1 + v2) * 0.5f);
                midIndex = GetOrCreateVertex(midpoint);
                leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midIndex);
                rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midIndex);
            }
            else if (edge2 >= edge1 && edge2 >= edge3)
            {
                midpoint = MathExtentions.FastNorimalize((v2 + v3) * 0.5f);
                midIndex = GetOrCreateVertex(midpoint);
                leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midIndex);
                rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midIndex);
            }
            else
            {
                midpoint = MathExtentions.FastNorimalize((v3 + v1) * 0.5f);
                midIndex = GetOrCreateVertex(midpoint);
                leftChild = new Triangle(nextIndex, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midIndex);
                rightChild = new Triangle(nextIndex + 1, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midIndex);
            }

            leftChild.Initialize(vertexPool);
            rightChild.Initialize(vertexPool);

            faces.Add(leftChild.index, leftChild);
            faces.Add(rightChild.index, rightChild);

            triangle.leftChild = leftChild;
            triangle.rightChild = rightChild;

            triangle.active = false;
        }

        private float Height(Vector3 vertex)
        {
            return radius * (1 + noise.GetNoise(vertex.x, vertex.y, vertex.z) * 0.025f);
        }

        private class Triangle
        {
            public int index, depth, wantedDepth;
            public bool active;
            public Triangle parent = null, leftChild = null, rightChild = null;
            public int v1, v2, v3;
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