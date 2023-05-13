using UnityEngine;

[ExecuteAlways]
public class Body : MonoBehaviour
{
    public BodyData bodyData;
    public Transform scaledTransform;
    private enum EditModes { Transform, ScaledTransform, Data }
    [SerializeField] private EditModes editMode;
    public Rigidbody _rigidbody;
    public bool lowPhysics;
    public bool isCelestial;

    private void Start()
    {
        if (TryGetComponent(out Rigidbody rigidbody))
        {
            this._rigidbody = rigidbody;
        }

        isCelestial = false;
        if (GetComponent<Celestial>() || GetComponent<SimpleCelestial>())
        {
            isCelestial = true;
            _rigidbody.isKinematic = true;
        }

        if (bodyData.masconData.Length > 0)
        {
            bodyData.mass = 0;
            for (int i = 0; i < bodyData.masconData.Length; i++)
            {
                bodyData.masconData[i].volume = 4d / 3d * Mathd.PI * Mathd.Pow(bodyData.masconData[i].radius, 3);
                bodyData.mass += bodyData.masconData[i].density * bodyData.masconData[i].volume;
            }
        }

        if (lowPhysics)
        {
            _rigidbody.velocity = (Vector3)bodyData.velocity;
        }

        PhysicsSwap(lowPhysics);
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
        UpdatePosition();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            PhysicsSwap(!lowPhysics);
        }
    }

    private void FixedUpdate()
    {
        if (lowPhysics)
        {
            _rigidbody.AddForce((Vector3)bodyData.acceleration, ForceMode.Acceleration);
        }
    }

    private void UpdatePosition()
    {
        Vector3d localPosition = Vector3d.zero;
        if (!lowPhysics)
        {
            if (OriginManager.instance.target == this)
            {
                localPosition = bodyData.position;
            }
            else
            {
                localPosition = bodyData.position;
            }
            _rigidbody.MovePosition((Vector3)localPosition);
        }
        else
        {
            bodyData.velocity = (Vector3d)_rigidbody.velocity;
            bodyData.position = (Vector3d)_rigidbody.position;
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

    public void CreateScaled()
    {
        if (scaledTransform) { DestroyImmediate(scaledTransform.gameObject); }
        scaledTransform = new GameObject(name).transform;
        scaledTransform.parent = GameObject.Find("Scaled").transform;
        scaledTransform.gameObject.layer = 3;
        scaledTransform.localScale = Vector3.one * Constant.SCALE;
        scaledTransform.localPosition = (Vector3)(bodyData.position * Constant.SCALE);
        scaledTransform.localRotation = transform.localRotation;
        scaledTransform.gameObject.AddComponent<LineRenderer>();
        //scaledTransform.gameObject.AddComponent<TrajectoryUI>();
    }

    [ContextMenu("Switch Physics")]
    public void PhysicsSwap(bool state)
    {
        if (!_rigidbody || isCelestial) { return; }
        if (state)
        {
            lowPhysics = true;

            _rigidbody.velocity = (Vector3)bodyData.velocity;
            _rigidbody.position = (Vector3)bodyData.position;
            _rigidbody.isKinematic = false;
        }
        else
        {
            lowPhysics = false;

            bodyData.velocity = (Vector3d)_rigidbody.velocity;
            bodyData.position = (Vector3d)_rigidbody.position;
            _rigidbody.isKinematic = true;
        }
    }
}
