using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class BodyData
    {
        public int index;
        public double mass;
        public Vector3d position;
        public Vector3d velocity;
        public Vector3d acceleration;
        public MasconData[] masconData;
        public ManuverData[] manuverData;

        public BodyData()
        {
        }

        public BodyData(int index, double mass, Vector3d position, Vector3d velocity, MasconData[] masconData)
        {
            this.index = index;
            this.mass = mass;
            this.position = position;
            this.velocity = velocity;
            this.masconData = masconData;
        }
    }
}
