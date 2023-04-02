using UnityEngine;

public class OriginController : MonoBehaviour
{
    public static OriginController Instance;
    [SerializeField] private int positionThreshold = 5000;
    //[SerializeField] private int velocityThreshold = 5000;
    [SerializeField] private Transform localCamera;
    [SerializeField] private Transform scaledCamera;
    //[SerializeField] private Body targetBody;
    private Vector3d localPosition;
    private Vector3d scaledPosition;
    public Vector3d originPosition;
    public Vector3d scaledOriginPosition;
    //public Vector3d velocityOffset;

    private void Start()
    {
        Instance = this;
    }

    private void FixedUpdate()
    {
        localPosition = (Vector3d)localCamera.position + originPosition;

        if (localCamera.position.magnitude > positionThreshold)
        {
            originPosition += (Vector3d)localCamera.position;

            //localCamera.position -= localCamera.position;



            MoveTrailRenderers(localCamera.position);
        }

        scaledPosition = (Vector3d)scaledCamera.position + scaledOriginPosition;

        if (scaledCamera.position.magnitude > positionThreshold)
        {
            scaledOriginPosition += (Vector3d)scaledCamera.position;

            MoveLineRenderers(scaledCamera.position);
        }

        //if (targetBody.bodyData.velocity.magnitude > velocityThreshold)
        //{
        //    velocityOffset += targetBody.bodyData.velocity;

        //    //targetBody.bodyData.velocity -= targetBody.bodyData.velocity;
        //}
    }

    //https://gist.github.com/brihernandez/9ebbaf35070181fa1ee56f9e702cc7a5
    private void MoveTrailRenderers(Vector3 delta)
    {
        var trails = FindObjectsOfType<TrailRenderer>();
        foreach (var trail in trails)
        {
            Vector3[] positions = new Vector3[trail.positionCount];

            int positionCount = trail.GetPositions(positions);
            for (int i = 0; i < positionCount; ++i)
                positions[i] -= delta;

            trail.SetPositions(positions);
        }
    }

    //https://gist.github.com/brihernandez/9ebbaf35070181fa1ee56f9e702cc7a5
    private void MoveLineRenderers(Vector3 delta)
    {
        var lines = FindObjectsOfType<LineRenderer>();
        foreach (var line in lines)
        {
            Vector3[] positions = new Vector3[line.positionCount];

            int positionCount = line.GetPositions(positions);
            for (int i = 0; i < positionCount; ++i)
                positions[i] -= delta;

            line.SetPositions(positions);
        }
    }

    public static Vector3d LocalPosition
    {
        get { return Instance.localPosition; }
    }

    public static Vector3d ScaledPosition
    {
        get { return Instance.scaledPosition; }
    }

    public static Vector3d OriginPosition
    {
        get { return Instance.originPosition; }
    }

    public static Vector3d ScaledOriginPosition
    {
        get { return Instance.scaledOriginPosition; }
    }
}
