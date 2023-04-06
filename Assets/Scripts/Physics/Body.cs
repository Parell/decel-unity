using UnityEngine;

[ExecuteAlways]
public class Body : MonoBehaviour
{
    public BodyData bodyData;
    [HideInInspector] public Transform scaledObject;

    private void OnEnable()
    {
        bodyData = new BodyData();
        if (bodyData.mass == 0) { bodyData.mass = 1; }

        CreateScaledObject();
    }

    private void OnDestroy()
    {
        DestroyScaledObject();
    }

    private void OnDisable()
    {
        DestroyScaledObject();
    }

    public void CreateScaledObject()
    {
        DestroyScaledObject();

        scaledObject = new GameObject(name).transform;

        scaledObject.parent = GameObject.Find("Scaled").transform;
        scaledObject.gameObject.layer = 6;
        scaledObject.localScale = Vector3.one / Constants.SCALE;
        scaledObject.localPosition = (Vector3)(bodyData.position / Constants.SCALE);
        scaledObject.localRotation = transform.localRotation;

        scaledObject.gameObject.AddComponent<LineRenderer>();
    }

    public void DestroyScaledObject()
    {
        if (scaledObject) { DestroyImmediate(scaledObject.gameObject); }
        scaledObject = null;
    }

    private void Update()
    {
        if (!Application.isPlaying)
        {
            if (scaledObject)
            {
                bodyData.position = (Vector3d)scaledObject.transform.position * Constants.SCALE;
            }

            transform.position = (Vector3)bodyData.position;
            return;
        }

        transform.position = (Vector3)(bodyData.position - OriginController.Instance.localOriginPosition);
        scaledObject.transform.position = (Vector3)(bodyData.position * Constants.INVERSE_SCALE - OriginController.Instance.scaledOriginPosition);
    }

    public void AddForce(Vector3 force, float deltaTime)
    {
        var direction = (Vector3d)transform.TransformVector(force.normalized);

        bodyData.velocity += direction * (force.magnitude / bodyData.mass * deltaTime);
    }
}
