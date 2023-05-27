using UnityEngine;

public class StateManager : MonoBehaviour
{
    public static StateManager instance;
    [SerializeField] private GameObject localCamera;
    [SerializeField] private ScaledCamera scaledCamera;
    [SerializeField] private MapCamera mapCamera;
    [Space]
    [SerializeField] private Body target;
    [SerializeField] private bool lowPhysics;
    [SerializeField] private int minPhysicsTimeScale = 1;
    [SerializeField] private double minPhysicsRange = 10000;
    [SerializeField] private double raycastDistanceToNearestBody;
    private float lastNearClipPlane;
    private float lastFarClipPlane;

    private void Start()
    {
        instance = this;
        lastNearClipPlane = scaledCamera.GetComponent<Camera>().nearClipPlane;
        lastFarClipPlane = scaledCamera.GetComponent<Camera>().farClipPlane;
        TrajectoryVisibility(false);
    }

    private void Update()
    {
        var closestBody = GetClosestBody();
        raycastDistanceToNearestBody = GetRaycastDistance(closestBody);

        if (raycastDistanceToNearestBody <= minPhysicsRange)
        {
            PhysicsToLow();
        }
        else if (PhysicsManager.TimeScale <= minPhysicsTimeScale)
        {
            PhysicsToLow();
        }
        else
        {
            PhysicsToHigh();
        }
    }

    public void PhysicsToLow()
    {
        PhysicsManager.TimeScale = minPhysicsTimeScale;
        if (lowPhysics == false)
        {
            foreach (var body in PhysicsManager.Bodies)
            {
                body.PhysicsState(true);
            }
            lowPhysics = true;
        }
    }

    public void PhysicsToHigh()
    {
        if (lowPhysics == true)
        {
            foreach (var body in PhysicsManager.Bodies)
            {
                body.PhysicsState(false);
            }
            lowPhysics = false;
        }
    }

    public Body GetClosestBody()
    {
        Body bestTarget = null;
        double closestDistanceSqr = Mathf.Infinity;
        foreach (Body body in PhysicsManager.Bodies)
        {
            if (target == body) { continue; }
            Vector3d currentPosition = target.bodyData.position;
            Vector3d directionToTarget = body.bodyData.position - currentPosition;
            double sqrToTarget = directionToTarget.sqrMagnitude;
            if (sqrToTarget < closestDistanceSqr)
            {
                closestDistanceSqr = sqrToTarget;
                bestTarget = body;
            }
        }
        return bestTarget;
    }

    public double GetRaycastDistance(Body closestBody)
    {
        Vector3 currentPosition = (Vector3)target.bodyData.position;
        Ray ray = new Ray(currentPosition, (Vector3)closestBody.bodyData.position - currentPosition);
        RaycastHit hit;

        if (closestBody.GetComponentInChildren<Collider>().Raycast(ray, out hit, Mathf.Infinity))
        {
            return (double)hit.distance;
        }
        return Mathd.Infinity;
    }

    private void TrajectoryVisibility(bool state)
    {
        var lines = FindObjectsOfType<TrajectoryLine>();
        foreach (var line in lines)
        {
            line.visable = state;
        }
    }

    public void MapMode(bool state)
    {
        if (state)
        {
            TrajectoryVisibility(true);
            localCamera.SetActive(false);
            scaledCamera.enabled = false;
            mapCamera.enabled = true;
            scaledCamera.GetComponent<Camera>().nearClipPlane = 0.1f;
            scaledCamera.GetComponent<Camera>().farClipPlane = 10000;
        }
        else
        {
            TrajectoryVisibility(false);
            localCamera.SetActive(true);
            scaledCamera.enabled = true;
            mapCamera.enabled = false;
            scaledCamera.GetComponent<Camera>().nearClipPlane = lastNearClipPlane;
            scaledCamera.GetComponent<Camera>().farClipPlane = lastFarClipPlane;
        }
    }

    public static bool LowPhysics
    {
        get { return instance.lowPhysics; }
    }
}
