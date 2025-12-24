using UnityEngine;

namespace Decel
{
    public class CollisionResolver : MonoBehaviour
    {
        private Body mainBody;

        private void Awake()
        {
            mainBody = GetComponent<Body>();
        }

        private void OnCollisionEnter(Collision collision)
        {
            ResolveCollision(collision.impulse);
        }

        private void OnCollisionStay(Collision collision)
        {
            ResolveCollision(collision.impulse, true, true);
        }

        private void OnCollisionExit(Collision collision)
        {
            ResolveCollision(collision.impulse, true, true);
        }

        private void ResolveCollision(Vector3 impulse, bool velocityShift = false, bool positionShift = false)
        {
            if (this != PhysicsManager.mainBody || mainBody.rb.isKinematic) { return; }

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
                }
            }

            if (velocityShift)
            {
                if (PhysicsManager.mainBody.bodyData.velocity.sqrMagnitude > 100)
                {
                    PhysicsManager.Instance.ResetVelocity();
                }
            }

            if (positionShift)
            {
                if (PhysicsManager.mainBody.bodyData.position.sqrMagnitude > 1000000)
                {
                    PhysicsManager.Instance.ResetPosition();
                }
            }
        }
    }
}
