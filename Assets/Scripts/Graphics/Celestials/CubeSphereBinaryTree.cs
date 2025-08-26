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
        private HashSet<Vector3> identityVertexHash = new HashSet<Vector3>();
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
            Dictionary<int, Vector3> vertices = new Dictionary<int, Vector3>
            {
                { 0, MathExtentions.FastNorimalize(new Vector3(-1, -1, -1)) }, { 1, MathExtentions.FastNorimalize(new Vector3(1, -1, -1)) },
                { 2, MathExtentions.FastNorimalize(new Vector3(-1, 1, -1)) }, { 3, MathExtentions.FastNorimalize(new Vector3(1, 1, -1)) },
                { 4, MathExtentions.FastNorimalize(new Vector3(-1, -1, 1)) }, { 5, MathExtentions.FastNorimalize(new Vector3(1, -1, 1)) },
                { 6, MathExtentions.FastNorimalize(new Vector3(-1, 1, 1)) }, { 7, MathExtentions.FastNorimalize(new Vector3(1, 1, 1)) }
            };

            faces = new Dictionary<int, Triangle> // Front(0,1) Back(2,3) Left(4,5) Right(6,7) Top(8,9) Bottom(10,11)
            {
                { 0, new Triangle(0, null, 0, vertices[0], vertices[2], vertices[3]) }, { 1, new Triangle(1, null, 0, vertices[3], vertices[1], vertices[0]) },
                { 2, new Triangle(2, null, 0, vertices[6], vertices[5], vertices[7]) }, { 3, new Triangle(3, null, 0, vertices[4], vertices[5], vertices[6]) },
                { 4, new Triangle(4, null, 0, vertices[6], vertices[2], vertices[0]) }, { 5, new Triangle(5, null, 0, vertices[0], vertices[4], vertices[6]) },
                { 6, new Triangle(6, null, 0, vertices[1], vertices[3], vertices[5]) }, { 7, new Triangle(7, null, 0, vertices[3], vertices[7], vertices[5]) },
                { 8, new Triangle(8, null, 0, vertices[6], vertices[3], vertices[2]) }, { 9, new Triangle(9, null, 0, vertices[6], vertices[7], vertices[3]) },
                { 10, new Triangle(10, null, 0, vertices[5], vertices[4], vertices[0]) }, { 11, new Triangle(11, null, 0, vertices[1], vertices[5], vertices[0]) }
            };

            foreach (var triangle in faces.Values)
            {
                triangle.Initialize();
            }
        }

        private void Update()
        {
            updateMesh = false;

            if ((cameraTransfrom.position - previousCameraPosition).sqrMagnitude > positionUpdate || Quaternion.Angle(cameraTransfrom.rotation, previousCameraRotation) > rotationUpdate)
            {
                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.active) { continue; }

                    int wantedDepth = FindWantedDepth(thresholds, (cameraTransfrom.position - (transform.position + (triangle.v3 * radius))).sqrMagnitude, 0, thresholds.Length - 1);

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

                identityVertexHash.Clear();
                trianglesToSplit.Clear();
                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.active) { continue; }

                    identityVertexHash.Add(triangle.v3);
                    trianglesToSplit.Add(triangle);
                }

                foreach (Triangle triangle in trianglesToSplit)
                {
                    float edge1 = (triangle.v1 - triangle.v2).sqrMagnitude;
                    float edge2 = (triangle.v2 - triangle.v3).sqrMagnitude;
                    float edge3 = (triangle.v3 - triangle.v1).sqrMagnitude;

                    Vector3 hypotenuseMidpoint;
                    if (edge1 >= edge2 && edge1 >= edge3)
                    {
                        hypotenuseMidpoint = MathExtentions.FastNorimalize((triangle.v1 + triangle.v2) * 0.5f);
                    }
                    else if (edge2 >= edge1 && edge2 >= edge3)
                    {
                        hypotenuseMidpoint = MathExtentions.FastNorimalize((triangle.v2 + triangle.v3) * 0.5f);
                    }
                    else
                    {
                        hypotenuseMidpoint = MathExtentions.FastNorimalize((triangle.v3 + triangle.v1) * 0.5f);
                    }

                    if (identityVertexHash.Contains(hypotenuseMidpoint))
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
            if (top > bottom) { return Mathf.Clamp(bottom, 0, thresholds.Length - 1); }
            int mid = Mathf.FloorToInt((top + bottom) * 0.5f);
            float midThresholds = thresholds[mid] * thresholds[mid];
            if (distanceSqr > midThresholds) { return FindWantedDepth(thresholds, distanceSqr, top, mid - 1); }
            else if (distanceSqr < midThresholds) { return FindWantedDepth(thresholds, distanceSqr, mid + 1, bottom); }
            else { return mid; }
        }

        private void GetMeshData()
        {
            int totalTriangles = faces.Count;

            vertices.Clear();
            normals.Clear();
            triangles.Clear();
            vertices.Capacity = totalTriangles * 3;
            normals.Capacity = totalTriangles * 3;
            triangles.Capacity = totalTriangles * 3;

            int triangleIndex = 0;
            foreach (Triangle triangle in faces.Values)
            {
                if (!triangle.active) { continue; }

                bool isFrontFacing = true;
                if (culling) { isFrontFacing = Vector3.Dot(triangle.normal, cameraTransfrom.position - (transform.position + (triangle.v1 * radius))) > cullingAngle; }

                if (isFrontFacing)
                {
                    vertices.Add(triangle.v1 * Height(triangle.v1 * radius));
                    vertices.Add(triangle.v2 * Height(triangle.v2 * radius));
                    vertices.Add(triangle.v3 * Height(triangle.v3 * radius));

                    normals.Add(triangle.normal);
                    normals.Add(triangle.normal);
                    normals.Add(triangle.normal);

                    triangles.Add(triangleIndex * 3);
                    triangles.Add(triangleIndex * 3 + 1);
                    triangles.Add(triangleIndex * 3 + 2);
                    triangleIndex++;
                }
            }
        }

        private void CreateMesh()
        {
            mesh.Clear();
            mesh.SetVertices(vertices, 0, vertices.Count);
            mesh.triangles = triangles.ToArray();
            mesh.SetNormals(normals);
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
            Vector3 midpoint;

            float edge1 = (triangle.v1 - triangle.v2).sqrMagnitude;
            float edge2 = (triangle.v2 - triangle.v3).sqrMagnitude;
            float edge3 = (triangle.v3 - triangle.v1).sqrMagnitude;

            if (edge1 >= edge2 && edge1 >= edge3)
            {
                midpoint = MathExtentions.FastNorimalize((triangle.v1 + triangle.v2) * 0.5f);
                leftChild = new Triangle(faces.Count, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midpoint);
                rightChild = new Triangle(faces.Count + 1, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midpoint);
            }
            else if (edge2 >= edge1 && edge2 >= edge3)
            {
                midpoint = MathExtentions.FastNorimalize((triangle.v2 + triangle.v3) * 0.5f);
                leftChild = new Triangle(faces.Count, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midpoint);
                rightChild = new Triangle(faces.Count + 1, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midpoint);
            }
            else
            {
                midpoint = MathExtentions.FastNorimalize((triangle.v3 + triangle.v1) * 0.5f);
                leftChild = new Triangle(faces.Count, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midpoint);
                rightChild = new Triangle(faces.Count + 1, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midpoint);
            }

            leftChild.Initialize();
            rightChild.Initialize();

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
            public Vector3 v1, v2, v3, normal, identityVertex;

            public Triangle(int index, Triangle parent, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
            {
                this.index = index;
                active = true;
                this.depth = depth;
                this.parent = parent;
                this.v1 = v1;
                this.v2 = v2;
                this.v3 = v3;
            }

            public void Initialize()
            {
                normal = MathExtentions.FastNorimalize(Vector3.Cross(v2 - v1, v3 - v1));
            }
        }
    }
}