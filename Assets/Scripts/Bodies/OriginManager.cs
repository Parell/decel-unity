using UnityEngine;

[DefaultExecutionOrder(-200)]
public class OriginManager : MonoBehaviour
{
    public static OriginManager instance;
    [SerializeField] private Transform localCamera;
    [SerializeField] private Transform scaledCamera;
    [SerializeField] private int threshold = 10000;
    [SerializeField] private Vector3d localOrigin;
    [SerializeField] private Vector3d scaledOrigin;
    [SerializeField] private int velocityThreshold = 700;
    [SerializeField] private Vector3d velocity;

    private void Awake()
    {
        instance = this;
    }

    private void FixedUpdate()
    {
        UpdateOrigins();
        UpdateVelocity();
    }

    private void UpdateVelocity()
    {
        var mainBody = PhysicsManager.MainBody;

        if (mainBody.bodyData.velocity.magnitude > velocityThreshold)
        {
            foreach (var body in PhysicsManager.Bodies)
            {
                if (body.lowPhysics)
                {
                    if (body == PhysicsManager.MainBody) { continue; }
                    body._rigidbody.velocity -= mainBody._rigidbody.velocity;
                }
                else
                {
                    if (body == PhysicsManager.MainBody) { continue; }
                    body.bodyData.velocity -= mainBody.bodyData.velocity;
                }
            }

            if (mainBody.lowPhysics)
            {
                velocity += (Vector3d)mainBody._rigidbody.velocity;
                mainBody._rigidbody.velocity = Vector3.zero;
            }
            else
            {
                velocity += mainBody.bodyData.velocity;
                mainBody.bodyData.velocity = Vector3d.zero;
            }
        }
    }

    private void UpdateOrigins()
    {
        var localPosition = localCamera.position;
        if (localPosition.magnitude > threshold)
        {
            localOrigin += (Vector3d)localPosition;

            foreach (var body in PhysicsManager.Bodies)
            {
                body.bodyData.position -= (Vector3d)localPosition;
                body._rigidbody.MovePosition(body._rigidbody.position - localPosition);
            }
        }

        var scaledPosition = scaledCamera.position;
        if (scaledPosition.magnitude > threshold)
        {
            scaledOrigin += (Vector3d)scaledPosition;
        }
    }

    private void MoveLineRenderers(Vector3 referencePosition)
    {
        var lines = FindObjectsOfType<LineRenderer>();
        foreach (var line in lines)
        {
            Vector3[] positions = new Vector3[line.positionCount];

            int positionCount = line.GetPositions(positions);
            for (int i = 0; i < positionCount; ++i)
                positions[i] -= referencePosition;

            line.SetPositions(positions);
        }
    }

    public static Vector3d LocalOrigin
    {
        get { return instance.localOrigin; }
    }

    public static Vector3d ScaledOrigin
    {
        get { return instance.scaledOrigin; }
    }

    public static Vector3d Velocity
    {
        get { return instance.velocity; }
    }
}
