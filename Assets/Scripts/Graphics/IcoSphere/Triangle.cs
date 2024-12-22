using UnityEngine;

namespace Decel
{
    // a1 is always between v1 and v2;
    // a2 is always between v2 and v3;
    // a3 is always between v3 and v1.
    // d1 is always defined by its parent’s v1, a, and c.
    // d2 is always defined by a, its parent’s v2, and b.
    // d3 is always defined by c, b, and its parents v3.
    // d4 is always defined by b, c, and a.
    public class Triangle
    {
        // Remove wantedDepth = depth++ when screenArea added
        public int index, depth, wantedDepth, seamed;
        public bool visible = true;
        public Vector3 seamVertex;
        public Triangle parent, a1, a2, a3, d1, d2, d3, d4;
        public Vector3 v1, v2, v3, m1, m2, m3, center, normal;
        public float height1, height2, height3, screenArea;
        public Bounds bounds;

        // Remove
        public Vector3 v1Adjusted, v2Adjusted, v3Adjusted;
        public Vector3 centerAdjusted;

        public Triangle(int index, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            this.index = index;
            this.depth = depth;
            Initialize(v1, v2, v3);
        }

        public Triangle(int index, Triangle parent, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            this.index = index;
            this.parent = parent;
            this.depth = depth;
            Initialize(v1, v2, v3);
        }

        private void Initialize(Vector3 v1, Vector3 v2, Vector3 v3)
        {
            this.v1 = v1;
            this.v2 = v2;
            this.v3 = v3;

            Vector3 min = Vector3.Min(v1, Vector3.Min(v2, v3));
            Vector3 max = Vector3.Max(v1, Vector3.Max(v2, v3));

            bounds = new Bounds((min + max) * 0.5f, max - min);
            center = (v1 + v2 + v3) * 0.3333333f;

            normal = Vector3.Cross(m1, m2);
        }
    }
}
