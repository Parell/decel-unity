using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class BodyData
    {
        [HideInInspector] public int index;
        public double mass = 1;
        public Vector3d position;
        public Vector3d velocity;
        public Vector3d acceleration;
        public Vector3 angularVelocity;
        public bool landed;
        public bool landedLock; // simplify into one array landing data?
        public Vector3d coordinates;
        public Body landedBody;

        public BodyData() { }

        public BodyData(int index, double mass, Vector3d position, Vector3d velocity, Vector3 angularVelocity)
        {
            this.index = index;
            this.mass = mass;
            this.position = position;
            this.velocity = velocity;
            this.angularVelocity = angularVelocity;
        }
    }
}
