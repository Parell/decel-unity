using UnityEngine;

namespace Decel
{
    public class ScaledCamera : MonoBehaviour
    {
        [SerializeField] private Camera farCamera;
        [SerializeField] private float unscaledFarClipPlane = 1e10f;
        [SerializeField] private float nearClipPlane = 1f;
        private Camera scaledCamera;

        private void Start()
        {
            scaledCamera = GetComponent<Camera>();
        }

        private void LateUpdate()
        {
            transform.SetPositionAndRotation(farCamera.transform.position * Constant.INVERSE_SCALE, farCamera.transform.rotation);

            scaledCamera.nearClipPlane = farCamera.farClipPlane * nearClipPlane * Constant.INVERSE_SCALE;
            scaledCamera.farClipPlane = unscaledFarClipPlane * Constant.INVERSE_SCALE;
        }
    }
}
