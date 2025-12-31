using UnityEngine;

namespace Decel
{
    [DefaultExecutionOrder(-10)]
    public class EarlyPhysicsUpdate : MonoBehaviour
    {
        private void FixedUpdate()
        {
            foreach (var body in PhysicsManager.bodies)
            {
                body.bodyData.acceleration = Vector3d.zero;
            }
        }
    }
}
