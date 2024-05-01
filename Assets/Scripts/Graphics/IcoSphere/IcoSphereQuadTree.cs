using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Decel
{
    public class IcoSphereQuadTree : MonoBehaviour
    {
        [SerializeField] private float radius = 1;
        [SerializeField] private int startingRecursiveDepth = 1;
        [SerializeField] private Mesh mesh;
        private Dictionary<int, Triangle> faces;
        private List<int> triangles;
        private List<Vector3> vertices;
        private List<Vector2> UV;
        private Dictionary<int, Triangle> meshToIcoSphereMap;
        private Dictionary<int, int> IcoSphereToUVMap;
        private HashSet<int> observationGroup;
        [SerializeField] private int observationCenter;
        [SerializeField] private int adjacencySearchRadius;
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
        private int targetDepth;
        private int priorDepth;

        private void Start()
        {
            cameraTransfrom = FindObjectOfType<LocalCamera>(true).transform;

            CreateIcoSphere();

            mesh = GetComponent<MeshFilter>().mesh;
            observationGroup = new HashSet<int>();

            GetMeshData();
            CreateMesh();
        }

        private void Update()
        {
            updateMesh = false;

            // use for scaled space?
            // assumes sphere, inaccurate at low depths
            //var currentDistanceToSurface = (int)Mathf.Clamp((transform.position - cameraTransfrom.position).magnitude - radius, 0, Mathf.Infinity);

            // var cameraLocalPosition = transform.InverseTransformPoint(cameraTransfrom.position);
            // if (cameraLocalPosition != previousCameraLocalPosition)
            // {
            var temporaryFaces = new Dictionary<int, Triangle>();

            foreach (var triangle in faces.Values)
            {
                if (triangle.visible)
                {
                    temporaryFaces.Add(triangle.index, triangle);
                }
            }

            foreach (var triangle in temporaryFaces.Values)
            {
                var trianglePosition = transform.position + triangle.center * radius;
                var distance = (trianglePosition - cameraTransfrom.position).magnitude;

                if (distance >= 200)
                {
                    targetDepth = startingRecursiveDepth;
                    //Debug.DrawLine(cameraTransfrom.position, trianglePosition);
                }
                if (distance < 200)
                {
                    targetDepth = startingRecursiveDepth + 1;
                }
                if (distance < 100)
                {
                    targetDepth = startingRecursiveDepth + 2;
                }
                if (distance < 50)
                {
                    targetDepth = startingRecursiveDepth + 3;
                }
                if (distance < 25)
                {
                    targetDepth = startingRecursiveDepth + 4;
                }

                if (triangle.depth < targetDepth)
                {
                    var diffrence = targetDepth - triangle.depth;
                    RecurseFaceAndDescendants(triangle.index, diffrence);
                    updateMesh = true;
                    continue;
                }

                //Only works if you calculate and find all target depths before this is run, set target depth in triangle

                // if (triangle.parent.d1.depth > targetDepth && triangle.parent.d2.depth > targetDepth && triangle.parent.d3.depth > targetDepth
                // && triangle.parent.d4.depth > targetDepth)
                // {
                //     AscendFaceToDepth(triangle.index, targetDepth);
                //     updateMesh = true;
                //     continue;
                // }
            }

            if (priorDepth > targetDepth)
            {
                AscendToLevel(targetDepth); // Broken, ascends everything why?
                updateMesh = true;
            }
            priorDepth = targetDepth;
            // }
            // previousCameraLocalPosition = cameraLocalPosition;

            if (updateMesh == true)
            {
                GetMeshData();
                CreateMesh();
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
            var t = (1f + Mathf.Sqrt(5.0f)) / 2f;

            // create unit vertices with 3 orthogonal rectangles
            var vertices = new Dictionary<int, Vector3>
            {
                // four vertices of a golden rectangle r1
                { 0, AddToUnitIcosahedron(new Vector3(-1, t, 0)) },
                { 1, AddToUnitIcosahedron(new Vector3(1, t, 0)) },
                { 2, AddToUnitIcosahedron(new Vector3(-1, -t, 0)) },
                { 3, AddToUnitIcosahedron(new Vector3(1, -t, 0)) },

                // four vertices of a golden rectangle orthagonal to the last r2
                { 4, AddToUnitIcosahedron(new Vector3(0, -1, t)) },
                { 5, AddToUnitIcosahedron(new Vector3(0, 1, t)) },
                { 6, AddToUnitIcosahedron(new Vector3(0, -1, -t)) },
                { 7, AddToUnitIcosahedron(new Vector3(0, 1, -t)) },

                // four vertices of a golden rectangle orthagonal to the last two r3
                { 8, AddToUnitIcosahedron(new Vector3(t, 0, -1)) },
                { 9, AddToUnitIcosahedron(new Vector3(t, 0, 1)) },
                { 10, AddToUnitIcosahedron(new Vector3(-t, 0, -1)) },
                { 11, AddToUnitIcosahedron(new Vector3(-t, 0, 1)) }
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
            // simplify with function?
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

        private Vector3 AddToUnitIcosahedron(Vector3 vector)
        {
            float length = (float)Mathf.Sqrt(vector.x * vector.x + vector.y * vector.y + vector.z * vector.z);
            return new Vector3(vector.x / length, vector.y / length, vector.z / length);
        }

        // this purges any triangles which are not currently visible, freeing up memory
        // this should only be called at the completion of construction, 
        // when the icosphere is of a uniform recursive depth, will break if called after asymmetric recursion
        private void PurgeAncestry()
        {
            var facesToPurge = new List<int>();

            foreach (var triangle in faces.Values)
            {
                if (!triangle.visible)
                {
                    facesToPurge.Add(triangle.index);
                }
            }

            foreach (var face in facesToPurge)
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

            foreach (var triangle in faces.Values)
            {
                // if the triangle is not visible, do not render it
                if (!triangle.visible)
                {
                    continue;
                }

                vertices.Add(radius * new Vector3(triangle.v1.x, triangle.v1.y, triangle.v1.z));
                vertices.Add(radius * new Vector3(triangle.v2.x, triangle.v2.y, triangle.v2.z));
                vertices.Add(radius * new Vector3(triangle.v3.x, triangle.v3.y, triangle.v3.z));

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

        private void CreateMesh()
        {
            if (vertices.Count > 65534)
            {
                Debug.Log("Max 16bit vertex count of 65534 excceded by " + (vertices.Count - 65534));
            }

            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.uv = UV.ToArray();
            GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private Vector3 Midpoint(Vector3 p1, Vector3 p2)
        {
            return new Vector3((p1.x + p2.x) / 2f, (p1.y + p2.y) / 2f, (p1.z + p2.z) / 2f);
        }

        private void UniformlyRecurse()
        {
            var temporaryFaces = new Dictionary<int, Triangle>();

            foreach (var triangle in faces.Values)
            {
                if (triangle.visible)
                {
                    temporaryFaces.Add(triangle.index, triangle);
                }
            }

            foreach (var triangle in temporaryFaces.Values)
            {
                RecurseFace(triangle.index);
            }
        }

        private void RecurseFace(int index)
        {
            var recurseFace = faces[index];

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

            var nextDepth = recurseFace.depth + 1;

            // midpoint a, between v1 and v2, projected to the unit sphere
            // midpoint b, between v2 and v3, projected to the unit sphere
            // midpoint c, between v3 and v1, projected to the unit sphere

            // obtain the midpoints of each side of the triangle
            Vector3 a = AddToUnitIcosahedron(Midpoint(recurseFace.v1, recurseFace.v2));
            Vector3 b = AddToUnitIcosahedron(Midpoint(recurseFace.v2, recurseFace.v3));
            Vector3 c = AddToUnitIcosahedron(Midpoint(recurseFace.v3, recurseFace.v1));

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
        public void RecurseFaceAndDescendants(int index, int targetGeneration)
        {
            RecurseSingleFaceAndDescendants(index, 0, targetGeneration);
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

        private void AscendToLevel(int targetDepth)
        {
            foreach (var triangle in faces.Values)
            {
                // If the triangle is not visible, or if the triangle is above the target depth, no need to act.
                if (!triangle.visible || triangle.depth <= targetDepth) { continue; }
                // If the triangle is below the taret depth, set it to invisible.
                triangle.visible = false;
                // Check adjacencies. The adjacencies must be at the same depth. Otherwise, for triangles at the edge
                // of the observation region, We could set neighboring triangles at a lesser depth to invisible by accident.
                if (triangle.a1.depth == triangle.depth)
                {
                    triangle.a1.visible = false;
                }

                if (triangle.a2.depth == triangle.depth)
                {
                    triangle.a2.visible = false;
                }

                if (triangle.a3.depth == triangle.depth)
                {
                    triangle.a3.visible = false;
                }

                // Find the parent at the target depth, recursive moves up tree
                var currentDepth = triangle.depth;
                var currentTriangle = triangle;
                while (currentDepth > targetDepth)
                {
                    var parent = currentTriangle.parent;
                    currentTriangle = parent;
                    currentDepth = parent.depth;
                }
                // Set the parent to visible
                currentTriangle.visible = true;
            }
        }

        private void AscendFaceToDepth(int index, int targetDepth)
        {
            var triangle = faces[index];

            // If the triangle is not visible, or if the triangle is above the target depth, no need to act.
            if (!triangle.visible || triangle.depth <= targetDepth) { return; }
            // If the triangle is below the taret depth, set it to invisible.
            triangle.visible = false;
            // Check adjacencies. The adjacencies must be at the same depth. Otherwise, for triangles at the edge
            // of the observation region, We could set neighboring triangles at a lesser depth to invisible by accident.


            // Find the parent at the target depth, recursive moves up tree
            var currentDepth = triangle.depth;
            var currentTriangle = triangle;
            while (currentDepth > targetDepth)
            {
                var parent = currentTriangle.parent;
                currentTriangle = parent;
                currentDepth = parent.depth;
            }
            // Set the parent to visible
            currentTriangle.visible = true;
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

            // otherwise, scan for descendants
            int currentDepth = t.depth;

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
            var descendants = new Triangle[]
            {
                scanDescendantsOf.d1,
                scanDescendantsOf.d2,
                scanDescendantsOf.d3,
                scanDescendantsOf.d4
            };

            Triangle adjacency = null;
            foreach (var potentialAdjacency in descendants)
            {
                // if we have not yet found an adjacency,
                if (adjacency != null)
                {
                    break;
                }

                var vertices = new Vector3[]
                {
                    potentialAdjacency.v1,
                    potentialAdjacency.v2,
                    potentialAdjacency.v3,
                };

                // for each vertex of this codescendant,
                int sharedVertices = 0;
                foreach (var vertex in vertices)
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

        // private HashSet<Triangle> CoupledRingSearch(Triangle center, int radius)
        // {
        //     // Initialize Collections
        //     HashSet<Triangle> adjacencies = new HashSet<Triangle>();
        //     HashSet<Triangle> ring1 = new HashSet<Triangle>();
        //     HashSet<Triangle> ring2 = new HashSet<Triangle>();

        //     // Add the origin to the collection of all adjacencies and make it ring 1
        //     adjacencies.Add(center);
        //     ring1.Add(center);

        //     // Begin coupled ring search
        //     Ring1Search(adjacencies, ring1, ring2, radius, 0);

        //     return adjacencies;
        // }

        // // Search ring 1 for adjacencies.
        // private void Ring1Search(HashSet<Triangle> allAdjacencies, HashSet<Triangle> ring1, HashSet<Triangle> ring2, int radius, int currentBreadth)
        // {
        //     // If we have not yet reached the search radius,
        //     if (currentBreadth < radius)
        //     {
        //         // Set up a buffer
        //         HashSet<Triangle> buffer = new HashSet<Triangle>();

        //         // For each triangle in ring 1,
        //         foreach (Triangle t in ring1)
        //         {
        //             // Add adjacencies (duplicates will be skipped).
        //             if (t.a1.visible)
        //             {
        //                 // Add adjacency 1 to all adjacencies.
        //                 allAdjacencies.Add(t.a1);

        //                 // If adjacency 1 is not present in ring 2, save it to be added to the next ring 2.
        //                 if (!ring2.Contains(t.a1))
        //                 {
        //                     // Save adjacency 1 to be added to Ring 2.
        //                     buffer.Add(t.a1);
        //                 }
        //             }
        //             if (t.a2.visible)
        //             {
        //                 // Add adjacency 2 to all adjacencies.
        //                 allAdjacencies.Add(t.a2);

        //                 // If adjacency 2 is not present in ring 2, save it to be added to the next ring 2.
        //                 if (!ring2.Contains(t.a2))
        //                 {
        //                     // Save adjacency 2 to be added to Ring 2.
        //                     buffer.Add(t.a2);
        //                 }
        //             }
        //             if (t.a3.visible)
        //             {
        //                 // Add adjacency 3 to all adjacencies.
        //                 allAdjacencies.Add(t.a3);

        //                 // If adjacency 3 is not present in ring 2, save it to be added to the next ring 2.
        //                 if (!ring2.Contains(t.a3))
        //                 {
        //                     // Save adjacency 3 to be added to Ring 2.
        //                     buffer.Add(t.a3);
        //                 }
        //             }
        //         }

        //         // Now that we are done with the old Ring 2, we can clear it and reset it to the new ring 2.
        //         ring2.Clear();
        //         ring2 = buffer;

        //         // Initiate Ring 2 Search.
        //         Ring2Search(allAdjacencies, ring1, ring2, radius, currentBreadth + 1);
        //     }
        // }

        // // Search Ring 2 for adjacencies.
        // private void Ring2Search(HashSet<Triangle> allAdjacencies, HashSet<Triangle> ring1, HashSet<Triangle> ring2, int radius, int currentBreadth)
        // {
        //     // If we have not yet reached the search radius,
        //     if (currentBreadth < radius)
        //     {
        //         // Set up a buffer
        //         HashSet<Triangle> buffer = new HashSet<Triangle>();

        //         // For each triangle in ring 2,
        //         foreach (Triangle t in ring2)
        //         {
        //             // Add adjacencies (duplicates will be skipped).
        //             if (t.a1.visible)
        //             {
        //                 // Add adjacency 1 to all adjacencies.
        //                 allAdjacencies.Add(t.a1);

        //                 // If adjacency 1 is not present in ring 1, save it to be added to the next ring 1.
        //                 if (!ring1.Contains(t.a1))
        //                 {
        //                     buffer.Add(t.a1);
        //                 }
        //             }
        //             if (t.a2.visible)
        //             {
        //                 // Add adjacency 2 to all adjacencies.
        //                 allAdjacencies.Add(t.a2);

        //                 // If adjacency 2 is not present in ring 1, save it to be added to the next ring 1.
        //                 if (!ring1.Contains(t.a2))
        //                 {
        //                     buffer.Add(t.a2);
        //                 }
        //             }
        //             if (t.a3.visible)
        //             {
        //                 // Add adjacency 3 to all adjacencies.
        //                 allAdjacencies.Add(t.a3);

        //                 // If adjacency 3 is not present in ring 1, save it to be added to the next ring 1.
        //                 if (!ring1.Contains(t.a3))
        //                 {
        //                     buffer.Add(t.a3);
        //                 }
        //             }
        //         }

        //         // Now that we are done with the old ring 1, we can clear it and reset it to the new ring 1.
        //         ring1.Clear();
        //         ring1 = buffer;

        //         // Initialize Ring 1 search
        //         Ring1Search(allAdjacencies, ring1, ring2, radius, currentBreadth + 1);
        //     }
        // }
    }
}