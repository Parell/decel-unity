using UnityEngine;

//https://gist.github.com/brihernandez/9ebbaf35070181fa1ee56f9e702cc7a5
public class OriginController : MonoBehaviour
{
    public static OriginController Instance;

    [SerializeField] private int positionThreshold = 5000;
    [SerializeField] private Transform local;
    [SerializeField] private Transform scaled;
    [SerializeField] private Vector3d localPosition;
    [SerializeField] private Vector3d scaledPosition;
    [SerializeField] private Vector3d localOrigin;
    [SerializeField] private Vector3d scaledOrigin;

    private void Start()
    {
        Instance = this;
    }

    private void FixedUpdate()
    {
        localPosition = (Vector3d)local.position + localOrigin;
        scaledPosition = (Vector3d)scaled.position + scaledOrigin;

        if (local.position.magnitude > positionThreshold)
        {
            localOrigin += (Vector3d)local.position;
            MoveTrailRenderers(local.position);
        }

        if (scaled.position.magnitude > positionThreshold)
        {
            scaledOrigin += (Vector3d)scaled.position;
            MoveLineRenderers(scaled.position);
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

    public static Vector3d LocalPosition
    {
        get { return Instance.localPosition; }
    }

    public static Vector3d ScaledPosition
    {
        get { return Instance.scaledPosition; }
    }

    public static Vector3d LocalOrigin
    {
        get { return Instance.localOrigin; }
    }

    public static Vector3d ScaledOrigin
    {
        get { return Instance.scaledOrigin; }
    }
}
