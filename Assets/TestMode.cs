using UnityEngine;

namespace Decel
{
    public class TestMode : MonoBehaviour
    {
        public Body body;
        public bool on;
        public Vector3 force = new Vector3(0, 10, 0);
        public Vector3 currentForce;

        private void Start()
        {
            body = GetComponent<Body>();
            body.Collision(true);
        }

        private void Update()
        {
            if (on && Input.GetKey(KeyCode.Space))
            {
                currentForce = force;
            }
            else
            {
                currentForce = Vector3.zero;
            }
        }

        private void FixedUpdate()
        {
            body.AddForce(currentForce);
        }
    }
}
