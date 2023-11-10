using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class BodyData
    {
        public uint index;
        public double mass = 1d;
        public Vector3d position;
        public Vector3d velocity;
        public Vector3 acceleration;

        public BodyData() { }

        public BodyData(uint index, double mass, Vector3d position, Vector3d velocity, Vector3 acceleration)
        {
            this.index = index;
            this.mass = mass;
            this.position = position;
            this.velocity = velocity;
            this.acceleration = acceleration;
        }
    }
}