using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    public class CubeSphereBinaryTreeV1 : MonoBehaviour
    {
        [SerializeField] private float radius = 1;
        [SerializeField] private int[] thresholds;
        [SerializeField] private bool culling;
        private Mesh mesh;
        private MeshCollider meshCollider;
        private Dictionary<int, TriangleV1> faces;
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
                { 0, MathExtentions.FastNorimalize(new Vector3(-1, -1, -1)) }, { 1, MathExtentions.FastNorimalize(new Vector3(1, -1, -1)) },
                { 2, MathExtentions.FastNorimalize(new Vector3(-1, 1, -1)) }, { 3, MathExtentions.FastNorimalize(new Vector3(1, 1, -1)) },
                { 4, MathExtentions.FastNorimalize(new Vector3(-1, -1, 1)) }, { 5, MathExtentions.FastNorimalize(new Vector3(1, -1, 1)) },
                { 6, MathExtentions.FastNorimalize(new Vector3(-1, 1, 1)) }, { 7, MathExtentions.FastNorimalize(new Vector3(1, 1, 1)) }
            };

            faces = new Dictionary<int, TriangleV1> // Front(0,1) Back(2,3) Left(4,5) Right(6,7) Top(8,9) Bottom(10,11)
            {
                { 0, new TriangleV1(0, null, 0, vertices[0], vertices[2], vertices[3]) }, { 1, new TriangleV1(1, null, 0, vertices[3], vertices[1], vertices[0]) },
                { 2, new TriangleV1(2, null, 0, vertices[6], vertices[5], vertices[7]) }, { 3, new TriangleV1(3, null, 0, vertices[4], vertices[5], vertices[6]) },
                { 4, new TriangleV1(4, null, 0, vertices[6], vertices[2], vertices[0]) }, { 5, new TriangleV1(5, null, 0, vertices[0], vertices[4], vertices[6]) },
                { 6, new TriangleV1(6, null, 0, vertices[1], vertices[3], vertices[5]) }, { 7, new TriangleV1(7, null, 0, vertices[3], vertices[7], vertices[5]) },
                { 8, new TriangleV1(8, null, 0, vertices[6], vertices[3], vertices[2]) }, { 9, new TriangleV1(9, null, 0, vertices[6], vertices[7], vertices[3]) },
                { 10, new TriangleV1(10, null, 0, vertices[5], vertices[4], vertices[0]) }, { 11, new TriangleV1(11, null, 0, vertices[1], vertices[5], vertices[0]) }
            };

            foreach (var triangle in faces.Values)
            {
                triangle.v1 *= Height(triangle.v1);
                triangle.v2 *= Height(triangle.v2);
                triangle.v3 *= Height(triangle.v3);
                triangle.Initialize();
            }

            faces[0].baseNeighbor = faces[1];
            faces[0].leftNeighbor = faces[4];
            faces[0].rightNeighbor = faces[8];

            faces[1].baseNeighbor = faces[0];
            faces[1].leftNeighbor = faces[6];
            faces[1].rightNeighbor = faces[11];

            faces[2].baseNeighbor = faces[3];
            faces[2].leftNeighbor = faces[7];
            faces[2].rightNeighbor = faces[9];

            faces[3].baseNeighbor = faces[2];
            faces[3].leftNeighbor = faces[5];
            faces[3].rightNeighbor = faces[10];

            faces[4].baseNeighbor = faces[5];
            faces[4].leftNeighbor = faces[8];
            faces[4].rightNeighbor = faces[0];

            faces[5].baseNeighbor = faces[4];
            faces[5].leftNeighbor = faces[10];
            faces[5].rightNeighbor = faces[3];

            faces[6].baseNeighbor = faces[7];
            faces[6].leftNeighbor = faces[11];
            faces[6].rightNeighbor = faces[1];

            faces[7].baseNeighbor = faces[6];
            faces[7].leftNeighbor = faces[9];
            faces[7].rightNeighbor = faces[2];

            faces[8].baseNeighbor = faces[9];
            faces[8].leftNeighbor = faces[0];
            faces[8].rightNeighbor = faces[4];

            faces[9].baseNeighbor = faces[8];
            faces[9].leftNeighbor = faces[2];
            faces[9].rightNeighbor = faces[7];

            faces[10].baseNeighbor = faces[11];
            faces[10].leftNeighbor = faces[3];
            faces[10].rightNeighbor = faces[5];

            faces[11].baseNeighbor = faces[10];
            faces[11].leftNeighbor = faces[1];
            faces[11].rightNeighbor = faces[6];
        }

        private void Update()
        {
            updateMesh = false;

            if ((cameraTransfrom.position - previousCameraPosition).sqrMagnitude > 5 || Quaternion.Angle(cameraTransfrom.rotation, previousCameraRotation) > 5)
            {
                List<TriangleV1> trianglesToProcess = new List<TriangleV1>(faces.Values.Count);

                foreach (TriangleV1 triangle in faces.Values)
                {
                    if (triangle.active)
                    {
                        triangle.wantedDepth = FindWantedDepth(thresholds, (cameraTransfrom.position - (transform.position + triangle.v1)).sqrMagnitude, 0, thresholds.Length - 1);
                        trianglesToProcess.Add(triangle);
                    }
                }

                List<TriangleV1> trianglesToSplit = new List<TriangleV1>();
                List<TriangleV1> trianglesToMerge = new List<TriangleV1>();

                foreach (TriangleV1 triangle in faces.Values) // <-- trianglesToProcess
                {
                    if (!triangle.active) continue;
                    triangle.wantedDepth = FindWantedDepth(thresholds, (cameraTransfrom.position - (transform.position + triangle.v1)).sqrMagnitude, 0, thresholds.Length - 1);
                    if (triangle.depth < triangle.wantedDepth)
                    {
                        trianglesToSplit.Add(triangle);
                    }
                    else if (triangle.parent != null)
                    {
                        // bool canMerge = triangle.parent.leftChild.depth > triangle.parent.leftChild.wantedDepth
                        //     && triangle.parent.rightChild.depth > triangle.parent.rightChild.wantedDepth;
                        // if (triangle.parent.baseNeighbor != null)
                        // {
                        //     bool baseNeighborCanMerge = triangle.parent.baseNeighbor.leftChild != null && triangle.parent.baseNeighbor.rightChild != null
                        //         ? triangle.parent.baseNeighbor.leftChild.depth > triangle.parent.baseNeighbor.leftChild.wantedDepth &&
                        //           triangle.parent.baseNeighbor.rightChild.depth > triangle.parent.baseNeighbor.rightChild.wantedDepth
                        //         : triangle.parent.baseNeighbor.depth > triangle.parent.baseNeighbor.wantedDepth;
                        //     canMerge &= baseNeighborCanMerge;
                        // }
                        // if (canMerge)
                        // {
                        //     trianglesToMerge.Add(triangle.parent);
                        // }

                        // Check if ALL children (current + base neighbor's) want to merge
                        if (triangle.parent.leftChild.depth > triangle.parent.leftChild.wantedDepth &&
                            triangle.parent.rightChild.depth > triangle.parent.rightChild.wantedDepth &&
                            triangle.parent.baseNeighbor?.leftChild.depth > triangle.parent.baseNeighbor.leftChild.wantedDepth &&
                            triangle.parent.baseNeighbor?.rightChild.depth > triangle.parent.baseNeighbor.rightChild.wantedDepth)
                        {
                            trianglesToMerge.Add(triangle.parent); // Merge the parent instead of the child
                        }
                    }
                }

                foreach (TriangleV1 triangle in trianglesToSplit)
                {
                    SplitFace(triangle.index);
                    updateMesh = true;
                }

                foreach (TriangleV1 triangle in trianglesToMerge)
                {
                    MergeFace(triangle.index);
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

        private int FindWantedDepth(int[] thresholds, float distanceSqr, int top, int bottom)
        {
            if (top > bottom)
            {
                return Mathf.Clamp(bottom, 0, thresholds.Length - 1);
            }

            int mid = Mathf.FloorToInt((top + bottom) * 0.5f);

            if (distanceSqr >= (thresholds[mid] * thresholds[mid]))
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
            int totalTriangles = faces.Count; // only get active faces

            vertices = new List<Vector3>(totalTriangles * 3);
            normals = new List<Vector3>(totalTriangles * 3);
            triangles = new List<int>(totalTriangles * 3);

            int triangleIndex = 0;
            foreach (TriangleV1 triangle in faces.Values)
            {
                if (triangle.active)
                {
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
        }

        private void CreateMesh()
        {
            mesh.Clear();
            mesh.SetVertices(vertices, 0, vertices.Count);
            mesh.triangles = triangles.ToArray();
            mesh.SetNormals(normals);
            // mesh.RecalculateBounds(); // Good practice after updating
            // meshCollider.sharedMesh = null; // Reset to avoid stale data
            // meshCollider.sharedMesh = mesh; // Assign updated mesh
        }

        private void MergeFace(int index)
        {
            TriangleV1 parent = faces[index];
            TriangleV1 baseParent = parent.baseNeighbor.parent ?? parent.baseNeighbor;

            // Debug.Log($"Merging face {index}: parent={parent != null}, baseParent={baseParent != null}");
            // if (baseParent != null)
            // {
            //     Debug.Log($"baseParent.leftChild={baseParent.leftChild != null}, baseParent.rightChild={baseParent.rightChild != null}");
            // }

            // Deactivate children of both parents
            parent.leftChild.active = false;
            parent.rightChild.active = false;
            baseParent.leftChild.active = false;
            baseParent.rightChild.active = false;

            // Reactivate parents
            parent.active = true;
            baseParent.active = true;

            // Reset neighbor references
            UpdateNeighbors(parent, true);
            UpdateNeighbors(baseParent, true);
        }

        private void SplitFace(int index)
        {
            TriangleV1 triangle = faces[index];
            if (triangle.depth >= thresholds.Length - 1) // Max depth based on thresholds
            {
                return;
            }

            if (triangle.leftChild != null || triangle.rightChild != null)
            {
                triangle.active = false;
                triangle.leftChild.active = true;
                triangle.rightChild.active = true;
                return;
            }

            TriangleV1 leftChild, rightChild;
            Vector3 midpoint;

            float edge1 = (triangle.v1 - triangle.v2).sqrMagnitude;
            float edge2 = (triangle.v2 - triangle.v3).sqrMagnitude;
            float edge3 = (triangle.v3 - triangle.v1).sqrMagnitude;

            if (edge1 >= edge2 && edge1 >= edge3)
            {
                midpoint = (triangle.v1 + triangle.v2) * 0.5f;
                midpoint = MathExtentions.FastNorimalize(midpoint) * Height(midpoint);
                leftChild = new TriangleV1(faces.Count, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midpoint);
                rightChild = new TriangleV1(faces.Count + 1, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midpoint);
            }
            else if (edge2 >= edge1 && edge2 >= edge3)
            {
                midpoint = (triangle.v2 + triangle.v3) * 0.5f;
                midpoint = MathExtentions.FastNorimalize(midpoint) * Height(midpoint);
                leftChild = new TriangleV1(faces.Count, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midpoint);
                rightChild = new TriangleV1(faces.Count + 1, triangle, triangle.depth + 1, triangle.v3, triangle.v1, midpoint);
            }
            else
            {
                midpoint = (triangle.v3 + triangle.v1) * 0.5f;
                midpoint = MathExtentions.FastNorimalize(midpoint) * Height(midpoint);
                leftChild = new TriangleV1(faces.Count, triangle, triangle.depth + 1, triangle.v2, triangle.v3, midpoint);
                rightChild = new TriangleV1(faces.Count + 1, triangle, triangle.depth + 1, triangle.v1, triangle.v2, midpoint);
            }

            leftChild.Initialize();
            rightChild.Initialize();

            faces.Add(leftChild.index, leftChild);
            faces.Add(rightChild.index, rightChild);

            triangle.leftChild = leftChild;
            triangle.rightChild = rightChild;

            triangle.active = false;

            if (triangle.baseNeighbor.depth == triangle.depth)
            {
                SplitFace(triangle.baseNeighbor.index);
            }

            UpdateNeighbors(leftChild, true);
            UpdateNeighbors(rightChild, true);
        }

        private void UpdateNeighbors(TriangleV1 triangle, bool recurse)
        {
            if (triangle.parent == null) { return; }

            TriangleV1 parent = triangle.parent;
            if (triangle == parent.leftChild)
            {
                triangle.leftNeighbor = parent.rightChild;

                // Check if base neighbor's right child is active, else fallback to base neighbor
                if (parent.baseNeighbor.rightChild != null && parent.baseNeighbor.rightChild.active)
                    triangle.rightNeighbor = parent.baseNeighbor.rightChild;
                else
                    triangle.rightNeighbor = parent.baseNeighbor;

                // Determine base neighbor
                if (parent.leftNeighbor != null)
                {
                    if (parent.leftNeighbor.rightChild != null && parent.leftNeighbor.rightChild.active)
                        triangle.baseNeighbor = parent.leftNeighbor.rightChild;
                    else
                        triangle.baseNeighbor = parent.leftNeighbor;
                }
            }
            else if (triangle == parent.rightChild)
            {
                triangle.rightNeighbor = parent.leftChild;

                // Check if base neighbor's left child is active, else fallback to base neighbor
                if (parent.baseNeighbor.leftChild != null && parent.baseNeighbor.leftChild.active)
                    triangle.leftNeighbor = parent.baseNeighbor.leftChild;
                else
                    triangle.leftNeighbor = parent.baseNeighbor;

                // Determine base neighbor
                if (parent.rightNeighbor != null)
                {
                    if (parent.rightNeighbor.leftChild != null && parent.rightNeighbor.leftChild.active)
                        triangle.baseNeighbor = parent.rightNeighbor.leftChild;
                    else
                        triangle.baseNeighbor = parent.rightNeighbor;
                }
            }

            if (recurse)
            {
                if (parent.leftNeighbor?.leftChild != null)
                {
                    UpdateNeighbors(parent.leftNeighbor.leftChild, false);
                    UpdateNeighbors(parent.leftNeighbor.rightChild, false);
                }
                if (parent.rightNeighbor?.leftChild != null)
                {
                    UpdateNeighbors(parent.rightNeighbor.leftChild, false);
                    UpdateNeighbors(parent.rightNeighbor.rightChild, false);
                }
                if (parent.baseNeighbor?.leftChild != null)
                {
                    UpdateNeighbors(parent.baseNeighbor.leftChild, false);
                    UpdateNeighbors(parent.baseNeighbor.rightChild, false);
                }
            }
        }

        private float Height(Vector3 vertex)
        {
            return radius * (1 + noise.GetNoise(vertex.x, vertex.y, vertex.z) * 0.01f);
        }

        private class TriangleV1
        {
            public int index, depth, wantedDepth;
            public bool active;
            public TriangleV1 parent = null, leftChild = null, rightChild = null, baseNeighbor = null, leftNeighbor = null, rightNeighbor = null;
            public Vector3 v1, v2, v3, normal, midpoint;

            public TriangleV1(int index, TriangleV1 parent, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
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

// -Fix CubeSphere triangle neighbor updating https://www.osti.gov/servlets/purl/632827
// -Smoothing group
// - Add vertex morphing(bottom of page 6) https://www.osti.gov/servlets/purl/632827
// -Rework triangle creation and destruction so that there is pooling of memory
// - Remove faces if active has children, you need to find the depth of the tree, then work backwards removing unnesesary memory
// - Camera based heightmaps add to noise
// - Atmosphere, Rentry, Drag

// - Placement tools https://www.youtube.com/watch?v=Ww12q6HsmJA&t=1476s

// if (triangle.depth + 1 == triangle.baseNeighbor.depth) {} // Need to split baseNeighbor before or in this case after, should happen before to reduce neighbor searchs
// can be romoved to only use edge1 if the root quad is split into four triangles like a halfedge.

// better normaization for cube sphere.
// Vector2 circle;
//     circle.x = square.x* Mathf.Sqrt(1f - square.y* square.y* 0.5f);
//     circle.y = square.y* Mathf.Sqrt(1f - square.x* square.x* 0.5f);
//                          1 / MathExtensions.FastInverseSqrt(...)

//     float x2 = v.x * v.x;
//     float y2 = v.y * v.y;
//     float z2 = v.z * v.z;
//     Vector3 s;
//     s.x = v.x* Mathf.Sqrt(1f - y2 / 2f - z2 / 2f + y2* z2 / 3f);
//     s.y = v.y* Mathf.Sqrt(1f - x2 / 2f - z2 / 2f + x2* z2 / 3f);
//     s.z = v.z* Mathf.Sqrt(1f - x2 / 2f - y2 / 2f + x2* y2 / 3f);


// Vector3 v1 = WorldToClipSpace(transform.position + triangle.v1);
// Vector3 v2 = WorldToClipSpace(transform.position + triangle.v2);
// Vector3 v3 = WorldToClipSpace(transform.position + triangle.v3);

// float area = 0.5f * Mathf.Abs(v1.x * (v2.y - v3.y) + v2.x * (v3.y - v1.y) + v3.x * (v1.y - v2.y));

// if (triangle.depth < 7 && area > areaThreshold * (1 + thresholdBuffer))
// {
//     triangle.wantedDepth = Mathf.Clamp(triangle.depth + 1, 0, 7); // Go deeper if area is large
// }
// else if (triangle.depth > 0 && area < areaThreshold * (1 - thresholdBuffer))
// {
//     triangle.wantedDepth = Mathf.Clamp(triangle.depth - 1, 0, 7); // Ascend if area is too small
// }
// else
// {
//     triangle.wantedDepth = triangle.depth; // Maintain current depth
// } 

// private void Culling(Triangle triangle, Vector3 cameraPosition, Plane[] frustumPlanes)
// {
// Culling criteria: Only split if inside frustrum, Merge outside as much as possible

//     triangle.visible = false;

//     bool isFrontFacing = Vector3.Dot(triangle.normal, cameraPosition - (transform.position + triangle.center)) > 0;

//     Vector3 center = triangle.bounds.center;
//     triangle.bounds.center += transform.position;
//     bool isInFrustum = GeometryUtility.TestPlanesAABB(frustumPlanes, triangle.bounds);
//     triangle.bounds.center = center;

//     triangle.visible = isFrontFacing && isInFrustum;
// }

// Once bitmasking is implimented, get lower depths to decide culling to reduce face culling cost, use equation in screenshot folder.

//         Vector2[] uvs = new Vector2[vertices.Count];

//         float planetScriptSizeDivide = (1 / planetScript.size);
//         float twoPiDivide = (1 / (2 * Mathf.PI));

//         for (int i = 0; i < uvs.Length; i++)
//         {
//             Vector3 d = vertices[i] * planetScriptSizeDivide;
//             float u = 0.5f + Mathf.Atan2(d.z, d.x) * twoPiDivide;
//             float v = 0.5f - Mathf.Asin(d.y) / Mathf.PI;

//             uvs[i] = new Vector2(u, v);
//         }

// Remove frustrum culling or use bigger bounds on higher levels to do frustrums.

// [System.Serializable]
// public struct Triangle
// {
//     public uint index;
//     public ushort compressed;
//     public Vector3 v1, v2, v3;

//     public Triangle(uint index, ushort compressed, Vector3 v1, Vector3 v2, Vector3 v3)
//     {
//         this.index = index;
//         this.compressed = compressed;
//         this.v1 = v1;
//         this.v2 = v2;
//         this.v3 = v3;
//     }

//     public (Vector3, Vector3) GetEdge(int edge)
//     {
//         if (edge == 0)
//         {
//             return (v1, v2);
//         }
//         else if (edge == 1)
//         {
//             return (v2, v3);
//         }
//         else
//         {
//             return (v3, v1);
//         }
//     }

//     public static ushort Pack(byte depth, bool active, bool visible)
//     {
//         ushort packedData = depth; // Store the byte
//         if (active) packedData |= 1 << 8; // Set bit 8 if active is true
//         if (visible) packedData |= 1 << 9; // Set bit 9 if visible is true
//         return packedData;
//     }

//     public static ushort PackDepth(byte depth, ushort packedData)
//     {
//         bool active = (packedData & (1 << 8)) != 0;
//         bool visible = (packedData & (1 << 9)) != 0;

//         return Pack(depth, active, visible);
//     }

//     public static ushort PackActive(bool active, ushort packedData)
//     {
//         byte depth = (byte)(packedData & 0xFF);
//         bool visible = (packedData & (1 << 9)) != 0;

//         return Pack(depth, active, visible);
//     }

//     public static ushort PackVisible(bool visible, ushort packedData)
//     {
//         byte depth = (byte)(packedData & 0xFF);
//         bool active = (packedData & (1 << 8)) != 0;

//         return Pack(depth, active, visible);
//     }

//     public static (byte depth, bool active, bool visible) Unpack(ushort packedData)
//     {
//         byte depth = (byte)(packedData & 0xFF); // Extract bits 0-7
//         bool active = (packedData & (1 << 8)) != 0; // Check bit 8
//         bool visible = (packedData & (1 << 9)) != 0; // Check bit 9
//         return (depth, active, visible);
//     }

//     public static byte UnpackDepth(ushort packedData)
//     {
//         return (byte)(packedData & 0xFF); // Extract bits 0-7
//     }

//     public static bool UnpackActive(ushort packedData)
//     {
//         return (packedData & (1 << 8)) != 0; // Check bit 8
//     }

//     public static bool UnpackVisible(ushort packedData)
//     {
//         return (packedData & (1 << 9)) != 0; // Check bit 9
//     }
// }

//     float b = Vector3.Distance(planetScript.transform.TransformDirection(normalizedPos * planetScript.size) +
//     planetScript.transform.position, planetScript.player.position);

// if (Mathf.Acos(((planetScript.size * planetScript.size) + (b * b) -
//     planetScript.distanceToPlayerPow2) / (2 * planetScript.size * b)) > planetScript.cullingMinAngle)
// {
//     terrainFace.visibleChildren.Add(this);
// }

// https://www.gamedev.net/tutorials/programming/graphics/binary-triangle-trees-and-terrain-tessellation-r806/
// https://arxiv.org/html/2407.02215v1#S2.F4
