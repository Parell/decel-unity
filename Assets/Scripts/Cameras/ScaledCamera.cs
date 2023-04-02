using UnityEngine;

public class ScaledCamera : MonoBehaviour
{
    [SerializeField] private Camera localCamera;
    [SerializeField] private float unscaledFarClipPlane = 1e14f;
    [SerializeField] private float nearClipOffset = 1f;
    private Camera thisCamera;

    private void Start()
    {
        thisCamera = GetComponent<Camera>();
    }

    private void Update()
    {
        transform.position = (Vector3)(OriginController.LocalPosition * Constants.INVERSE_SCALE - OriginController.ScaledOriginPosition);
        transform.rotation = localCamera.transform.rotation;

        thisCamera.nearClipPlane = localCamera.farClipPlane * nearClipOffset * Constants.INVERSE_SCALE;
        thisCamera.farClipPlane = unscaledFarClipPlane * Constants.INVERSE_SCALE;
    }
}
