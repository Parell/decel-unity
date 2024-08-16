using UnityEngine;

namespace Decel
{
    public class Billboard : MonoBehaviour
    {
        private Transform cameraTransfrom;

        private void Start()
        {
            cameraTransfrom = Camera.main.transform;
        }

        private void Update()
        {
            transform.rotation = Quaternion.LookRotation(cameraTransfrom.position);
        }
    }
}
