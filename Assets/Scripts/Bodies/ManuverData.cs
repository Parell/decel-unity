using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class ManuverData
    {
        public double startTime;
        public double endTime;
        public double duration;
        public Vector3d deltaV;

        public ManuverData(double startTime, double endTime, double duration, Vector3d deltaV)
        {
            this.startTime = startTime;
            this.endTime = endTime;
            this.duration = duration;
            this.deltaV = deltaV;
        }
    }
}
