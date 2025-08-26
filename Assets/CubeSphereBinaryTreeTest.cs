// CubeSphereBinaryTree.cs
// T-junction–free adaptive LOD cube-sphere with incremental neighbor linking,
// shared vertex pool, and optional collider sync.

using System.Collections.Generic;
using UnityEngine;

namespace Decel
{
    [RequireComponent(typeof(MeshFilter))]
    [DisallowMultipleComponent]
    public class CubeSphereBinaryTreeTest : MonoBehaviour
    {
        // ---------- Inspector ----------
        public enum LODMode { Thresholds, Distance }

        [Header("Planet")]
        [SerializeField] private float radius = 1f;
        [SerializeField] private bool flatShading = false;
        [SerializeField] private bool culling = false;

        [Header("LOD")]
        [SerializeField] private LODMode lodMode = LODMode.Thresholds;

        // Threshold mode (depth i uses thresholds[i] as target distance; array ordered far->near)
        [SerializeField] private int[] thresholds; // auto-filled if empty
                                                   // Distance mode (smooth)
        [SerializeField] private int distanceMaxDepth = 20;
        [SerializeField] private float distanceMin = 2f;
        [SerializeField] private float distanceMax = 40000f;

        [Header("Performance")]
        [SerializeField] private bool updateCollider = false;
        [SerializeField] private int maxOpsPerFrame = 0; // 0 = unlimited
        [SerializeField] private float cameraMoveSqr = 5f;
        [SerializeField] private float cameraRotateDeg = 10f;

        // ---------- Internals ----------
        private Mesh mesh;
        private MeshCollider meshCollider;
        private Camera mainCamera;
        private Transform camT;
        private Vector3 prevCamPos;
        private Quaternion prevCamRot;

        private FastNoiseLite noise;

        // prevent re-entrant splits across the same shared edge within a frame
        private readonly HashSet<Edge> splitGuard = new HashSet<Edge>();


        // Triangles by id
        private readonly Dictionary<int, Triangle> faces = new Dictionary<int, Triangle>();
        private int nextTriId = 12; // first 12 are roots

        // Vertex pool (shared across triangles)
        private readonly List<Vector3> vertexPool = new List<Vector3>();
        private readonly Dictionary<Vector3Int, int> vertexIdMap = new Dictionary<Vector3Int, int>();
        private readonly Dictionary<Edge, int> midpointCache = new Dictionary<Edge, int>(); // Edge -> vertex index

        // Edge map for incremental neighbor linking (each edge has up to 2 owners)
        private struct Edge
        {
            public int a, b;
            public Edge(int i, int j) { if (i < j) { a = i; b = j; } else { a = j; b = i; } }
            public override int GetHashCode() { unchecked { return (a * 73856093) ^ (b * 19349663); } }
            public override bool Equals(object o) => o is Edge e && e.a == a && e.b == b;
        }
        private struct EdgeEntry { public Triangle tri; public int slot; public EdgeEntry(Triangle t, int s) { tri = t; slot = s; } }
        private readonly Dictionary<Edge, List<EdgeEntry>> edgeMap = new Dictionary<Edge, List<EdgeEntry>>();

        private bool meshDirty;

        // ---------- Triangle ----------
        private class Triangle
        {
            public int index, depth;
            public bool active = true;

            public Triangle parent, leftChild, rightChild;
            public Triangle neighbor12, neighbor23, neighbor31;

            public int v1Index, v2Index, v3Index;
            public Vector3 v1, v2, v3; // local space
            public Vector3 normal;     // local space

            public Triangle(int id, Triangle parent, int depth, int i1, int i2, int i3, List<Vector3> vpool)
            {
                index = id; this.parent = parent; this.depth = depth;
                v1Index = i1; v2Index = i2; v3Index = i3;
                v1 = vpool[i1]; v2 = vpool[i2]; v3 = vpool[i3];
                normal = MathExtentions.FastNorimalize(Vector3.Cross(v2 - v1, v3 - v1));
            }

            public Vector3 Centroid() => (v1 + v2 + v3) * (1f / 3f);
        }

        // ---------- Unity ----------
        private void Start()
        {
            mainCamera = Camera.main;
            camT = mainCamera.transform;

            var mf = GetComponent<MeshFilter>();
            mesh = new Mesh { name = "CubeSphereBinaryTree" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mf.sharedMesh = mesh;

            meshCollider = GetComponent<MeshCollider>();

            noise = new FastNoiseLite();
            noise.SetNoiseType(FastNoiseLite.NoiseType.OpenSimplex2);
            noise.SetFractalType(FastNoiseLite.FractalType.FBm);
            noise.SetFractalLacunarity(2);
            noise.SetFractalOctaves(3);
            noise.SetFractalGain(0.5f);
            noise.SetFrequency(0.1f);

            if (lodMode == LODMode.Thresholds && (thresholds == null || thresholds.Length < 2))
            {
                thresholds = MakeThresholds(distanceMaxDepth, distanceMin, distanceMax);
            }

            CreateCubeSphere();
            BuildMesh();
            prevCamPos = camT.position;
            prevCamRot = camT.rotation;
        }

        private void Update()
        {
            bool camMoved = (camT.position - prevCamPos).sqrMagnitude > cameraMoveSqr ||
                            Quaternion.Angle(camT.rotation, prevCamRot) > cameraRotateDeg;

            if (!camMoved) return;

            prevCamPos = camT.position;
            prevCamRot = camT.rotation;

            // Decide splits/merges
            var toSplit = new List<Triangle>();
            var mergeParents = new HashSet<Triangle>(); // avoid duplicates

            foreach (var kv in faces)
            {
                Triangle t = kv.Value;
                if (!t.active) continue;

                int wanted = GetWantedDepth(t);
                if (wanted > t.depth)
                {
                    toSplit.Add(t);
                }
                else if (wanted < t.depth && t.parent != null && t.parent.leftChild != null && t.parent.rightChild != null)
                {
                    if (ShouldMergeParent(t.parent))
                        mergeParents.Add(t.parent);
                }
            }

            int ops = 0;
            // Splits
            foreach (var t in toSplit)
            {
                if (maxOpsPerFrame > 0 && ops >= maxOpsPerFrame) break;
                SplitFaceWithPropagation(t);
                ops++;
            }
            // Merges
            foreach (var p in mergeParents)
            {
                if (maxOpsPerFrame > 0 && ops >= maxOpsPerFrame) break;
                MergeParent(p);
                ops++;
            }

            if (meshDirty)
            {
                BuildMesh();
                meshDirty = false;
            }
            // allow splits again next frame
            splitGuard.Clear();
        }

        // ---------- Setup ----------
        private void CreateCubeSphere()
        {
            faces.Clear();
            edgeMap.Clear();
            vertexPool.Clear();
            vertexIdMap.Clear();
            midpointCache.Clear();
            nextTriId = 12;

            // Base cube corners (normalized directions)
            var v = new Dictionary<int, Vector3>
            {
                {0, MathExtentions.FastNorimalize(new Vector3(-1,-1,-1))},
                {1, MathExtentions.FastNorimalize(new Vector3( 1,-1,-1))},
                {2, MathExtentions.FastNorimalize(new Vector3(-1, 1,-1))},
                {3, MathExtentions.FastNorimalize(new Vector3( 1, 1,-1))},
                {4, MathExtentions.FastNorimalize(new Vector3(-1,-1, 1))},
                {5, MathExtentions.FastNorimalize(new Vector3( 1,-1, 1))},
                {6, MathExtentions.FastNorimalize(new Vector3(-1, 1, 1))},
                {7, MathExtentions.FastNorimalize(new Vector3( 1, 1, 1))}
            };

            // Bake base vertex positions with height
            var id = new Dictionary<int, int>();
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = v[i];
                Vector3 pos = dir * Height(dir);
                id[i] = GetVertexId(pos);
            }

            // 12 root triangles (same winding as original script)
            AddRoot(0, id[0], id[2], id[3]);
            AddRoot(1, id[3], id[1], id[0]);
            AddRoot(2, id[6], id[5], id[7]);
            AddRoot(3, id[4], id[5], id[6]);
            AddRoot(4, id[6], id[2], id[0]);
            AddRoot(5, id[0], id[4], id[6]);
            AddRoot(6, id[1], id[3], id[5]);
            AddRoot(7, id[3], id[7], id[5]);
            AddRoot(8, id[6], id[3], id[2]);
            AddRoot(9, id[6], id[7], id[3]);
            AddRoot(10, id[5], id[4], id[0]);
            AddRoot(11, id[1], id[5], id[0]);

            // Register edges for neighbor linking
            foreach (var t in faces.Values)
            {
                RegisterTriangleEdges(t);
            }
        }

        private void AddRoot(int idx, int i1, int i2, int i3)
        {
            var t = new Triangle(idx, null, 0, i1, i2, i3, vertexPool);
            faces[idx] = t;
        }

        // ---------- LOD helpers ----------
        private int[] MakeThresholds(int N, float minDist, float maxDist)
        {
            var T = new int[Mathf.Max(2, N)];
            float ratio = Mathf.Log(maxDist / minDist);
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                float d = minDist * Mathf.Exp(ratio * t);
                T[N - 1 - i] = Mathf.RoundToInt(d);
            }
            return T;
        }

        private int GetWantedDepth(Triangle t)
        {
            // use centroid distance in world space
            Vector3 worldCentroid = transform.TransformPoint(t.Centroid());
            float d2 = (camT.position - worldCentroid).sqrMagnitude;

            if (lodMode == LODMode.Thresholds)
            {
                return FindWantedDepth(thresholds, d2, 0, thresholds.Length - 1);
            }
            else
            {
                float d = Mathf.Sqrt(d2);
                float minD = Mathf.Max(0.0001f, distanceMin);
                float maxD = Mathf.Max(minD + 0.0001f, distanceMax);
                float tlin = Mathf.Clamp01((Mathf.Log(d) - Mathf.Log(minD)) / (Mathf.Log(maxD) - Mathf.Log(minD)));
                int maxDepth = Mathf.Max(1, distanceMaxDepth) - 1;
                int depth = Mathf.RoundToInt(maxDepth * (1f - tlin));
                return Mathf.Clamp(depth, 0, maxDepth);
            }
        }

        private int FindWantedDepth(int[] thresh, float distanceSqr, int top, int bottom)
        {
            if (top > bottom) return Mathf.Clamp(bottom, 0, thresh.Length - 1);
            int mid = (top + bottom) >> 1;
            float midSqr = thresh[mid] * thresh[mid];
            if (distanceSqr > midSqr) return FindWantedDepth(thresh, distanceSqr, top, mid - 1);
            if (distanceSqr < midSqr) return FindWantedDepth(thresh, distanceSqr, mid + 1, bottom);
            return mid;
        }

        // ---------- Split / Merge ----------
        private void SplitFaceWithPropagation(Triangle tri, int forceEdge = -1)
        {
            if (tri.depth >= MaxDepthAllowed()) return;
            if (!tri.active)
            {
                if (tri.leftChild != null) { tri.leftChild.active = true; tri.rightChild.active = true; }
                return;
            }

            int edgeSlot = forceEdge >= 0 ? forceEdge : LongestEdgeSlot(tri, out _);

            // compute the *current* edge vertices and guard this shared edge
            int a, b; GetEdgeVertexIndices(tri, edgeSlot, out a, out b);
            var guardKey = new Edge(a, b);
            if (!splitGuard.Add(guardKey)) return; // already processing this edge in this frame

            // ensure neighbor conforms (but guard prevents bounce-back)
            Triangle neighbor = GetNeighborBySlot(tri, edgeSlot);
            if (neighbor != null && neighbor.active && neighbor.depth < tri.depth + 1)
            {
                int nbrEdgeSlot = FindEdgeSlot(neighbor, a, b);
                SplitFaceWithPropagation(neighbor, nbrEdgeSlot);
            }

            // perform this split
            PerformSplit(tri, edgeSlot);
            meshDirty = true;
        }


        private void PerformSplit(Triangle tri, int edgeSlot)
        {
            // Unregister parent edges temporarily
            UnregisterTriangleEdges(tri);

            int a, b; GetEdgeVertexIndices(tri, edgeSlot, out a, out b);
            int m = GetOrCreateMidpointVertex(a, b);

            Triangle L, R;
            if (edgeSlot == 0) // 12
            {
                // L: (v3, v1, m)   R: (v2, v3, m)
                L = NewChild(tri, tri.v3Index, tri.v1Index, m);
                R = NewChild(tri, tri.v2Index, tri.v3Index, m);
            }
            else if (edgeSlot == 1) // 23
            {
                // L: (v1, v2, m)   R: (v3, v1, m)
                L = NewChild(tri, tri.v1Index, tri.v2Index, m);
                R = NewChild(tri, tri.v3Index, tri.v1Index, m);
            }
            else // 31
            {
                // L: (v2, v3, m)   R: (v1, v2, m)
                L = NewChild(tri, tri.v2Index, tri.v3Index, m);
                R = NewChild(tri, tri.v1Index, tri.v2Index, m);
            }

            tri.leftChild = L; tri.rightChild = R; tri.active = false;

            faces[L.index] = L; faces[R.index] = R;

            // Register children edges (this links neighbors incrementally, including sibling)
            RegisterTriangleEdges(L);
            RegisterTriangleEdges(R);

            L.active = true; R.active = true;
        }

        private void MergeParent(Triangle parent)
        {
            if (parent == null || parent.leftChild == null || parent.rightChild == null) return;
            if (!ShouldMergeParent(parent)) return;

            // Remove children edges
            UnregisterTriangleEdges(parent.leftChild);
            UnregisterTriangleEdges(parent.rightChild);

            parent.leftChild.active = false;
            parent.rightChild.active = false;

            parent.active = true;

            // Re-register parent edges to relink to neighbors
            RegisterTriangleEdges(parent);

            meshDirty = true;
        }

        private bool ShouldMergeParent(Triangle parent)
        {
            if (parent.leftChild == null || parent.rightChild == null) return false;
            if (!parent.leftChild.active || !parent.rightChild.active) return false;

            // children should not be needed at deeper level
            if (GetWantedDepth(parent.leftChild) > parent.depth) return false;
            if (GetWantedDepth(parent.rightChild) > parent.depth) return false;

            // neighbors around both children must not be deeper than parent
            foreach (var child in new[] { parent.leftChild, parent.rightChild })
            {
                Triangle[] nbrs = { child.neighbor12, child.neighbor23, child.neighbor31 };
                for (int i = 0; i < 3; i++)
                {
                    var n = nbrs[i];
                    if (n != null && n.active && n.depth > parent.depth) return false;
                }
            }
            return true;
        }

        private int MaxDepthAllowed()
        {
            return lodMode == LODMode.Thresholds ? Mathf.Max(1, thresholds.Length) - 1 : Mathf.Max(1, distanceMaxDepth) - 1;
        }

        private int LongestEdgeSlot(Triangle t, out float maxLenSqr)
        {
            float e12 = (t.v1 - t.v2).sqrMagnitude;
            float e23 = (t.v2 - t.v3).sqrMagnitude;
            float e31 = (t.v3 - t.v1).sqrMagnitude;
            if (e12 >= e23 && e12 >= e31) { maxLenSqr = e12; return 0; }
            if (e23 >= e12 && e23 >= e31) { maxLenSqr = e23; return 1; }
            maxLenSqr = e31; return 2;
        }

        // ---------- Edge/Neighbor utils ----------
        private void GetEdgeVertexIndices(Triangle t, int slot, out int a, out int b)
        {
            if (slot == 0) { a = t.v1Index; b = t.v2Index; }
            else if (slot == 1) { a = t.v2Index; b = t.v3Index; }
            else { a = t.v3Index; b = t.v1Index; }
        }

        private int FindEdgeSlot(Triangle t, int a, int b)
        {
            if ((t.v1Index == a && t.v2Index == b) || (t.v1Index == b && t.v2Index == a)) return 0;
            if ((t.v2Index == a && t.v3Index == b) || (t.v2Index == b && t.v3Index == a)) return 1;
            return 2;
        }

        private Triangle GetNeighborBySlot(Triangle t, int slot)
        {
            if (slot == 0) return t.neighbor12;
            if (slot == 1) return t.neighbor23;
            return t.neighbor31;
        }

        private Triangle NewChild(Triangle parent, int i1, int i2, int i3)
        {
            var t = new Triangle(nextTriId++, parent, parent.depth + 1, i1, i2, i3, vertexPool);
            return t;
        }

        private void RegisterTriangleEdges(Triangle t)
        {
            RegisterEdge(t, t.v1Index, t.v2Index, 0);
            RegisterEdge(t, t.v2Index, t.v3Index, 1);
            RegisterEdge(t, t.v3Index, t.v1Index, 2);
        }

        private void RegisterEdge(Triangle t, int i, int j, int slot)
        {
            var key = new Edge(i, j);
            if (!edgeMap.TryGetValue(key, out var list))
            {
                list = new List<EdgeEntry>(2);
                edgeMap[key] = list;
            }

            // Link to existing owner if present
            for (int k = 0; k < list.Count; k++)
            {
                var other = list[k];
                if (other.tri == null || !other.tri.active) continue;

                // set neighbors both ways
                SetNeighborBySlot(t, slot, other.tri);
                SetNeighborBySlot(other.tri, other.slot, t);
                break; // only two owners ever
            }

            list.Add(new EdgeEntry(t, slot));
        }

        private void UnregisterTriangleEdges(Triangle t)
        {
            UnregisterEdge(new Edge(t.v1Index, t.v2Index), t);
            UnregisterEdge(new Edge(t.v2Index, t.v3Index), t);
            UnregisterEdge(new Edge(t.v3Index, t.v1Index), t);
        }

        private void UnregisterEdge(Edge key, Triangle owner)
        {
            if (!edgeMap.TryGetValue(key, out var list)) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].tri == owner) list.RemoveAt(i);
            }
            if (list.Count == 0) edgeMap.Remove(key);
        }

        private void SetNeighborBySlot(Triangle t, int slot, Triangle neighbor)
        {
            if (slot == 0) t.neighbor12 = neighbor;
            else if (slot == 1) t.neighbor23 = neighbor;
            else t.neighbor31 = neighbor;
        }

        // ---------- Vertex pool ----------
        private static Vector3Int Quant(Vector3 v)
        {
            const float k = 1e6f; // micrometer quantization in local units
            return new Vector3Int(Mathf.RoundToInt(v.x * k), Mathf.RoundToInt(v.y * k), Mathf.RoundToInt(v.z * k));
        }

        private int GetVertexId(Vector3 p)
        {
            var q = Quant(p);
            if (vertexIdMap.TryGetValue(q, out int id)) return id;
            id = vertexPool.Count;
            vertexPool.Add(p);
            vertexIdMap[q] = id;
            return id;
        }

        private int GetOrCreateMidpointVertex(int ia, int ib)
        {
            var key = new Edge(ia, ib);
            if (midpointCache.TryGetValue(key, out int midId)) return midId;

            Vector3 pa = vertexPool[ia];
            Vector3 pb = vertexPool[ib];

            // Project to unit sphere direction then apply height
            Vector3 dir = MathExtentions.FastNorimalize(pa + pb);
            Vector3 pos = dir * Height(dir);

            midId = GetVertexId(pos);
            midpointCache[key] = midId;
            return midId;
        }

        private float Height(Vector3 unitDir)
        {
            // unitDir expected normalized direction (we pass normalized vectors)
            float h = radius * (1f + noise.GetNoise(unitDir.x, unitDir.y, unitDir.z) * 0.1f);
            return h;
        }

        // ---------- Mesh build ----------
        private void BuildMesh()
        {
            if (flatShading)
                BuildMeshFlat();
            else
                BuildMeshSmooth();

            mesh.RecalculateBounds();

            if (updateCollider)
            {
                if (!meshCollider) meshCollider = GetComponent<MeshCollider>();
                if (meshCollider)
                {
                    meshCollider.sharedMesh = null;
                    meshCollider.sharedMesh = mesh;
                }
            }
        }

        private void BuildMeshFlat()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var idxs = new List<int>();

            Vector3 camLocal = transform.InverseTransformPoint(camT.position);

            int triIdx = 0;
            foreach (var kv in faces)
            {
                Triangle t = kv.Value;
                if (!t.active) continue;

                bool front = true;
                if (culling)
                {
                    Vector3 toCam = camLocal - t.Centroid();
                    front = Vector3.Dot(t.normal, toCam) > 0f;
                }
                if (!front) continue;

                verts.Add(vertexPool[t.v1Index]);
                verts.Add(vertexPool[t.v2Index]);
                verts.Add(vertexPool[t.v3Index]);

                norms.Add(t.normal);
                norms.Add(t.normal);
                norms.Add(t.normal);

                idxs.Add(triIdx * 3 + 0);
                idxs.Add(triIdx * 3 + 1);
                idxs.Add(triIdx * 3 + 2);
                triIdx++;
            }

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(idxs, 0);
            mesh.SetNormals(norms);
        }

        private void BuildMeshSmooth()
        {
            // Collect used vertices and remap indices
            var used = new HashSet<int>();
            Vector3 camLocal = transform.InverseTransformPoint(camT.position);

            foreach (var kv in faces)
            {
                Triangle t = kv.Value;
                if (!t.active) continue;

                if (culling)
                {
                    Vector3 toCam = camLocal - t.Centroid();
                    if (Vector3.Dot(t.normal, toCam) <= 0f) continue;
                }

                used.Add(t.v1Index);
                used.Add(t.v2Index);
                used.Add(t.v3Index);
            }

            var remap = new Dictionary<int, int>(used.Count);
            var verts = new List<Vector3>(used.Count);
            var norms = new List<Vector3>(used.Count);

            foreach (int old in used)
            {
                int nu = remap.Count;
                remap[old] = nu;
                verts.Add(vertexPool[old]);
                norms.Add(Vector3.zero);
            }

            var idxs = new List<int>();
            // accumulate area-weighted face normals
            foreach (var kv in faces)
            {
                Triangle t = kv.Value;
                if (!t.active) continue;

                if (culling)
                {
                    Vector3 toCam = camLocal - t.Centroid();
                    if (Vector3.Dot(t.normal, toCam) <= 0f) continue;
                }

                int a = remap[t.v1Index];
                int b = remap[t.v2Index];
                int c = remap[t.v3Index];

                idxs.Add(a); idxs.Add(b); idxs.Add(c);

                Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]); // area-weighted
                norms[a] += n; norms[b] += n; norms[c] += n;
            }

            for (int i = 0; i < norms.Count; i++)
                norms[i] = MathExtentions.FastNorimalize(norms[i]);

            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetTriangles(idxs, 0);
            mesh.SetNormals(norms);
        }
    }
}
