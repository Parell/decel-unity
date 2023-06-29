using Buttons;
using UnityEngine;

[ExecuteAlways, RequireComponent(typeof(Rigidbody))]
public class Body : MonoBehaviour
{
    private enum EditModes { Transform, ScaledTransform, Data }
    [SerializeField] private EditModes editMode;
    public BodyData bodyData;
    public KeplerianData keplerianData;
    public Body bodyFrame;
    public bool lowPhysics;
    public bool celestialBody;
    public Transform scaledTransform;
    [HideInInspector] public Rigidbody _rigidbody;

    private void OnDrawGizmos()
    {
        if (bodyData.masconData == null) { return; }
        foreach (var masconData in bodyData.masconData)
        {
            Gizmos.color = Color.white;
            Gizmos.DrawSphere(masconData.position + transform.position, (float)masconData.radius);
        }
    }

    private void OnEnable()
    {
        if (Application.isPlaying == false && bodyData == null)
        {
            bodyData = new BodyData(0, 1, Vector3d.zero, Vector3d.zero, new MasconData[0]);
        }
        _rigidbody = GetComponent<Rigidbody>();
        CalculateMasconMass();
        if (scaledTransform == null)
        {
            CreateScaled();
        }
    }

    private void Update()
    {
        if (Application.isPlaying == false)
        {
            keplerianData.GetKeplerian(bodyData.position, bodyData.velocity, bodyFrame);

            if (editMode == EditModes.Transform)
            {
                bodyData.position = (Vector3d)transform.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
            else if (editMode == EditModes.ScaledTransform)
            {
                if (scaledTransform == null) { return; }
                bodyData.position = (Vector3d)scaledTransform.position / Constant.SCALE;
                transform.position = scaledTransform.position / Constant.SCALE;
            }
            else if (editMode == EditModes.Data)
            {
                transform.position = (Vector3)bodyData.position;
                if (scaledTransform == null) { return; }
                scaledTransform.position = transform.position * Constant.SCALE;
            }
        }
    }

    private void FixedUpdate()
    {
        if (lowPhysics == true)
        {
            _rigidbody.AddForce((Vector3)bodyData.acceleration, ForceMode.Acceleration);

            bodyData.velocity = (Vector3d)_rigidbody.velocity;
            bodyData.position = (Vector3d)_rigidbody.position;

        }
        else
        {
            _rigidbody.MovePosition((Vector3)bodyData.position);
        }

        if (scaledTransform != null)
        {
            var scaledPosition = (Vector3)(((Vector3d)_rigidbody.position + OriginManager.LocalOrigin) * Constant.SCALE - OriginManager.ScaledOrigin);
            scaledTransform.transform.SetPositionAndRotation(scaledPosition, transform.rotation);
        }
    }

    public void AddForce(Vector3 force, float deltaTime)
    {
        if (lowPhysics == true)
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

    [ContextMenu("Create Scaled")]
    public void CreateScaled()
    {
        if (scaledTransform != null)
        {
            DestroyImmediate(scaledTransform.gameObject);
        }

        scaledTransform = new GameObject(name).transform;
        scaledTransform.parent = GameObject.Find("Scaled").transform;
        scaledTransform.gameObject.layer = 3;
        scaledTransform.localScale = Vector3.one;
        scaledTransform.localPosition = (Vector3)(bodyData.position * Constant.SCALE);
        scaledTransform.localRotation = transform.localRotation;
        //scaledTransform.gameObject.AddComponent<LineRenderer>()/*.sharedMaterial = */;
    }

    public void LowPhysics(bool state)
    {
        if (celestialBody == true) 
        {
            lowPhysics = false;
            _rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _rigidbody.isKinematic = true;
            return; 
        }

        if (state == true)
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

    public void CalculateMasconMass()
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

    public void CalculateMass(float surfaceGravity, float radius)
    {
        bodyData.mass = surfaceGravity * (radius * radius) / Constant.G;
    }

    public Vector3d GetRelitiveVelocity(Body bodyFrame)
    {
        if (bodyFrame == null)
        {
            return bodyData.velocity;
        }
        else
        {
            return bodyData.velocity - bodyFrame.bodyData.velocity;
        }
    }
}
