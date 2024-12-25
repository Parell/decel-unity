using UnityEngine;

namespace Decel
{
    public class Billboard : MonoBehaviour
    {
        [SerializeField] private bool cameraUp = true;
        private Transform cameraTransfrom;

        private void Start()
        {
            cameraTransfrom = Camera.main.transform;
        }

        private void Update()
        {
            Vector3 forward = cameraTransfrom.position - transform.position;

            if (cameraUp)
            {
                transform.rotation = Quaternion.LookRotation(forward, cameraTransfrom.up);
                return;
            }
            transform.rotation = Quaternion.LookRotation(forward);
        }
    }
}
