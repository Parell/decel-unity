using UnityEngine;

[ExecuteAlways]
public class Body : MonoBehaviour
{
    public BodyData bodyData;
    public Transform scaledBody;
    public bool physicsMode;
    private new Rigidbody rigidbody;

    private void Start()
    {
        if (GetComponent<Rigidbody>() != null)
        {
            rigidbody = GetComponent<Rigidbody>();
        }
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            //if (scaledBody)
            //{
            //    bodyData.position = (Vector3d)scaledBody.position / Constants.SCALE;
            //    transform.position = scaledBody.position / Constants.SCALE;
            //    return;
            //}

            bodyData.position = (Vector3d)transform.position;
            if (scaledBody)
            {
                scaledBody.position = (Vector3)bodyData.position * Constants.SCALE;
            }

            return;
        }
#endif
        //if (rigidbody != null && PhysicsController.TimeScale == 1)
        //{
        //    physicsMode = true;
        //    rigidbody.mass = (float)bodyData.mass;
        //}
        //else
        //{
        //    physicsMode = false;
        //}

        if (physicsMode == true)
        {
            bodyData.velocity = (Vector3d)rigidbody.velocity;
            bodyData.position = (Vector3d)rigidbody.position;
            rigidbody.detectCollisions = true;
        }
        else
        {
            transform.position = (Vector3)(bodyData.position - OriginController.LocalOrigin);
            if (rigidbody)
            {
                rigidbody.velocity = (Vector3)bodyData.velocity;
                rigidbody.position = (Vector3)bodyData.position;
                rigidbody.detectCollisions = false;
            }
        }

        if (scaledBody)
        {
            scaledBody.transform.position = (Vector3)(bodyData.position * Constants.SCALE - OriginController.ScaledOrigin);
        }
    }

    private void FixedUpdate()
    {
        if (physicsMode == true)
        {
            for (int i = 0; i < PhysicsController.TimeScale; i++)
            {
                rigidbody.velocity += CalculateGravity(transform.position) * Time.deltaTime;
            }
        }
    }

    private Vector3 CalculateGravity(Vector3 fromPosition)
    {
        Vector3 acceleration = Vector3.zero;

        foreach (Body body in PhysicsController.Bodies)
        {
            if (this == body) continue;

            Vector3 r = body.transform.position - fromPosition;

            Vector3 direction = r.normalized;
            float squareDistance = r.sqrMagnitude;

            acceleration += Constants.G * (float)body.bodyData.mass * direction / squareDistance;
        }

        return acceleration;
    }

    public void AddForce(Vector3 force, float deltaTime)
    {
        if (physicsMode == true)
        {
            rigidbody.AddRelativeForce(force);
        }
        else
        {
            var direction = (Vector3d)transform.TransformVector(force.normalized);
            bodyData.velocity += direction * (force.magnitude / bodyData.mass * deltaTime);
        }
    }

    [ContextMenu("Create Scaled")]
    public void CreateScaledObject()
    {
        if (scaledBody) { DestroyImmediate(scaledBody.gameObject); }

        scaledBody = new GameObject(name).transform;

        scaledBody.parent = GameObject.Find("Scaled").transform;
        scaledBody.gameObject.layer = 6;
        scaledBody.localScale = Vector3.one * Constants.SCALE;
        scaledBody.localPosition = (Vector3)(bodyData.position * Constants.SCALE);
        scaledBody.localRotation = transform.localRotation;

        scaledBody.gameObject.AddComponent<LineRenderer>();
        scaledBody.gameObject.AddComponent<TrajectoryUI>();
    }
}
