using UnityEngine;

namespace Decel
{
    public class OriginManager : MonoBehaviour
    {
        public static OriginManager Instance { get; private set; }
        [SerializeField] private float threshold = 5000f;
        [SerializeField] private float velocityThreshold = 500f;

        private void Start()
        {
            Instance = this;
        }

        private void FixedUpdate()
        {
            var mainBody = PhysicsManager.MainBody;
            if (mainBody.transform.position.sqrMagnitude >= threshold * threshold)
            {

            }

            if (mainBody.transform.position.sqrMagnitude >= velocityThreshold * velocityThreshold)
            {

            }
        }
    }
}