using UnityEngine;

namespace Decel
{
    public class ScaledCamera : MonoBehaviour
    {
        // [SerializeField] private Camera farCamera;
        // [SerializeField] private float unscaledFarClipPlane = 1e10f;
        // [SerializeField] private float nearClipPlane = 1f;
        // private Camera scaledCamera;

        // private void Start()
        // {
        //     scaledCamera = GetComponent<Camera>();
        // }

        // private void Update()
        // {
        // var position = (((Vector3d)farCamera.transform.position + PhysicsManager.PositionFrame) * Constant.INVERSE_SCALE) - PhysicsManager.ScaledPositionFrame;
        // transform.SetPositionAndRotation((Vector3)position, farCamera.transform.rotation);

        // scaledCamera.nearClipPlane = farCamera.farClipPlane * nearClipPlane * Constant.INVERSE_SCALE;
        // scaledCamera.farClipPlane = unscaledFarClipPlane * Constant.INVERSE_SCALE;
        // }
    }
}
