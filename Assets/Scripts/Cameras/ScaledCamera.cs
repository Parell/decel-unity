using UnityEngine;

public class ScaledCamera : MonoBehaviour
{
    [SerializeField] private Camera farCamera;
    [SerializeField] private float unscaledFarClipPlane = 1e10f;
    [SerializeField] private float nearClipOffset = 1f;
    private Camera thisCamera;

    private void Start()
    {
        thisCamera = GetComponent<Camera>();
    }

    private void LateUpdate()
    {
        thisCamera.nearClipPlane = farCamera.farClipPlane * nearClipOffset * Constants.INVERSE_SCALE;
        thisCamera.farClipPlane = unscaledFarClipPlane * Constants.INVERSE_SCALE;

        if (!OriginController.Instance) { return; }

        transform.position = (Vector3)(OriginController.Instance.localPosition * Constants.INVERSE_SCALE - OriginController.Instance.scaledOriginPosition);
        transform.rotation = farCamera.transform.rotation;
    }
}
