using UnityEngine;

public class OriginManager : MonoBehaviour
{
    public static OriginManager instance;
    [SerializeField] private int threshold = 10000;
    public Body target;
    [SerializeField] private Vector3d localOrigin;

    private void Awake()
    {
        instance = this;
    }

    private void Update()
    {
        if (target == null)
        {
            return;
        }
        Vector3 referencePosition = target._rigidbody.position;
        if (referencePosition.magnitude > threshold)
        {
            localOrigin += (Vector3d)referencePosition;
            foreach (var body in PhysicsManager.Bodies)
            {
                body.bodyData.position -= (Vector3d)referencePosition;
                body._rigidbody.position -= referencePosition;
            }
        }
    }

    public static Vector3d LocalOrigin
    {
        get { return instance.localOrigin; }
    }
}
