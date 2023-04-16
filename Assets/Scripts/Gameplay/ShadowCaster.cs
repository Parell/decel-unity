using UnityEngine;

public class ShadowCaster : MonoBehaviour
{
    private Transform target;

    private void Start()
    {
        target = Camera.main?.transform;
    }

    private void LateUpdate()
    {
        if (target)
        {
            var direction = (Vector3)OriginController.LocalPosition - transform.position;

            transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}
