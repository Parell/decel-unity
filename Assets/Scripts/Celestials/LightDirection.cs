using UnityEngine;

namespace Decel
{
    public class LightDirection : MonoBehaviour
    {
        [SerializeField] private Transform localCamera;

        private void Update()
        {
            Vector3 targetPoint = new Vector3(localCamera.position.x, transform.position.y, localCamera.position.z) - transform.position;
            transform.rotation = Quaternion.LookRotation(targetPoint, Vector3.up);
        }
    }
}
