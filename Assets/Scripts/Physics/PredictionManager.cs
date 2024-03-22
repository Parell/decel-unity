using UnityEngine;

namespace Decel
{
    public class PredictionManager : MonoBehaviour
    {
        public static PredictionManager Instance;
        public Body referenceFrameBody;

        private void Start()
        {
            Instance = this;
        }
        // bool interuptCalculations

        // public class async DoCalculation()
        // {
        //     await Task.Factory
        // }
    }
}