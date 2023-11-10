using UnityEngine;

namespace Decel
{
    public class Body : MonoBehaviour
    {
        public BodyData bodyData;
        public Rigidbody rb;

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
        }
    }
}