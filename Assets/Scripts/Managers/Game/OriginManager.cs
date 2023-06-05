using UnityEngine;

public class OriginManager : MonoBehaviour
{
    public static OriginManager instance;
    [SerializeField] private int threshold = 10000;
    public Body target;
    public Vector3d localOrigin;
    public Vector3d scaledOrigin;
    public Vector3d velocityFrame;

    private void Awake()
    {
        instance = this;
    }

    private void FixedUpdate()
    {
        if (!target) { return; }
        Vector3 referencePosition = target._rigidbody.position;
        if (referencePosition.magnitude > threshold)
        {
            localOrigin += (Vector3d)referencePosition;
            MoveLineRenderers(referencePosition);
            foreach (var body in PhysicsManager.Bodies)
            {
                body.bodyData.position -= (Vector3d)referencePosition;
                body._rigidbody.MovePosition(body._rigidbody.position - referencePosition);
            }
        }

        if (!target.scaledTransform) { return; }
        referencePosition = target.scaledTransform.position;
        if (referencePosition.magnitude > threshold)
        {
            scaledOrigin += (Vector3d)referencePosition;
        }

        foreach (var body in PhysicsManager.Bodies)
        {
            if (body == target) { continue; }
            body.bodyData.position -= velocityFrame * PhysicsManager.DeltaTime;
        }

        if (StateManager.LowPhysics)
        {
            velocityFrame += (Vector3d)target._rigidbody.velocity;
            target._rigidbody.velocity -= target._rigidbody.velocity;
        }
        else
        {
            velocityFrame += target.bodyData.velocity;
            target.bodyData.velocity -= target.bodyData.velocity;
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
}
