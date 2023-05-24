using UnityEngine;

public class StateManager : MonoBehaviour
{
    public static StateManager instance;
    [SerializeField] private Body target;
    [SerializeField] private bool lowPhysics;
    [SerializeField] private int minPhysicsTimeScale = 1;
    [SerializeField] private double minPhysicsRange = 10000;
    [SerializeField] private double raycastDistanceToNearestBody;

    private void Start()
    {
        instance = this;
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

    public static bool LowPhysics
    {
        get { return instance.lowPhysics; }
    }
}
