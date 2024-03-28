using UnityEngine;

namespace Decel
{
    public class BodyCollisions : MonoBehaviour
    {
        private Body body;

        private void Start()
        {
            body = GetComponent<Body>();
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
            if (body != PhysicsManager.mainBody) { return; }

            body.bodyData.collisionAcceleration = -impulse / ((float)body.bodyData.mass * Time.fixedDeltaTime); ;

            var bodies = PhysicsManager.bodies; // put in physics manager?
            for (int i = 0; i < bodies.Count; i++)
            {
                var acceleration = -impulse / ((float)bodies[i].bodyData.mass * Time.fixedDeltaTime);
                bodies[i].bodyData.collisionAcceleration = acceleration;

                // can use exsisting function
                if (bodies[i].rigidbody.isKinematic)
                {
                    bodies[i].bodyData.velocity += (Vector3d)body.bodyData.collisionAcceleration * Time.fixedDeltaTime;
                }
                else
                {
                    bodies[i].rigidbody.AddForce(body.bodyData.collisionAcceleration, ForceMode.Acceleration);
                }
            }

            if (velocityShift)
            {
                PhysicsManager.Instance.ResetVelocity();
            }

            if (positionShift)
            {
                PhysicsManager.Instance.ResetPosition();
            }
        }
    }
}
