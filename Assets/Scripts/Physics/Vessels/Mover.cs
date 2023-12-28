using UnityEngine;

namespace Decel
{
    public class Mover : MonoBehaviour
    {
        [SerializeField] private Vector3 vector;
        private Body body;

        private void Start()
        {
            body = GetComponent<Body>();
        }

        private void FixedUpdate()
        {
            body.AddForce(vector, PhysicsManager.DeltaTime);
        }
    }
}
