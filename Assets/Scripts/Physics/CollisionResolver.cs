using UnityEngine;

namespace Decel
{
    public class CollisionResolver : MonoBehaviour
    {
        [SerializeField] private float frequency = 1;
        [SerializeField] private float damping = 1;
        // private double lastCollisionTime = double.NegativeInfinity;
        public Vector3 frameAcceleration { get; private set; }
        //public bool IsMainBodyColliding => (PhysicsManager.currentTime - lastCollisionTime) <= (PhysicsManager.deltaTime * 1.5f);
        private Body mainBody;

        private void Awake()
        {
            mainBody = GetComponent<Body>();
        }

        private void FixedUpdate()
        {
            if (mainBody == null || PhysicsManager.Instance == null || mainBody != PhysicsManager.mainBody || mainBody.rb == null)
            {
                frameAcceleration = Vector3.zero;
                return;
            }

            float kp = frequency * frequency;
            float kd = 2f * frequency * damping;
            float dt = PhysicsManager.deltaTime;
            Vector3 position = mainBody.rb.isKinematic ? (Vector3)mainBody.bodyData.position : mainBody.rb.position;
            Vector3 velocity = mainBody.rb.isKinematic ? (Vector3)mainBody.bodyData.velocity : mainBody.rb.velocity;
            float gain = 1f / (1f + kd * dt + kp * dt * dt);
            frameAcceleration = ((-position * kp) + (-velocity * kd)) * gain;
        }

        // private void OnCollisionEnter(Collision collision)
        // {
        //     lastCollisionTime = PhysicsManager.currentTime;
        // }

        // private void OnCollisionStay(Collision collision)
        // {
        //     lastCollisionTime = PhysicsManager.currentTime;
        // }
    }
}
