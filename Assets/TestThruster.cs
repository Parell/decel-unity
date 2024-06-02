using UnityEngine;

namespace Decel
{
    public class TestThruster : MonoBehaviour
    {
        private new Rigidbody rigidbody;
        public Vector3 maxForce;
        public Vector3 maxTorque;
        public Vector3 localPosition;
        public Vector3 torqueEffectiveness;
        public float forceEffectiveness;
        public GameObject thrust;

        private void Start()
        {
            rigidbody = GetComponentInParent<Rigidbody>();
        }

        public void SetOn()
        {
            thrust.SetActive(true);
            //rigidbody.AddForceAtPosition(rigidbody.transform.TransformVector(maxForce), transform.position);
            //rigidbody.AddTorque(maxTorque);
        }

        public void SetOff()
        {
            thrust.SetActive(false);
        }
    }
}
