using UnityEngine;

namespace Decel
{
    public class CollisionResolver : MonoBehaviour
    {
        private Body mainBody;
        [SerializeField] private float frequency = 1;
        [SerializeField] private float damping = 1;

        private void Awake()
        {
            mainBody = GetComponent<Body>();
        }

        private void FixedUpdate()
        {
            float kp = frequency * frequency;
            float kd = 2f * frequency * damping;
            float dt = Time.fixedDeltaTime;
            float g = 1 / (1 + kd * dt + kp * dt * dt);
            float ksg = kp * g;
            float kdg = (kd + kp * dt) * g;
            Vector3 Pt0 = mainBody.rb.worldCenterOfMass;
            Vector3 Vt0 = mainBody.rb.velocity;
            Vector3 F = (Vector3.zero - Pt0) * ksg + (Vector3.zero - Vt0) * kdg;
            mainBody.rb.AddForce(F);

            foreach (var body in PhysicsManager.bodies)
            {
                if (body == mainBody) { continue; }

                if (body.rb.isKinematic)
                {
                    body.bodyData.velocity += (Vector3d)(F / (float)mainBody.bodyData.mass) * Time.fixedDeltaTime;
                }
                else
                {
                    body.rb.AddForce(F / (float)mainBody.bodyData.mass, ForceMode.Acceleration);
                    body.bodyData.position = (Vector3d)body.rb.position;
                    body.bodyData.velocity = (Vector3d)body.rb.velocity;
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            ResolveCollision(collision.impulse);
        }

        private void OnCollisionStay(Collision collision)
        {
            ResolveCollision(collision.impulse);
        }

        private void ResolveCollision(Vector3 impulse)
        {
            if (mainBody != PhysicsManager.mainBody || mainBody.rb.isKinematic) { return; }

            var acceleration = impulse / ((float)mainBody.bodyData.mass * Time.fixedDeltaTime);

            foreach (var body in PhysicsManager.bodies)
            {
                if (body.rb.isKinematic)
                {
                    body.bodyData.velocity += (Vector3d)acceleration * Time.fixedDeltaTime;
                }
                else
                {
                    body.rb.AddForce(acceleration, ForceMode.Acceleration);
                    body.bodyData.position = (Vector3d)body.rb.position;
                    body.bodyData.velocity = (Vector3d)body.rb.velocity;
                }
            }
        }
    }
}
