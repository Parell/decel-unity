using UnityEngine;

namespace Decel
{
    public class LightDirection : MonoBehaviour
    {
        [SerializeField] private Transform localCamera;

        private void Update()
        {
            Vector3 targetPoint = localCamera.position - transform.position;
            transform.rotation = Quaternion.LookRotation(targetPoint, Vector3.up);
        }
    }
}
