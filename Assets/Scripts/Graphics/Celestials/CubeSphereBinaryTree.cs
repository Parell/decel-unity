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
            meshCollider = GetComponent<MeshCollider>();

            noise = new FastNoiseLite();
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalLacunarity(2);
            noise.SetFractalOctaves(3);
            noise.SetFractalGain(0.5f);
            noise.SetFrequency(0);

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

            faces = new Dictionary<int, Triangle>
            {
                { 0, new Triangle(0, 0, vertices[2], vertices[1], vertices[0]) },
                { 1, new Triangle(1, 0, vertices[3], vertices[1], vertices[2]) },
                { 2, new Triangle(2, 0, vertices[4], vertices[5], vertices[6]) },
                { 3, new Triangle(3, 0, vertices[6], vertices[5], vertices[7]) },
                { 4, new Triangle(4, 0, vertices[4], vertices[2], vertices[0]) },
                { 5, new Triangle(5, 0, vertices[4], vertices[6], vertices[2]) },
                { 6, new Triangle(6, 0, vertices[1], vertices[3], vertices[5]) },
                { 7, new Triangle(7, 0, vertices[3], vertices[7], vertices[5]) },
                { 8, new Triangle(8, 0, vertices[6], vertices[3], vertices[2]) },
                { 9, new Triangle(9, 0, vertices[6], vertices[7], vertices[3]) },
                { 10, new Triangle(10, 0, vertices[0], vertices[1], vertices[4]) },
                { 11, new Triangle(11, 0, vertices[1], vertices[5], vertices[4]) }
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

            if ((cameraTransfrom.position - previousCameraPosition).sqrMagnitude > 5 || Quaternion.Angle(cameraTransfrom.rotation, previousCameraRotation) > 1)
            {
                List<Triangle> trianglesToProcess = new List<Triangle>(faces.Values.Count);

                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.active) { continue; }

                    float distanceSqr = (cameraTransfrom.position - (transform.position + triangle.center)).sqrMagnitude;
                    triangle.wantedDepth = FindThresholdIndexRecursive(thresholds, distanceSqr, 0, thresholds.Length - 1);

                    if (triangle.visible) { trianglesToProcess.Add(triangle); }
                }

                foreach (Triangle triangle in trianglesToProcess)
                {
                    if (triangle.depth < triangle.wantedDepth)
                    {
                        RecurseFace(triangle.index);
                    }
                    else if (triangle.parent != null)
                    {
                        if (triangle.parent.l.depth > triangle.parent.l.wantedDepth && triangle.parent.r.depth > triangle.parent.r.wantedDepth)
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

        private int FindThresholdIndexRecursive(float[] thresholds, float distanceSqr, int top, int bottom)
        {
            if (top > bottom)
            {
                return Mathf.Clamp(bottom, 0, thresholds.Length - 1);
            }

            int mid = Mathf.FloorToInt((top + bottom) * 0.5f);
            float midThresholdSqr = thresholds[mid] * thresholds[mid];

            if (distanceSqr >= midThresholdSqr)
            {
                return FindThresholdIndexRecursive(thresholds, distanceSqr, top, mid - 1);
            }
            else
            {
                return FindThresholdIndexRecursive(thresholds, distanceSqr, mid + 1, bottom);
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

                if (culling)
                {
                    Culling(triangle, cameraTransfrom.position, frustumPlanes);
                }
                else
                {
                    triangle.visible = true;
                }

                if (!triangle.visible) { continue; }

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
            }
        }

        private void CreateMesh()
        {
            if (mesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32 && vertices.Count > 65534)
            {
                Debug.Log("Max 16bit vertex count of 65534 exceeded by " + (vertices.Count - 65534));

                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.triangles = triangles.ToArray();
            mesh.SetNormals(normals);
            //meshCollider.sharedMesh = mesh;
        }

        private void Culling(Triangle triangle, Vector3 cameraPosition, Plane[] frustumPlanes)
        {
            triangle.visible = false;

            bool isFrontFacing = Vector3.Dot(triangle.normal, cameraPosition - (transform.position + triangle.center)) > 0;

            Vector3 center = triangle.bounds.center;
            triangle.bounds.center += transform.position;
            bool isInFrustum = GeometryUtility.TestPlanesAABB(frustumPlanes, triangle.bounds);
            triangle.bounds.center = center;

            triangle.visible = isFrontFacing && isInFrustum;
        }

        private void AscendFace(int index)
        {
            Triangle triangle = faces[index];

            triangle.active = false;
            triangle.visible = false;

            triangle.parent.active = true;
            triangle.parent.visible = true;
        }

        private void RecurseFace(int index)
        {
            Triangle triangle = faces[index];

            // If it has desendents then simply turn off current and turn on decendants
            if (triangle.l != null || triangle.r != null)
            {
                triangle.active = false;
                triangle.visible = false;
                triangle.l.active = true;
                triangle.l.visible = true;
                triangle.r.active = true;
                triangle.r.visible = true;
                return;
            }

            int nextDepth = triangle.depth + 1;

            float edge1 = (triangle.v1 - triangle.v2).sqrMagnitude;
            float edge2 = (triangle.v2 - triangle.v3).sqrMagnitude;
            float edge3 = (triangle.v3 - triangle.v1).sqrMagnitude;

            Triangle leftTriangle, rightTriangle;
            Vector3 longestMidpoint;

            if (edge1 >= edge2 && edge1 >= edge3)
            {
                Vector3 m = (triangle.v1 + triangle.v2) * 0.5f;
                longestMidpoint = MathExtentions.FastNorimalize(m) * Height(m);
                leftTriangle = new Triangle(faces.Count, triangle, nextDepth, triangle.v1, longestMidpoint, triangle.v3);
                rightTriangle = new Triangle(faces.Count + 1, triangle, nextDepth, longestMidpoint, triangle.v2, triangle.v3);
            }
            else if (edge2 >= edge1 && edge2 >= edge3)
            {
                Vector3 m = (triangle.v2 + triangle.v3) * 0.5f;
                longestMidpoint = MathExtentions.FastNorimalize(m) * Height(m);
                leftTriangle = new Triangle(faces.Count, triangle, nextDepth, triangle.v2, longestMidpoint, triangle.v1);
                rightTriangle = new Triangle(faces.Count + 1, triangle, nextDepth, longestMidpoint, triangle.v3, triangle.v1);
            }
            else
            {
                Vector3 m = (triangle.v3 + triangle.v1) * 0.5f;
                longestMidpoint = MathExtentions.FastNorimalize(m) * Height(m);
                leftTriangle = new Triangle(faces.Count, triangle, nextDepth, triangle.v3, longestMidpoint, triangle.v2);
                rightTriangle = new Triangle(faces.Count + 1, triangle, nextDepth, longestMidpoint, triangle.v1, triangle.v2);
            }

            leftTriangle.Initialize();
            rightTriangle.Initialize();
            triangle.l = leftTriangle;
            triangle.r = rightTriangle;

            // Determine the adjacencies of each new triangle
            UpdateAdjacencies(leftTriangle, rightTriangle);

            faces.Add(leftTriangle.index, leftTriangle);
            faces.Add(rightTriangle.index, rightTriangle);

            triangle.active = false;
            triangle.visible = false;
        }

        private void UpdateAdjacencies(Triangle t1, Triangle t2)
        {
            // Check shared edges between t1 and t2
            if (AreEdgesShared(t1.v1, t1.v2, t2))
            {
                t1.a1 = t2;
                t2.a1 = t1;
            }
            if (AreEdgesShared(t1.v2, t1.v3, t2))
            {
                t1.a2 = t2;
                t2.a2 = t1;
            }
            if (AreEdgesShared(t1.v3, t1.v1, t2))
            {
                t1.a3 = t2;
                t2.a3 = t1;
            }
        }

        private bool AreEdgesShared(Vector3 v1, Vector3 v2, Triangle t)
        {
            return (v1 == t.v1 && v2 == t.v2) || (v1 == t.v2 && v2 == t.v3) || (v1 == t.v3 && v2 == t.v1);
        }

        private float Height(Vector3 vertex)
        {
            return radius * (1 + noise.GetNoise(vertex.x, vertex.y, vertex.z) * 0.01f);
        }

        private class Triangle
        {
            public int index, depth, wantedDepth, seamed;
            public bool active = true, visible = true;
            public Triangle parent, a1, a2, a3, l, r;
            public Vector3 v1, v2, v3, center, normal;
            public Bounds bounds;

            public Triangle(int index, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
            {
                this.index = index;
                this.depth = depth;
                this.v1 = v1;
                this.v2 = v2;
                this.v3 = v3;
            }

            public Triangle(int index, Triangle parent, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
            {
                this.index = index;
                this.parent = parent;
                this.depth = depth;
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