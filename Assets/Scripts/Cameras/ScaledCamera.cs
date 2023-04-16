using UnityEngine;

public class ScaledCamera : MonoBehaviour
{
    [SerializeField] private Camera farCamera;
    [SerializeField] private float unscaledFarClipPlane = 1e10f;
    [SerializeField] private float nearClipPlane = 1f;
    private Camera thisCamera;

    private void Start()
    {
        thisCamera = GetComponent<Camera>();
    }

    private void FixedUpdate()
    {
        transform.position = (Vector3)(OriginController.LocalPosition * Constants.SCALE - OriginController.ScaledOrigin);
        transform.rotation = farCamera.transform.rotation;

        thisCamera.nearClipPlane = farCamera.farClipPlane * nearClipPlane * Constants.SCALE;
        thisCamera.farClipPlane = unscaledFarClipPlane * Constants.SCALE;
    }
}
