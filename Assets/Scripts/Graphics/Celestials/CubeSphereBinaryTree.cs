using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class CubeSphereBinaryTree : MonoBehaviour
    {
        [SerializeField] private float radius = 1;
        [SerializeField] private float[] thresholds;
        [SerializeField] private bool culling;

        private Mesh mesh;
        private MeshCollider meshCollider;

        private Dictionary<int, Triangle> faces;
        private List<int> triangles;
        private List<Vector3> vertices;
        private List<Vector3> normals;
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
        }

        private void CreateCubeSphere()
        {
            Dictionary<int, Vector3> vertices = new Dictionary<int, Vector3>
            {
                { 0, MathExtentions.FastNorimalize(new Vector3(-1, -1, -1)) },
                { 1, MathExtentions.FastNorimalize(new Vector3(1, -1, -1)) },
                { 2, MathExtentions.FastNorimalize(new Vector3(-1, 1, -1)) },
                { 3, MathExtentions.FastNorimalize(new Vector3(1, 1, -1)) },
                { 4, MathExtentions.FastNorimalize(new Vector3(-1, -1, 1)) },
                { 5, MathExtentions.FastNorimalize(new Vector3(1, -1, 1)) },
                { 6, MathExtentions.FastNorimalize(new Vector3(-1, 1, 1)) },
                { 7, MathExtentions.FastNorimalize(new Vector3(1, 1, 1)) }
            };

            faces = new Dictionary<int, Triangle> // Front(0,1) Back(2,3) Left(4,5) Right(6,7) Top(8,9) Bottom(10,11)
            {
                { 0, new Triangle(0, null, 0, vertices[0], vertices[2], vertices[3]) },
                { 1, new Triangle(1, null, 0, vertices[3], vertices[1], vertices[0]) },
                { 2, new Triangle(2, null, 0, vertices[6], vertices[5], vertices[7]) },
                { 3, new Triangle(3, null, 0, vertices[4], vertices[5], vertices[6]) },
                { 4, new Triangle(4, null, 0, vertices[6], vertices[2], vertices[0]) },
                { 5, new Triangle(5, null, 0, vertices[0], vertices[4], vertices[6]) },
                { 6, new Triangle(6, null, 0, vertices[1], vertices[3], vertices[5]) },
                { 7, new Triangle(7, null, 0, vertices[3], vertices[7], vertices[5]) },
                { 8, new Triangle(8, null, 0, vertices[6], vertices[3], vertices[2]) },
                { 9, new Triangle(9, null, 0, vertices[6], vertices[7], vertices[3]) },
                { 10, new Triangle(10, null, 0, vertices[5], vertices[4], vertices[0]) },
                { 11, new Triangle(11, null, 0, vertices[1], vertices[5], vertices[0]) }
            };

            foreach (var triangle in faces.Values)
            {
                triangle.v1 *= Height(triangle.v1);
                triangle.v2 *= Height(triangle.v2);
                triangle.v3 *= Height(triangle.v3);
                triangle.Initialize();
            }
        }

        private void Update()
        {
            updateMesh = false;

            if ((cameraTransfrom.position - previousCameraPosition).sqrMagnitude > 5 || Quaternion.Angle(cameraTransfrom.rotation, previousCameraRotation) > 5)
            {
                List<Triangle> trianglesToProcess = new List<Triangle>(faces.Values.Count);

                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.active) { continue; }
                    triangle.wantedDepth = FindWantedDepth(thresholds, (cameraTransfrom.position - (transform.position + triangle.center)).sqrMagnitude, 0, thresholds.Length - 1);
                    trianglesToProcess.Add(triangle);
                }

                foreach (Triangle triangle in trianglesToProcess)
                {
                    if (!triangle.active) { continue; }

                    if (triangle.depth < triangle.wantedDepth)
                    {
                        RecurseFace(triangle.index);
                    }
                    else if (triangle.parent != null)
                    {
                        if (triangle.parent.leftChild.depth > triangle.parent.leftChild.wantedDepth && triangle.parent.rightChild.depth > triangle.parent.rightChild.wantedDepth)
                        {
                            AscendFace(triangle.index);
                        }
                    }
                    updateMesh = true;
                }

                previousCameraPosition = cameraTransfrom.position;
                previousCameraRotation = cameraTransfrom.rotation;
            }

            if (updateMesh == true)
            {
                GetMeshData();
                CreateMesh();
            }
        }

        private int FindWantedDepth(float[] thresholds, float distanceSqr, int top, int bottom)
        {
            if (top > bottom)
            {
                return Mathf.Clamp(bottom, 0, thresholds.Length - 1);
            }

            int mid = Mathf.FloorToInt((top + bottom) * 0.5f);
            float midThresholdSqr = thresholds[mid] * thresholds[mid];

            if (distanceSqr >= midThresholdSqr)
            {
                return FindWantedDepth(thresholds, distanceSqr, top, mid - 1);
            }
            else
            {
                return FindWantedDepth(thresholds, distanceSqr, mid + 1, bottom);
            }
        }

        private void GetMeshData()
        {
            int triangleIndex = 0;
            int totalTriangles = faces.Count;

            vertices = new List<Vector3>(faces.Count);
            normals = new List<Vector3>(totalTriangles);
            triangles = new List<int>(totalTriangles * 3);

            Plane[] frustumPlanes = GeometryUtility.CalculateFrustumPlanes(mainCamera);

            foreach (Triangle triangle in faces.Values)
            {
                if (!triangle.active) { continue; }

                if (culling) { }

                vertices.Add(triangle.v1);
                vertices.Add(triangle.v2);
                vertices.Add(triangle.v3);

                normals.Add(triangle.normal);
                normals.Add(triangle.normal);
                normals.Add(triangle.normal);

                triangles.Add(triangleIndex * 3);
                triangles.Add(triangleIndex * 3 + 1);
                triangles.Add(triangleIndex * 3 + 2);
                triangleIndex++;

                // Add flanges if necessary
                if (triangle.parent != null)
                {
                    Vector3 v1, v2;

                    if (triangle.edge == 0)
                    {
                        v1 = triangle.parent.v1;
                        v2 = triangle.parent.v2;
                    }
                    else if (triangle.edge == 1)
                    {
                        v1 = triangle.parent.v2;
                        v2 = triangle.parent.v3;
                    }
                    else
                    {
                        v1 = triangle.parent.v3;
                        v2 = triangle.parent.v1;
                    }

                    Vector3 flangeMidpoint = (v1 + v2) * 0.5f;

                    // First flange triangle
                    vertices.Add(triangle.splitMidpoint);
                    vertices.Add(v1);
                    vertices.Add(flangeMidpoint);

                    normals.Add(triangle.normal);
                    normals.Add(triangle.normal);
                    normals.Add(triangle.normal);

                    triangles.Add(triangleIndex * 3);
                    triangles.Add(triangleIndex * 3 + 1);
                    triangles.Add(triangleIndex * 3 + 2);
                    triangleIndex++;

                    // Second flange triangle
                    vertices.Add(flangeMidpoint);
                    vertices.Add(v2);
                    vertices.Add(triangle.splitMidpoint);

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
            mesh.SetVertices(vertices);
            mesh.triangles = triangles.ToArray();
            mesh.SetNormals(normals);
            //meshCollider.sharedMesh = mesh;
        }

        private void AscendFace(int index)
        {
            Triangle triangle = faces[index];

            triangle.parent.leftChild.active = false;
            triangle.parent.rightChild.active = false;

            triangle.parent.active = true;
        }

        private void RecurseFace(int index)
        {
            Triangle triangle = faces[index];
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

            if (edge2 >= edge1 && edge2 >= edge3)
            {
                midpoint = (triangle.v2 + triangle.v3) * 0.5f;
                midpoint = MathExtentions.FastNorimalize(midpoint) * Height(midpoint);
                leftChild = new Triangle(faces.Count, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midpoint);
                rightChild = new Triangle(faces.Count + 1, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midpoint);
                triangle.edge = 1;
            }
            else if (edge3 >= edge1 && edge3 >= edge2)
            {
                midpoint = (triangle.v3 + triangle.v1) * 0.5f;
                midpoint = MathExtentions.FastNorimalize(midpoint) * Height(midpoint);
                leftChild = new Triangle(faces.Count, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midpoint);
                rightChild = new Triangle(faces.Count + 1, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midpoint);
                triangle.edge = 2;
            }
            else
            {
                midpoint = (triangle.v1 + triangle.v2) * 0.5f;
                midpoint = MathExtentions.FastNorimalize(midpoint) * Height(midpoint);
                leftChild = new Triangle(faces.Count, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midpoint);
                rightChild = new Triangle(faces.Count + 1, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midpoint);
                triangle.edge = 0;
            }

            leftChild.splitMidpoint = midpoint;
            rightChild.splitMidpoint = midpoint;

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
            return radius * (1 + noise.GetNoise(vertex.x, vertex.y, vertex.z) * 0.01f);
        }

        private class Triangle
        {
            public int index, depth, wantedDepth, edge; // 0 Not new, greater is New and edge #
            public bool active;
            public Triangle parent, leftChild, rightChild;
            public Vector3 v1, v2, v3, center, normal, flange;
            public Bounds bounds;

            public Vector3 splitMidpoint; // Midpoint of the split edge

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
                Vector3 min = Vector3.Min(v1, Vector3.Min(v2, v3));
                Vector3 max = Vector3.Max(v1, Vector3.Max(v2, v3));

                bounds = new Bounds((min + max) * 0.5f, max - min);
                center = (v1 + v2 + v3) * 0.3333333f;
                normal = MathExtentions.FastNorimalize(Vector3.Cross(v2 - v1, v3 - v1));
            }
        }
    }
}