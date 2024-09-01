using UnityEngine;

namespace Decel
{
    public class TopDownCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset;

        private void Update()
        {
            Vector3 newPosition = target.position + offset;

            transform.SetPositionAndRotation(newPosition, new Quaternion(0.707106829f, 0, 0, 0.707106829f));
        }
    }
}
