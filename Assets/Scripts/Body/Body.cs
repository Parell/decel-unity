using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(Rigidbody))]
public class Body : MonoBehaviour
{
    public BodyData bodyData;
    public bool lowPhysics;
    public bool isCelestial;
    public Body targetBody;
    public Vector3d relitiveVelocity;
    public Transform scaledTransform;
    public Rigidbody _rigidbody;
    private enum EditModes { Transform, ScaledTransform, Data }
    [SerializeField] private EditModes editMode;

    private void OnDrawGizmos()
    {
        if (bodyData.masconData != null)
        {
            foreach (var bodyData in bodyData.masconData)
            {
                Gizmos.color = Color.white;
                Gizmos.DrawSphere(bodyData.position + transform.position, (float)bodyData.radius);
            }
        }
    }

    private void OnEnable()
    {
        if (bodyData == null)
        {
            bodyData = new BodyData(0, 1, Vector3d.zero, Vector3d.zero, 0, new MasconData[0] );
        }

        _rigidbody = GetComponent<Rigidbody>();

        CheckIfCelestial();
        GetMasconsTotalMass();

        if (!Application.isPlaying) { return; }
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            if (editMode == EditModes.Transform)
            {
                bodyData.position = (Vector3d)transform.position;
                if (!scaledTransform) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
            else if (editMode == EditModes.ScaledTransform && scaledTransform)
            {
                bodyData.position = (Vector3d)scaledTransform.position * Constant.SCALE;
                transform.position = scaledTransform.position / Constant.SCALE;
            }
            else if (editMode == EditModes.Data)
            {
                transform.position = (Vector3)bodyData.position;
                if (!scaledTransform) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
            return;
        }
#endif
        if (targetBody)
        {
            relitiveVelocity = bodyData.velocity - targetBody.bodyData.velocity;
        }
        else
        {
            relitiveVelocity = bodyData.velocity;
        }

        if (!scaledTransform) { return; }
        scaledTransform.position = (Vector3)(bodyData.position + OriginManager.LocalOrigin) * Constant.SCALE - (Vector3)OriginManager.ScaledOrigin;
    }

    private void FixedUpdate()
    {
        UpdatePosition();

        if (!lowPhysics) { return; }
        _rigidbody.AddForce((Vector3)bodyData.acceleration, ForceMode.Acceleration);
    }

    private void UpdatePosition()
    {
        Vector3d localPosition;
        if (lowPhysics)
        {
            bodyData.velocity = (Vector3d)_rigidbody.velocity;
            bodyData.position = (Vector3d)_rigidbody.position;
        }
        else
        {
            if (OriginManager.instance.target == this)
            {
                localPosition = bodyData.position + Vector3d.zero;
            }
            else
            {
                localPosition = bodyData.position;
            }
            _rigidbody.MovePosition((Vector3)localPosition);
        }
    }

    public void AddForce(Vector3 force, float deltaTime)
    {
        if (lowPhysics)
        {
            var direction = transform.TransformVector(force).normalized;
            _rigidbody.velocity += direction * (force.magnitude / (float)bodyData.mass * deltaTime);
        }
        else
        {
            var direction = (Vector3d)transform.TransformVector(force).normalized;
            bodyData.velocity += direction * (force.magnitude / bodyData.mass * deltaTime);
        }
    }

    [ContextMenu("Create Scaled Object")]
    public void CreateScaledObject()
    {
        if (scaledTransform) { DestroyImmediate(scaledTransform.gameObject); }
        scaledTransform = new GameObject(name).transform;
        scaledTransform.parent = GameObject.Find("Scaled").transform;
        scaledTransform.gameObject.layer = 3;
        scaledTransform.localScale = Vector3.one * Constant.SCALE;
        scaledTransform.localPosition = (Vector3)(bodyData.position * Constant.SCALE);
        scaledTransform.localRotation = transform.localRotation;
        scaledTransform.gameObject.AddComponent<LineRenderer>();
        scaledTransform.gameObject.AddComponent<TrajectoryLine>();
    }

    public void PhysicsState(bool state)
    {
        if (isCelestial) { return; }
        else if (state)
        {
            lowPhysics = true;
            _rigidbody.mass = (float)bodyData.mass;
            _rigidbody.velocity = (Vector3)bodyData.velocity;
            _rigidbody.position = (Vector3)bodyData.position;
            _rigidbody.isKinematic = false;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        else
        {
            lowPhysics = false;
            bodyData.mass = _rigidbody.mass;
            bodyData.velocity = (Vector3d)_rigidbody.velocity;
            bodyData.position = (Vector3d)_rigidbody.position;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _rigidbody.isKinematic = true;
        }
    }

    public void CheckIfCelestial()
    {
        if (GetComponent<Celestial>() || GetComponent<SimpleCelestial>())
        {
            isCelestial = true;
        }
        else
        {
            isCelestial = false;
        }
    }

    public void GetMasconsTotalMass()
    {
        if (bodyData.masconData.Length > 0)
        {
            bodyData.mass = 0;
            for (int i = 0; i < bodyData.masconData.Length; i++)
            {
                bodyData.masconData[i].volume = 4d / 3d * Mathd.PI * Mathd.Pow(bodyData.masconData[i].radius, 3);
                bodyData.mass += bodyData.masconData[i].density * bodyData.masconData[i].volume;
            }
        }
    }
}
