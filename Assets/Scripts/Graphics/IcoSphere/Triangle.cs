using UnityEngine;

namespace Decel
{
    public class Triangle
    {
        public int index;
        public int depth;
        public int wantedDepth;
        public bool visible = true;
        public int seamed;
        public Vector3 seamVertex;
        public Triangle parent;
        // adjacency1 is always between v1 and v2;
        // adjacency2 is always between v2 and v3;
        // adjacency3 is always between v3 and v1.
        public Triangle a1;
        public Triangle a2;
        public Triangle a3;
        // descendant1 is always defined by its parent’s v1, a, and c.
        // descendant2 is always defined by a, its parent’s v2, and b.
        // descendant3 is always defined by c, b, and its parents v3.
        // descendant4 is always defined by b, c, and a.
        public Triangle d1;
        public Triangle d2;
        public Triangle d3;
        public Triangle d4;
        public Vector3 v1;
        public Vector3 v2;
        public Vector3 v3;
        public Vector3 center;

        public Triangle(int index, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            this.index = index;
            this.depth = depth;
            this.v1 = v1;
            this.v2 = v2;
            this.v3 = v3;
            center = (v1 + v2 + v3) * 0.33333333333333333333f;
        }

        public Triangle(int index, Triangle parent, int depth, Vector3 v1, Vector3 v2, Vector3 v3)
        {
            this.index = index;
            this.parent = parent;
            this.depth = depth;
            this.v1 = v1;
            this.v2 = v2;
            this.v3 = v3;
            center = (v1 + v2 + v3) * 0.33333333333333333333f;
        }
    }
}