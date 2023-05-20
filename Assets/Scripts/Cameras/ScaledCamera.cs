using UnityEngine;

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

    private void Update()
    {
        transform.position = ((farCamera.transform.position + (Vector3)OriginManager.LocalOrigin) * Constant.SCALE - (Vector3)OriginManager.ScaledOrigin);
        transform.rotation = farCamera.transform.rotation;

        scaledCamera.nearClipPlane = farCamera.farClipPlane * nearClipPlane * Constant.SCALE;
        scaledCamera.farClipPlane = unscaledFarClipPlane * Constant.SCALE;
    }
}
