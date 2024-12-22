using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Decel
{
    public class IcoSphereQuadTree : MonoBehaviour
    {
        [SerializeField] private float radius = 1;
        [SerializeField] private int startingRecursiveDepth = 1;
        [SerializeField] private Mesh mesh;
        [SerializeField] private MeshCollider meshCollider;
        [SerializeField] private Noise.Layer noiseLayer;
        private Dictionary<int, Triangle> faces;
        private List<int> triangles;
        private List<Vector3> vertices;
        private List<Vector2> UV;
        private Dictionary<int, Triangle> meshToIcoSphereMap;
        private Dictionary<int, int> IcoSphereToUVMap;
        private Transform cameraTransfrom;
        private Vector2 atlasUnobservedTriangleA = new Vector2(0.0f, 3222f / 4000f);
        private Vector2 atlasUnobservedTriangleB = new Vector2(449f / 4000f, 1.0f);
        private Vector2 atlasUnobservedTriangleC = new Vector2(898f / 4000f, 3222f / 4000f);
        private Vector2 atlasObservedTriangleA = new Vector2(898f / 4000f, 3222f / 4000f);
        private Vector2 atlasObservedTriangleB = new Vector2(1347f / 4000f, 1.0f);
        private Vector2 atlasObservedTriangleC = new Vector2(1795f / 4000f, 3222f / 4000f);

        private bool updateMesh;
        private int latestIndex;
        private Vector3 previousCameraLocalPosition;

        private void Start()
        {
            cameraTransfrom = FindObjectOfType<LocalCamera>(true).transform;

            CreateIcoSphere();

            mesh = GetComponent<MeshFilter>().mesh;
            meshCollider = GetComponent<MeshCollider>();

            GetMeshData();
            CreateMesh();
        }

        private void Update()
        {
            updateMesh = false;

            Vector3 cameraLocalPosition = transform.InverseTransformPoint(cameraTransfrom.position);
            if (cameraLocalPosition != previousCameraLocalPosition)
            {
                Dictionary<int, Triangle> temporaryFaces = new Dictionary<int, Triangle>();

                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.visible) { continue; }

                    float distance = (triangle.centerAdjusted - cameraLocalPosition).sqrMagnitude;

                    if (distance >= (1000 * 1000))
                    {
                        triangle.wantedDepth = startingRecursiveDepth;
                    }
                    if (distance < (700 * 700))
                    {
                        triangle.wantedDepth = startingRecursiveDepth + 1;
                    }
                    if (distance < (500 * 500))
                    {
                        triangle.wantedDepth = startingRecursiveDepth + 2;
                    }
                    if (distance < (200 * 200))
                    {
                        triangle.wantedDepth = startingRecursiveDepth + 3;
                    }
                    if (distance < (50 * 50))
                    {
                        triangle.wantedDepth = startingRecursiveDepth + 4;
                    }
                    if (distance < (25 * 25))
                    {
                        triangle.wantedDepth = startingRecursiveDepth + 5;
                    }

                    temporaryFaces.Add(triangle.index, triangle);
                }

                foreach (Triangle triangle in temporaryFaces.Values)
                {
                    if (triangle.depth < triangle.wantedDepth)
                    {
                        RecurseFaceAndDescendants(triangle.index);
                        updateMesh = true;
                        continue;
                    }

                    if (triangle.parent != null)
                    {
                        if (triangle.parent.d1.depth > triangle.parent.d1.wantedDepth && triangle.parent.d2.depth > triangle.parent.d2.wantedDepth
                        && triangle.parent.d3.depth > triangle.parent.d3.wantedDepth && triangle.parent.d4.depth > triangle.parent.d4.wantedDepth)
                        {
                            AscendFace(triangle.index);
                            updateMesh = true;
                            continue;
                        }
                    }
                }

                //Pass 2
                temporaryFaces.Clear();
                foreach (Triangle triangle in faces.Values)
                {
                    if (!triangle.visible) { continue; }

                    temporaryFaces.Add(triangle.index, triangle);
                }

                foreach (Triangle triangle in temporaryFaces.Values)
                {
                    Seam(triangle.index);
                    updateMesh = true;
                    continue;
                }
            }
            previousCameraLocalPosition = cameraLocalPosition;

            if (updateMesh == true)
            {
                GetMeshData();
                CreateMesh();
            }
        }

        private void Seam(int index)
        {
            Triangle triangle = faces[index];

            // Optimize by not checking twice?
            bool seamA1 = triangle.a1 != null && !triangle.a1.visible && triangle.a1.d4 != null && triangle.a1.d4.visible;
            bool seamA2 = triangle.a2 != null && !triangle.a2.visible && triangle.a2.d4 != null && triangle.a2.d4.visible;
            bool seamA3 = triangle.a3 != null && !triangle.a3.visible && triangle.a3.d4 != null && triangle.a3.d4.visible;

            int seamCount = (seamA1 ? 1 : 0) + (seamA2 ? 1 : 0) + (seamA3 ? 1 : 0);

            triangle.seamed = 0;

            if (seamCount == 2)
            {
                RecurseFaceAndDescendants(triangle.index);
                // Find which triangle is above it and do a seam pass on it
            }
            else if (seamCount == 1)
            {
                if (seamA1)
                {
                    triangle.seamed = 1;

                    if (triangle.v1 == triangle.a1.v3)
                    {
                        triangle.seamVertex = triangle.a1.d4.v1;
                    }
                    else if (triangle.v2 == triangle.a1.v3)
                    {
                        triangle.seamVertex = triangle.a1.d4.v2;
                    }
                    else
                    {
                        triangle.seamVertex = triangle.a1.d4.v3;
                    }
                }
                else if (seamA2)
                {
                    triangle.seamed = 2;

                    if (triangle.v3 == triangle.a2.v2)
                    {
                        triangle.seamVertex = triangle.a2.d4.v1;
                    }
                    else
                    {
                        triangle.seamVertex = triangle.a2.d4.v3;
                    }
                }
                else if (seamA3)
                {
                    triangle.seamed = 3;

                    if (triangle.v3 == triangle.a3.v1)
                    {
                        triangle.seamVertex = triangle.a3.d4.v2;
                    }
                    else
                    {
                        triangle.seamVertex = triangle.a3.d4.v3;
                    }
                }
            }
            else if (seamCount == 3)
            {
                RecurseFaceAndDescendants(triangle.index);
            }
        }

        private void CreateIcoSphere()
        {
            faces = new Dictionary<int, Triangle>();

            CreateUnitIcosahedron();
            latestIndex = faces.Count;

            for (int i = 0; i < startingRecursiveDepth; i++)
            {
                UniformlyRecurse();
            }

            PurgeAncestry();
        }

        private void CreateUnitIcosahedron()
        {
            // golden ratio
            float t = (1f + Mathf.Sqrt(5.0f)) * 0.5f;

            // create unit vertices with 3 orthogonal rectangles
            Dictionary<int, Vector3> vertices = new Dictionary<int, Vector3>
            {
                // four vertices of a golden rectangle r1
                { 0, FastNorimalize(new Vector3(-1, t, 0)) },
                { 1, FastNorimalize(new Vector3(1, t, 0)) },
                { 2, FastNorimalize(new Vector3(-1, -t, 0)) },
                { 3, FastNorimalize(new Vector3(1, -t, 0)) },

                // four vertices of a golden rectangle orthagonal to the last r2
                { 4, FastNorimalize(new Vector3(0, -1, t)) },
                { 5, FastNorimalize(new Vector3(0, 1, t)) },
                { 6, FastNorimalize(new Vector3(0, -1, -t)) },
                { 7, FastNorimalize(new Vector3(0, 1, -t)) },

                // four vertices of a golden rectangle orthagonal to the last two r3
                { 8, FastNorimalize(new Vector3(t, 0, -1)) },
                { 9, FastNorimalize(new Vector3(t, 0, 1)) },
                { 10, FastNorimalize(new Vector3(-t, 0, -1)) },
                { 11, FastNorimalize(new Vector3(-t, 0, 1)) }

            };

            faces = new Dictionary<int, Triangle>
            {
                // 5 faces around point 0
                { 0, new Triangle(0, 0, vertices[0], vertices[11], vertices[5]) },
                { 1, new Triangle(1, 0, vertices[0], vertices[5], vertices[1]) },
                { 2, new Triangle(2, 0, vertices[0], vertices[1], vertices[7]) },
                { 3, new Triangle(3, 0, vertices[0], vertices[7], vertices[10]) },
                { 4, new Triangle(4, 0, vertices[0], vertices[10], vertices[11]) },

                // 5 adjacent faces
                { 5, new Triangle(5, 0, vertices[1], vertices[5], vertices[9]) },
                { 6, new Triangle(6, 0, vertices[5], vertices[11], vertices[4]) },
                { 7, new Triangle(7, 0, vertices[11], vertices[10], vertices[2]) },
                { 8, new Triangle(8, 0, vertices[10], vertices[7], vertices[6]) },
                { 9, new Triangle(9, 0, vertices[7], vertices[1], vertices[8]) },

                // 5 faces around point 3
                { 10, new Triangle(10, 0, vertices[3], vertices[9], vertices[4]) },
                { 11, new Triangle(11, 0, vertices[3], vertices[4], vertices[2]) },
                { 12, new Triangle(12, 0, vertices[3], vertices[2], vertices[6]) },
                { 13, new Triangle(13, 0, vertices[3], vertices[6], vertices[8]) },
                { 14, new Triangle(14, 0, vertices[3], vertices[8], vertices[9]) },

                // 5 adjacent faces
                { 15, new Triangle(15, 0, vertices[4], vertices[9], vertices[5]) },
                { 16, new Triangle(16, 0, vertices[2], vertices[4], vertices[11]) },
                { 17, new Triangle(17, 0, vertices[6], vertices[2], vertices[10]) },
                { 18, new Triangle(18, 0, vertices[8], vertices[6], vertices[7]) },
                { 19, new Triangle(19, 0, vertices[9], vertices[8], vertices[1]) }
            };

            // assign face adjacencies
            faces[0].a1 = faces[4];
            faces[0].a2 = faces[6];
            faces[0].a3 = faces[1];

            faces[1].a1 = faces[0];
            faces[1].a2 = faces[5];
            faces[1].a3 = faces[2];

            faces[2].a1 = faces[1];
            faces[2].a2 = faces[9];
            faces[2].a3 = faces[3];

            faces[3].a1 = faces[2];
            faces[3].a2 = faces[8];
            faces[3].a3 = faces[4];

            faces[4].a1 = faces[3];
            faces[4].a2 = faces[7];
            faces[4].a3 = faces[0];

            faces[5].a1 = faces[1];
            faces[5].a2 = faces[15];
            faces[5].a3 = faces[19];

            faces[6].a1 = faces[0];
            faces[6].a2 = faces[16];
            faces[6].a3 = faces[15];

            faces[7].a1 = faces[4];
            faces[7].a2 = faces[17];
            faces[7].a3 = faces[16];

            faces[8].a1 = faces[3];
            faces[8].a2 = faces[18];
            faces[8].a3 = faces[17];

            faces[9].a1 = faces[2];
            faces[9].a2 = faces[19];
            faces[9].a3 = faces[18];

            faces[10].a1 = faces[14];
            faces[10].a2 = faces[15];
            faces[10].a3 = faces[11];

            faces[11].a1 = faces[10];
            faces[11].a2 = faces[16];
            faces[11].a3 = faces[12];

            faces[12].a1 = faces[11];
            faces[12].a2 = faces[17];
            faces[12].a3 = faces[13];

            faces[13].a1 = faces[12];
            faces[13].a2 = faces[18];
            faces[13].a3 = faces[14];

            faces[14].a1 = faces[13];
            faces[14].a2 = faces[19];
            faces[14].a3 = faces[10];

            faces[15].a1 = faces[10];
            faces[15].a2 = faces[5];
            faces[15].a3 = faces[6];

            faces[16].a1 = faces[11];
            faces[16].a2 = faces[6];
            faces[16].a3 = faces[7];

            faces[17].a1 = faces[12];
            faces[17].a2 = faces[7];
            faces[17].a3 = faces[8];

            faces[18].a1 = faces[13];
            faces[18].a2 = faces[8];
            faces[18].a3 = faces[9];

            faces[19].a1 = faces[14];
            faces[19].a2 = faces[9];
            faces[19].a3 = faces[5];
        }

        private float FastInverseSqrt(float number)
        {
            const float threehalfs = 1.5f;
            float x2 = number * 0.5f;
            float y = number;
            // Convert float to int (reinterpret bits)
            byte[] bytes = BitConverter.GetBytes(y);
            int i = BitConverter.ToInt32(bytes, 0);
            // Apply the magic constant operation
            i = 0x5f3759df - (i >> 1);
            // Convert int back to float (reinterpret bits)
            bytes = BitConverter.GetBytes(i);
            y = BitConverter.ToSingle(bytes, 0);
            // Perform the Newton-Raphson iteration
            y = y * (threehalfs - (x2 * y * y));
            return y;
        }

        private Vector3 FastNorimalize(Vector3 vector)
        {
            return vector * FastInverseSqrt(vector.sqrMagnitude);
        }

        // this purges any triangles which are not currently visible, freeing up memory
        // this should only be called at the completion of construction,
        // when the icosphere is of a uniform recursive depth, will break if called after asymmetric recursion
        private void PurgeAncestry()
        {
            List<int> facesToPurge = new List<int>();

            foreach (Triangle triangle in faces.Values)
            {
                if (!triangle.visible)
                {
                    facesToPurge.Add(triangle.index);
                }
            }

            foreach (int face in facesToPurge)
            {
                faces.Remove(face);
            }
        }

        private void GetMeshData()
        {
            vertices = new List<Vector3>();
            triangles = new List<int>();
            UV = new List<Vector2>();

            meshToIcoSphereMap = new Dictionary<int, Triangle>();
            IcoSphereToUVMap = new Dictionary<int, int>();

            int currentMeshTriangle = 0;

            foreach (Triangle triangle in faces.Values)
            {
                // if the triangle is not visible, do not render it
                if (!triangle.visible) { continue; }

                // Calculate Offsets once
                if (triangle.v1Adjusted == Vector3.zero || triangle.v2Adjusted == Vector3.zero || triangle.v3Adjusted == Vector3.zero)
                {
                    triangle.v1Adjusted = CalculateHeight(triangle.v1);
                    triangle.v2Adjusted = CalculateHeight(triangle.v2);
                    triangle.v3Adjusted = CalculateHeight(triangle.v3);

                    triangle.centerAdjusted = (triangle.v1Adjusted + triangle.v2Adjusted + triangle.v3Adjusted) * 0.33333333333333333333f;
                }

                if (triangle.seamed > 0)
                {
                    if (triangle.seamed == 1)
                    {
                        vertices.Add(triangle.v1Adjusted);
                        vertices.Add(CalculateHeight(triangle.seamVertex));
                        vertices.Add(triangle.v3Adjusted);

                        vertices.Add(triangle.v2Adjusted);
                        vertices.Add(triangle.v3Adjusted);
                        vertices.Add(CalculateHeight(triangle.seamVertex));
                    }
                    else if (triangle.seamed == 2)
                    {
                        vertices.Add(triangle.v1Adjusted);
                        vertices.Add(CalculateHeight(triangle.seamVertex));
                        vertices.Add(triangle.v3Adjusted);

                        vertices.Add(triangle.v1Adjusted);
                        vertices.Add(triangle.v2Adjusted);
                        vertices.Add(CalculateHeight(triangle.seamVertex));
                    }
                    else if (triangle.seamed == 3)
                    {
                        vertices.Add(triangle.v2Adjusted);
                        vertices.Add(CalculateHeight(triangle.seamVertex));
                        vertices.Add(triangle.v1Adjusted);

                        vertices.Add(triangle.v3Adjusted);
                        vertices.Add(CalculateHeight(triangle.seamVertex));
                        vertices.Add(triangle.v2Adjusted);
                    }

                    //Triangle triangle1 = new Triangle(-1);
                    //Triangle triangle2 = new Triangle();

                    // meshToIcoSphereMap.Add(currentMeshTriangle, triangle);
                    // meshToIcoSphereMap.Add(currentMeshTriangle, triangle);

                    triangles.Add(currentMeshTriangle * 3);
                    triangles.Add((currentMeshTriangle * 3) + 1);
                    triangles.Add((currentMeshTriangle * 3) + 2);
                    triangles.Add((currentMeshTriangle * 3) + 3);
                    triangles.Add((currentMeshTriangle * 3) + 4);
                    triangles.Add((currentMeshTriangle * 3) + 5);
                    currentMeshTriangle += 2;
                    continue;
                }

                vertices.Add(triangle.v1Adjusted);
                vertices.Add(triangle.v2Adjusted);
                vertices.Add(triangle.v3Adjusted);

                // maintain a mapping of mesh triangle indices to abstract triangle indices
                meshToIcoSphereMap.Add(currentMeshTriangle, triangle);

                triangles.Add(currentMeshTriangle * 3);
                triangles.Add((currentMeshTriangle * 3) + 1);
                triangles.Add((currentMeshTriangle * 3) + 2);

                // create a mapping from the abstract triangle index to the UV index
                IcoSphereToUVMap.Add(triangle.index, UV.Count);

                // set UVs, maintaining track of which triangle corresponds to which UV index
                UV.Add(atlasUnobservedTriangleA);
                UV.Add(atlasUnobservedTriangleB);
                UV.Add(atlasUnobservedTriangleC);

                currentMeshTriangle++;
            }
        }

        private Vector3 CalculateHeight(Vector3 vertex)
        {
            return vertex * (radius * Noise.GenerateValue(noiseLayer, vertex));
        }

        private void CreateMesh()
        {
            if (vertices.Count > 65534)
            {
                Debug.Log("Max 16bit vertex count of 65534 excceded by " + (vertices.Count - 65534));
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.triangles = triangles.ToArray();
            //mesh.uv = UV.ToArray();
            //meshCollider.sharedMesh = mesh;
        }

        private Vector3 Midpoint(Vector3 p1, Vector3 p2)
        {
            return new Vector3((p1.x + p2.x) * 0.5f, (p1.y + p2.y) * 0.5f, (p1.z + p2.z) * 0.5f);
        }

        private void UniformlyRecurse()
        {
            Dictionary<int, Triangle> temporaryFaces = new Dictionary<int, Triangle>();

            foreach (Triangle triangle in faces.Values)
            {
                if (triangle.visible)
                {
                    temporaryFaces.Add(triangle.index, triangle);
                }
            }

            foreach (Triangle triangle in temporaryFaces.Values)
            {
                RecurseFace(triangle.index);
            }
        }

        private void RecurseFace(int index)
        {
            Triangle recurseFace = faces[index];

            // if it has desendents then simply turn off current and turn on decendants
            if (recurseFace.d1 != null || recurseFace.d2 != null || recurseFace.d3 != null || recurseFace.d4 != null)
            {
                recurseFace.visible = false;
                recurseFace.d1.visible = true;
                recurseFace.d2.visible = true;
                recurseFace.d3.visible = true;
                recurseFace.d4.visible = true;
                return;
            }

            int nextDepth = recurseFace.depth + 1;

            // midpoint a, between v1 and v2, projected to the unit sphere
            // midpoint b, between v2 and v3, projected to the unit sphere
            // midpoint c, between v3 and v1, projected to the unit sphere

            // obtain the midpoints of each side of the triangle
            Vector3 a = FastNorimalize(Midpoint(recurseFace.v1, recurseFace.v2));
            Vector3 b = FastNorimalize(Midpoint(recurseFace.v2, recurseFace.v3));
            Vector3 c = FastNorimalize(Midpoint(recurseFace.v3, recurseFace.v1));

            // construct four triangles
            Triangle t1 = new Triangle(latestIndex++, recurseFace, nextDepth, recurseFace.v1, a, c);
            Triangle t2 = new Triangle(latestIndex++, recurseFace, nextDepth, a, recurseFace.v2, b);
            Triangle t3 = new Triangle(latestIndex++, recurseFace, nextDepth, c, b, recurseFace.v3);
            Triangle t4 = new Triangle(latestIndex++, recurseFace, nextDepth, b, c, a);

            // assign triangles as descendants of the parent
            recurseFace.d1 = t1;
            recurseFace.d2 = t2;
            recurseFace.d3 = t3;
            recurseFace.d4 = t4;

            // determine the adjacencies of each new triangle
            UpdateDescendant1Adjacencies(t1, true);
            UpdateDescendant2Adjacencies(t2, true);
            UpdateDescendant3Adjacencies(t3, true);
            UpdateDescendant4Adjacencies(t4, true);

            // add new faces to the dictionary
            faces.Add(t1.index, t1);
            faces.Add(t2.index, t2);
            faces.Add(t3.index, t3);
            faces.Add(t4.index, t4);

            recurseFace.visible = false;
        }

        // Recurse a single face of the icosphere, and all of its descendants for N generations.
        // For example, for N=1, we will recurse the face and all of its direct descendants.
        // For N=2, we will recurse the face, its direct descendants, and its "grand-descendants."
        public void RecurseFaceAndDescendants(int index)
        {
            RecurseSingleFaceAndDescendants(index, 0, 1);
        }

        private void RecurseSingleFaceAndDescendants(int index, int currentGeneration, int targetGeneration)
        {
            if (currentGeneration < targetGeneration)
            {
                // Recurse this face.
                RecurseFace(index);

                // Recurse descendants.
                RecurseSingleFaceAndDescendants(faces[index].d1.index, currentGeneration + 1, targetGeneration);
                RecurseSingleFaceAndDescendants(faces[index].d2.index, currentGeneration + 1, targetGeneration);
                RecurseSingleFaceAndDescendants(faces[index].d3.index, currentGeneration + 1, targetGeneration);
                RecurseSingleFaceAndDescendants(faces[index].d4.index, currentGeneration + 1, targetGeneration);
            }
        }

        private void AscendFace(int index)
        {
            Triangle triangle = faces[index];

            // If the triangle is not visible, or if the triangle is above the target depth, no need to act.
            if (!triangle.visible || triangle.depth <= triangle.depth - 1) { return; }
            // If the triangle is below the taret depth, set it to invisible.
            triangle.visible = false;

            triangle.parent.visible = true;
        }

        // 1: descendant has co-descendants of matching recursive depth, co-descendants will be the descendants of the parent triangle’s adjacencies
        // 2: descendant has no co-descendants of matching recursive depth, adjacencies will be of a shallower depth.
        // 3: parent’s second adjacency becomes twice recursed, descendant 3 will have numerous second-adjacencies, of a deeper recursive depth
        // 4: fourth descendant always has three guaranteed adjacencies: the first, second and third descendants
        // ignore case 3 of "n adjacencies", instead a triangle’s adjacency is always the deepest co-descendant which does not exceed the Triangle’s own depth
        // case 3 requires we maintain data on invisible ancestor triangles

        // descendant 1’s a1 is always either the parent’s a1, or among parent’s a1 descendants
        // descendant 1’s a2 is always d4
        // descendant 1’s a3 is always either the parent’s a3, or among parent’s a3 descendants

        // descendant 2’s a1 is always either the parent’s a1, or among parent’s a1 descendants
        // descendant 2’s a2 is always either the parent’s a2, or among parent’s a2 descendants
        // descendant 2’s a3 is always d4

        // descendant 3’s a1 is always d4
        // descendant 3’s a2 is always either the parent’s a2, or among parent’s a2 descendants
        // descendant 3’s a3 is always either the parent’s a3, or among parent’s a3 descendants

        // descendant 4’s a1 is always d3
        // descendant 4’s a2 is always d1
        // descendant 4’s a3 is always d2

        // triangle orientation unknown, need to do vertex search and comparison
        // when we create a new descendant, discover descendant’s adjacencies, update all of those adjacencies with knowledge of new descendant's
        private void UpdateDescendant1Adjacencies(Triangle t, bool recurse)
        {
            // update the adjacencies of the triangle t, and also update the adjacencies of every neighboring triangle
            // if recurse is set to true, we need to update neighbors, and if it is false, then this is a neighbor's update; don't update neighbors

            // obtain relevant parental adjacencies
            Triangle parentalNeighbor1 = t.parent.a1;
            Triangle parentalNeighbor3 = t.parent.a3;

            t.a2 = t.parent.d4;

            Triangle deepestDescendantOfParentalNeighbor1 = DescendToRecursiveLevel(parentalNeighbor1, t.depth);

            // either we will reach a matching depth, or we will reach a more shallow depth
            if (deepestDescendantOfParentalNeighbor1.depth < t.depth)
            {
                // if we have reached a more shallow depth, this triangle is t's neighbor
                t.a1 = deepestDescendantOfParentalNeighbor1;

                // in this case, the deepest descendant of parental neighbor 1 needs no adjacency update
                // it's adjacency is at a level more shallow than t
            }
            else
            {
                // if we have reached a matching depth, we must scan all co-descendants for an adjacency
                t.a1 = ScanForSharedVertices(t, deepestDescendantOfParentalNeighbor1.parent);

                // in this case, the co-descendants of the parental neighbor need an adjacency update; they need knowledge of t and its siblings
                if (recurse)
                {
                    // this seems like a heavy handed solution, maybe there is a more graceful way to update these co-descendants

                    UpdateDescendant1Adjacencies(deepestDescendantOfParentalNeighbor1.parent.d1, false);
                    UpdateDescendant2Adjacencies(deepestDescendantOfParentalNeighbor1.parent.d2, false);
                    UpdateDescendant3Adjacencies(deepestDescendantOfParentalNeighbor1.parent.d3, false);
                }
            }

            Triangle deepestDescendantOfParentalNeighbor3 = DescendToRecursiveLevel(parentalNeighbor3, t.depth);

            // either we will reach a matching depth, or we will reach a more shallow depth
            if (deepestDescendantOfParentalNeighbor3.depth < t.depth)
            {
                // if we have reached a more shallow depth, this triangle is t's neighbor
                t.a3 = deepestDescendantOfParentalNeighbor3;

                // in this case, the deepest descendant of parental neighbor 3 needs no adjacency update
                // it's adjacency is at a level more shallow than t
            }
            else
            {
                // if we have reached a matching depth, we must scan all co-descendants for an adjacency
                t.a3 = ScanForSharedVertices(t, deepestDescendantOfParentalNeighbor3.parent);

                // in this case, the co-descendants of the parental neighbor need an adjacency update; they need knowledge of t and its siblings
                // seems like a heavy handed solution, is a more graceful way to update these co-descendants
                if (recurse)
                {
                    UpdateDescendant1Adjacencies(deepestDescendantOfParentalNeighbor3.parent.d1, false);
                    UpdateDescendant2Adjacencies(deepestDescendantOfParentalNeighbor3.parent.d2, false);
                    UpdateDescendant3Adjacencies(deepestDescendantOfParentalNeighbor3.parent.d3, false);
                }
            }
        }

        private void UpdateDescendant2Adjacencies(Triangle t, bool recurse)
        {
            // descendant 2’s a1 is always either the parent’s a1, or among parent’s a1 descendants
            // descendant 2’s a2 is always either the parent’s a2, or among parent’s a2 descendants
            // descendant 2’s a3 is always d4

            // update the adjacencies of the triangle t, and also update the adjacencies of every neighboring triangle
            // if recurse is set to true, we need to update neighbors, and if it is false, then this is a neighbor's update; don't update neighbors

            // obtain relevant parental adjacencies
            Triangle parentalNeighbor1 = t.parent.a1;
            Triangle parentalNeighbor2 = t.parent.a2;

            t.a3 = t.parent.d4;

            Triangle deepestDescendantOfParentalNeighbor1 = DescendToRecursiveLevel(parentalNeighbor1, t.depth);

            // either we will reach a matching depth, or we will reach a more shallow depth
            if (deepestDescendantOfParentalNeighbor1.depth < t.depth)
            {
                // if we have reached a more shallow depth, this triangle is t's neighbor
                t.a1 = deepestDescendantOfParentalNeighbor1;

                // in this case, the deepest descendant of parental neighbor 1 needs no adjacency update
                // it's adjacency is at a level more shallow than t
            }
            else
            {
                // if we have reached a matching depth, we must scan all co-descendants for an adjacency
                t.a1 = ScanForSharedVertices(t, deepestDescendantOfParentalNeighbor1.parent);

                // in this case, the co-descendants of the parental neighbor need an adjacency update; they need knowledge of t and its siblings
                if (recurse)
                {
                    // this seems like a heavy handed solution, maybe there is a more graceful way to update these co-descendants

                    UpdateDescendant1Adjacencies(deepestDescendantOfParentalNeighbor1.parent.d1, false);
                    UpdateDescendant2Adjacencies(deepestDescendantOfParentalNeighbor1.parent.d2, false);
                    UpdateDescendant3Adjacencies(deepestDescendantOfParentalNeighbor1.parent.d3, false);
                }
            }

            Triangle deepestDescendantOfParentalNeighbor2 = DescendToRecursiveLevel(parentalNeighbor2, t.depth);

            // either we will reach a matching depth, or we will reach a more shallow depth
            if (deepestDescendantOfParentalNeighbor2.depth < t.depth)
            {
                // if we have reached a more shallow depth, this triangle is t's neighbor
                t.a2 = deepestDescendantOfParentalNeighbor2;

                // in this case, the deepest descendant of parental neighbor 3 needs no adjacency update
                // it's adjacency is at a level more shallow than t
            }
            else
            {
                // if we have reached a matching depth, we must scan all co-descendants for an adjacency
                t.a2 = ScanForSharedVertices(t, deepestDescendantOfParentalNeighbor2.parent);

                // in this case, the co-descendants of the parental neighbor need an adjacency update; they need knowledge of t and its siblings
                // seems like a heavy handed solution, is a more graceful way to update these co-descendants
                if (recurse)
                {
                    UpdateDescendant1Adjacencies(deepestDescendantOfParentalNeighbor2.parent.d1, false);
                    UpdateDescendant2Adjacencies(deepestDescendantOfParentalNeighbor2.parent.d2, false);
                    UpdateDescendant3Adjacencies(deepestDescendantOfParentalNeighbor2.parent.d3, false);
                }
            }
        }

        private void UpdateDescendant3Adjacencies(Triangle t, bool recurse)
        {
            // descendant 3’s a1 is always d4
            // descendant 3’s a2 is always either the parent’s a2, or among parent’s a2 descendants
            // descendant 3’s a3 is always either the parent’s a3, or among parent’s a3 descendants

            // update the adjacencies of the triangle t, and also update the adjacencies of every neighboring triangle
            // if recurse is set to true, we need to update neighbors, and if it is false, then this is a neighbor's update; don't update neighbors

            // obtain relevant parental adjacencies
            Triangle parentalNeighbor2 = t.parent.a2;
            Triangle parentalNeighbor3 = t.parent.a3;

            t.a1 = t.parent.d4;

            Triangle deepestDescendantOfParentalNeighbor2 = DescendToRecursiveLevel(parentalNeighbor2, t.depth);

            // either we will reach a matching depth, or we will reach a more shallow depth
            if (deepestDescendantOfParentalNeighbor2.depth < t.depth)
            {
                // if we have reached a more shallow depth, this triangle is t's neighbor
                t.a2 = deepestDescendantOfParentalNeighbor2;

                // in this case, the deepest descendant of parental neighbor 1 needs no adjacency update
                // it's adjacency is at a level more shallow than t
            }
            else
            {
                // if we have reached a matching depth, we must scan all co-descendants for an adjacency
                t.a2 = ScanForSharedVertices(t, deepestDescendantOfParentalNeighbor2.parent);

                // in this case, the co-descendants of the parental neighbor need an adjacency update; they need knowledge of t and its siblings
                if (recurse)
                {
                    // this seems like a heavy handed solution, maybe there is a more graceful way to update these co-descendants

                    UpdateDescendant1Adjacencies(deepestDescendantOfParentalNeighbor2.parent.d1, false);
                    UpdateDescendant2Adjacencies(deepestDescendantOfParentalNeighbor2.parent.d2, false);
                    UpdateDescendant3Adjacencies(deepestDescendantOfParentalNeighbor2.parent.d3, false);
                }
            }

            Triangle deepestDescendantOfParentalNeighbor3 = DescendToRecursiveLevel(parentalNeighbor3, t.depth);

            // either we will reach a matching depth, or we will reach a more shallow depth
            if (deepestDescendantOfParentalNeighbor3.depth < t.depth)
            {
                // if we have reached a more shallow depth, this triangle is t's neighbor
                t.a3 = deepestDescendantOfParentalNeighbor3;

                // in this case, the deepest descendant of parental neighbor 3 needs no adjacency update
                // it's adjacency is at a level more shallow than t
            }
            else
            {
                // if we have reached a matching depth, we must scan all co-descendants for an adjacency
                t.a3 = ScanForSharedVertices(t, deepestDescendantOfParentalNeighbor3.parent);

                // in this case, the co-descendants of the parental neighbor need an adjacency update; they need knowledge of t and its siblings
                // seems like a heavy handed solution, is a more graceful way to update these co-descendants
                if (recurse)
                {
                    UpdateDescendant1Adjacencies(deepestDescendantOfParentalNeighbor3.parent.d1, false);
                    UpdateDescendant2Adjacencies(deepestDescendantOfParentalNeighbor3.parent.d2, false);
                    UpdateDescendant3Adjacencies(deepestDescendantOfParentalNeighbor3.parent.d3, false);
                }
            }
        }

        private void UpdateDescendant4Adjacencies(Triangle t, bool recurse)
        {
            // descendant 4’s a1 is always d3
            // descendant 4’s a2 is always d1
            // descendant 4’s a3 is always d2

            t.a1 = t.parent.d3;
            t.a2 = t.parent.d1;
            t.a3 = t.parent.d2;

            if (recurse)
            {
                // this seems like a heavy handed solution, maybe there is a more graceful way to update these co-descendants

                UpdateDescendant1Adjacencies(t.parent.d1, false);
                UpdateDescendant2Adjacencies(t.parent.d2, false);
                UpdateDescendant3Adjacencies(t.parent.d3, false);
            }
        }

        private Triangle DescendToRecursiveLevel(Triangle t, int targetDepth)
        {
            // probe from triangle t to the specified recursive depth
            // if the level of depth does not exist, return the deepest available depth

            // if we are at the target depth, return this triangle
            if (t.depth == targetDepth)
            {
                return t;
            }

            // if this triangle has any null descendants, return this triangle
            if (t.d1 == null || t.d2 == null || t.d3 == null || t.d4 == null)
            {
                return t;
            }

            // get the deepest level available of each descendant
            Triangle deepestDescendant1 = DescendToRecursiveLevel(t.d1, targetDepth);
            Triangle deepestDescendant2 = DescendToRecursiveLevel(t.d2, targetDepth);
            Triangle deepestDescendant3 = DescendToRecursiveLevel(t.d3, targetDepth);
            Triangle deepestDescendant4 = DescendToRecursiveLevel(t.d4, targetDepth);

            // find the deepest descendant of the deepest descendants
            Triangle deepest = deepestDescendant1;
            deepest = (deepestDescendant2.depth > deepest.depth) ? deepestDescendant2 : deepest;
            deepest = (deepestDescendant3.depth > deepest.depth) ? deepestDescendant3 : deepest;
            deepest = (deepestDescendant4.depth > deepest.depth) ? deepestDescendant4 : deepest;

            return deepest;
        }

        private Triangle ScanForSharedVertices(Triangle scanningFrom, Triangle scanDescendantsOf)
        {
            // for each codescendant,
            Triangle[] descendants = new Triangle[]
            {
                scanDescendantsOf.d1,
                scanDescendantsOf.d2,
                scanDescendantsOf.d3,
                scanDescendantsOf.d4
            };

            Triangle adjacency = null;
            foreach (Triangle potentialAdjacency in descendants)
            {
                // if we have not yet found an adjacency,
                if (adjacency != null)
                {
                    break;
                }

                Vector3[] vertices = new Vector3[]
                {
                    potentialAdjacency.v1,
                    potentialAdjacency.v2,
                    potentialAdjacency.v3,
                };

                // for each vertex of this codescendant,
                int sharedVertices = 0;
                foreach (Vector3 vertex in vertices)
                {
                    // if the vertex matches one of the vertices of the triangle we are scanning from, log it
                    if (vertex.Equals(scanningFrom.v1) || vertex.Equals(scanningFrom.v2) || vertex.Equals(scanningFrom.v3))
                    {
                        sharedVertices++;
                    }
                    // if we have found two vertex matches, this is our adjacency; break
                    if (sharedVertices >= 2)
                    {
                        adjacency = potentialAdjacency;
                        break;
                    }
                }
            }
            return adjacency;
        }
    }
}