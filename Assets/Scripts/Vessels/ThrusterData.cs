using UnityEngine;

namespace Decel
{
    [System.Serializable]
    public class ThrusterData
    {
        public float thrusterIsp;
        public float thrusterMassFlowRate;
        public float thrusterForce;
        [Space]
        public float mainThrusterIsp;
        public float mainThrusterMassFlowRate;
        public float mainThrusterForce;

        public void Calculate()
        {
            thrusterForce = thrusterMassFlowRate * thrusterIsp * Constant.G0;
            mainThrusterForce = mainThrusterMassFlowRate * mainThrusterIsp * Constant.G0;
        }
    }
}
