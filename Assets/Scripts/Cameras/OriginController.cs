using UnityEngine;

//https://gist.github.com/brihernandez/9ebbaf35070181fa1ee56f9e702cc7a5
public class OriginController : MonoBehaviour
{
    public static OriginController Instance;
    [SerializeField] private int positionThreshold;
    [SerializeField] private Transform localCamera;
    [SerializeField] private Transform scaledCamera;
    [HideInInspector] public Vector3d localPosition;
    [HideInInspector] public Vector3d scaledPosition;
    [HideInInspector] public Vector3d localOriginPosition;
    [HideInInspector] public Vector3d scaledOriginPosition;

    private void Start()
    {
        Instance = this;
    }

    private void FixedUpdate()
    {
        localPosition = (Vector3d)localCamera.position + localOriginPosition;
        scaledPosition = (Vector3d)scaledCamera.position + scaledOriginPosition;

        if (localCamera.position.magnitude > positionThreshold)
        {
            localOriginPosition += (Vector3d)localCamera.position;
            MoveTrailRenderers(localCamera.position);
        }

        if (scaledCamera.position.magnitude > positionThreshold)
        {
            scaledOriginPosition += (Vector3d)scaledCamera.position;
            MoveLineRenderers(scaledCamera.position);
        }
    }

    private void MoveTrailRenderers(Vector3 delta)
    {
        var trails = FindObjectsOfType<TrailRenderer>();
        foreach (var trail in trails)
        {
            Vector3[] positions = new Vector3[trail.positionCount];

            int positionCount = trail.GetPositions(positions);
            for (int i = 0; i < positionCount; ++i)
            {
                positions[i] -= delta;
            }

            trail.SetPositions(positions);
        }
    }

    private void MoveLineRenderers(Vector3 delta)
    {
        var lines = FindObjectsOfType<LineRenderer>();
        foreach (var line in lines)
        {
            Vector3[] positions = new Vector3[line.positionCount];

            int positionCount = line.GetPositions(positions);
            for (int i = 0; i < positionCount; ++i)
            {
                positions[i] -= delta;
            }

            line.SetPositions(positions);
        }
    }
}
