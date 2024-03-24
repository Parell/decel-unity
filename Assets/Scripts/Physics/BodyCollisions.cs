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

            for (int i = 0; i < PhysicsManager.bodies.Count; i++)
            {
                PhysicsManager.bodies[i].bodyData.collisionVelocityChange = -(Vector3d)impulse / PhysicsManager.bodyData[i].mass;

                if (PhysicsManager.bodies[i].rigidbody.isKinematic)
                {
                    PhysicsManager.bodyData[i].velocity += body.bodyData.collisionVelocityChange;
                }
                else
                {
                    PhysicsManager.bodies[i].rigidbody.AddForce((Vector3)body.bodyData.collisionVelocityChange, ForceMode.VelocityChange);
                }
            }

            if (velocityShift)
            {
                PhysicsManager.Instance.FloatingVelocity();
            }

            if (positionShift)
            {
                PhysicsManager.Instance.FloatingPosition();
            }
        }
    }
}
