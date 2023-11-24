using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class BodyData
    {
        public int index;
        public double mass = 1d;
        public Vector3d position;
        public Vector3d velocity;
        public Vector3 acceleration;
        public Mascon[] mascons;

        public BodyData() { }

        public BodyData(int index, double mass, Vector3d position, Vector3d velocity, Vector3 acceleration)
        {
            this.index = index;
            this.mass = mass;
            this.position = position;
            this.velocity = velocity;
            this.acceleration = acceleration;
        }
    }

    [System.Serializable]
    public struct Mascon
    {
        public Vector3 position;
        public float density;
        public float radius;
        public float volume;

        public Mascon(Vector3 position, float density, float radius, float volume)
        {
            this.position = position;
            this.density = density;
            this.radius = radius;
            this.volume = volume;
        }
    }
}