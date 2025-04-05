using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class CubeSphereBinaryTree : MonoBehaviour
    {
        private float radius;
        private int[] thresholds = new int[] { 8000, 7000, 6000, 5000, 4000, 3000, 2000, 1000, 700, 450, 200, 80, 45, 25, 8 };
        private bool culling;
        private bool updateMesh;

        private Dictionary<int, Triangle> triangles;
        private List<int> activeTriangles;
        private List<Vector3> vertices;

        private Mesh mesh;
        private MeshCollider meshCollider;

        private Vector3 lastCameraPosition;
        private Quaternion lastCameraRotation;

        private Transform cameraTransfrom;
        private Camera mainCamera;

        private void Start()
        {
            mainCamera = Camera.main;
            cameraTransfrom = mainCamera.transform;

            CreateCubeSphere();
            UpdateMesh();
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

            // Front back left right top bottom
            triangles = new Dictionary<int, Triangle>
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

            foreach (var triangle in triangles.Values)
            {
                triangle.v1 *= radius;
                triangle.v2 *= radius;
                triangle.v3 *= radius;
            }

            // triangles[0].baseNeighbor = triangles[1];
            // triangles[0].leftNeighbor = triangles[4];
            // triangles[0].rightNeighbor = triangles[8];

            // triangles[1].baseNeighbor = triangles[0];
            // triangles[1].leftNeighbor = triangles[6];
            // triangles[1].rightNeighbor = triangles[11];

            // triangles[2].baseNeighbor = triangles[3];
            // triangles[2].leftNeighbor = triangles[7];
            // triangles[2].rightNeighbor = triangles[9];

            // triangles[3].baseNeighbor = triangles[2];
            // triangles[3].leftNeighbor = triangles[5];
            // triangles[3].rightNeighbor = triangles[10];

            // triangles[4].baseNeighbor = triangles[5];
            // triangles[4].leftNeighbor = triangles[8];
            // triangles[4].rightNeighbor = triangles[0];

            // triangles[5].baseNeighbor = triangles[4];
            // triangles[5].leftNeighbor = triangles[10];
            // triangles[5].rightNeighbor = triangles[3];

            // triangles[6].baseNeighbor = triangles[7];
            // triangles[6].leftNeighbor = triangles[11];
            // triangles[6].rightNeighbor = triangles[1];

            // triangles[7].baseNeighbor = triangles[6];
            // triangles[7].leftNeighbor = triangles[9];
            // triangles[7].rightNeighbor = triangles[2];

            // triangles[8].baseNeighbor = triangles[9];
            // triangles[8].leftNeighbor = triangles[0];
            // triangles[8].rightNeighbor = triangles[4];

            // triangles[9].baseNeighbor = triangles[8];
            // triangles[9].leftNeighbor = triangles[2];
            // triangles[9].rightNeighbor = triangles[7];

            // triangles[10].baseNeighbor = triangles[11];
            // triangles[10].leftNeighbor = triangles[3];
            // triangles[10].rightNeighbor = triangles[5];

            // triangles[11].baseNeighbor = triangles[10];
            // triangles[11].leftNeighbor = triangles[1];
            // triangles[11].rightNeighbor = triangles[6];
        }

        private void Update()
        {
            if ((cameraTransfrom.position - lastCameraPosition).sqrMagnitude > 10 || Quaternion.Angle(cameraTransfrom.rotation, lastCameraRotation) > 5)
            {
                UpdateBinaryTree();

                lastCameraPosition = cameraTransfrom.position;
                lastCameraRotation = cameraTransfrom.rotation;
            }

            if (updateMesh) { UpdateMesh(); }
        }

        private void UpdateBinaryTree()
        {
            int FindDepth(float sqrDistance, int top, int bottom)
            {
                if (top > bottom) { return Mathf.Clamp(bottom, 0, thresholds.Length - 1); }

                int middle = Mathf.FloorToInt((top + bottom) * 0.5f);
                if (sqrDistance >= (thresholds[middle] * thresholds[middle])) { return FindDepth(sqrDistance, top, middle - 1); }

                return FindDepth(sqrDistance, middle + 1, bottom);
            }

            List<Triangle> trianglesToSplit = new List<Triangle>();
            List<Triangle> trianglesToMerge = new List<Triangle>();

            for (int i = 0; i < triangles.Values.Count; i++)
            {
                if (!triangles[i].active) continue;
                triangles[i].wantedDepth = FindDepth((transform.position + triangles[i].v1 - cameraTransfrom.position).sqrMagnitude, 0, thresholds.Length - 1);

                if (triangles[i].depth < triangles[i].wantedDepth)
                {
                    //trianglesToSplit.Add(triangles[i]);
                    Debug.Log("Split");
                }
                else if (triangles[i].parent != null && triangles[i].parent.baseNeighbor != null)
                {
                    if (triangles[i].parent.baseNeighbor.leftChild != null && triangles[i].parent.baseNeighbor.rightChild != null)
                    {
                        if (triangles[i].parent.leftChild.depth > triangles[i].parent.leftChild.wantedDepth
                        && triangles[i].parent.rightChild.depth > triangles[i].parent.rightChild.wantedDepth
                        && triangles[i].parent.baseNeighbor.leftChild.depth > triangles[i].parent.baseNeighbor.leftChild.wantedDepth
                        && triangles[i].parent.baseNeighbor.rightChild.depth > triangles[i].parent.baseNeighbor.rightChild.wantedDepth)
                        {
                            Debug.Log("Merge");
                        }
                    }
                }
            }

            updateMesh = true;
        }

        // private void UpdateNeighbors() { }

        // private void Merge() { }

        // private void Split() { }

        private void UpdateMesh()
        {
            // if (mesh == null)
            // {
            //     mesh = GetComponent<MeshFilter>().mesh;
            //     mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            // }

            // if (meshCollider == null)
            // {
            //     meshCollider = GetComponent<MeshCollider>();
            // }

            // int totalTriangles = triangles.Count; // only get active faces

            // vertices = new List<Vector3>(totalTriangles * 3);
            // //normals = new List<Vector3>(totalTriangles * 3);
            // activeTriangles = new List<int>(totalTriangles * 3);

            // int triangleIndex = 0;
            // foreach (Triangle triangle in triangles.Values)
            // {
            //     if (triangle.active)
            //     {
            //         vertices.Add(triangle.v1);
            //         vertices.Add(triangle.v2);
            //         vertices.Add(triangle.v3);

            //         // normals.Add(triangle.normal);
            //         // normals.Add(triangle.normal);
            //         // normals.Add(triangle.normal);

            //         activeTriangles.Add(triangleIndex * 3);
            //         activeTriangles.Add(triangleIndex * 3 + 1);
            //         activeTriangles.Add(triangleIndex * 3 + 2);
            //         triangleIndex++;
            //     }
            // }

            // mesh.Clear();
            // mesh.SetVertices(vertices, 0, vertices.Count);
            // mesh.triangles = activeTriangles.ToArray();
            // mesh.SetNormals(normals);
            // mesh.RecalculateBounds(); // Good practice after updating
            // meshCollider.sharedMesh = null; // Reset to avoid stale data
            // meshCollider.sharedMesh = mesh; // Assign updated mesh
        }

        private class Triangle
        {
            public int index, depth, wantedDepth;
            public bool active;
            public Triangle parent = null, leftChild = null, rightChild = null, baseNeighbor = null, leftNeighbor = null, rightNeighbor = null;
            public Vector3 v1, v2, v3, normal, midpoint;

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

            // public void Initialize()
            // {
            //     normal = MathExtentions.FastNorimalize(Vector3.Cross(v2 - v1, v3 - v1));
            // }
        }
    }
}