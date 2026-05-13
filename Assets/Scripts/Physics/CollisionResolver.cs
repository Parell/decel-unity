using UnityEngine;

namespace Decel
{
    public class CollisionResolver : MonoBehaviour
    {
        [SerializeField] private float frequency = 1;
        [SerializeField] private float damping = 1;
        private double lastCollisionTime = double.NegativeInfinity;
        public bool IsMainBodyColliding => (PhysicsManager.currentTime - lastCollisionTime) <= (PhysicsManager.deltaTime * 1.5f);
        private Body mainBody;

        private void Awake()
        {
            mainBody = GetComponent<Body>();
        }

        private void FixedUpdate()
        {
            if (mainBody == null || PhysicsManager.Instance == null || mainBody != PhysicsManager.mainBody || mainBody.rb == null)
            {
                return;
            }

            float kp = frequency * frequency;
            float kd = 2f * frequency * damping;
            float dt = PhysicsManager.deltaTime;
            float g = 1 / (1 + kd * dt + kp * dt * dt);
            float ksg = kp * g;
            float kdg = (kd + kp * dt) * g;
            float mainMass = Mathf.Max(mainBody.rb.mass, 1e-6f);
            Vector3 Pt0 = mainBody.rb.isKinematic ? (Vector3)mainBody.bodyData.position : mainBody.rb.worldCenterOfMass;
            Vector3 Vt0 = mainBody.rb.isKinematic ? (Vector3)mainBody.bodyData.velocity : mainBody.rb.velocity;
            Vector3 F = ((Vector3.zero - Pt0) * ksg + (Vector3.zero - Vt0) * kdg) / mainMass;

            foreach (var body in PhysicsManager.bodies)
            {
                if (body == null || body.rb == null)
                {
                    continue;
                }

                if (body.rb.isKinematic)
                {
                    body.bodyData.velocity += (Vector3d)F * dt;
                }
                else
                {
                    body.rb.AddForce(F, ForceMode.Acceleration);
                    body.bodyData.position = (Vector3d)body.rb.position;
                    body.bodyData.velocity = (Vector3d)body.rb.velocity;
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            lastCollisionTime = PhysicsManager.currentTime;
        }

        private void OnCollisionStay(Collision collision)
        {
            lastCollisionTime = PhysicsManager.currentTime;
        }
    }
}
