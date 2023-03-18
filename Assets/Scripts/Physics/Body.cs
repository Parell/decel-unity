using UnityEngine;

[ExecuteAlways]
public class Body : MonoBehaviour
{
    public BodyData bodyData;
    public Vector3 localVelocity;
    public GameObject scaledObject;
    [SerializeField] private bool interpolate = false;

    [ContextMenu("Generate Scaled Object")]
    public void GenerateScaledObject()
    {
        if (scaledObject)
        {
            DestroyImmediate(scaledObject);
        }

        scaledObject = new GameObject(name);
        scaledObject.transform.parent = GameObject.Find("Scaled").transform;
        scaledObject.transform.localScale = Vector3.one * Constants.INVERSE_SCALE;
        scaledObject.transform.localPosition = (Vector3)(bodyData.position * Constants.INVERSE_SCALE);
        scaledObject.transform.localRotation = Quaternion.identity;
        scaledObject.AddComponent<LineRenderer>();
        scaledObject.layer = 6;
    }

    private void Update()
    {
        localVelocity = transform.InverseTransformDirection((Vector3)bodyData.velocity);

        if (!Application.isPlaying)
        {
            bodyData.position = (Vector3d)scaledObject.transform.position * Constants.SCALE;

            bodyData.position = (Vector3d)transform.position;

            return;
        }

        scaledObject.transform.position = (Vector3)(bodyData.position * Constants.INVERSE_SCALE);

        if (interpolate)
        {
            float alpha = (Time.time - Time.fixedTime) / Time.fixedDeltaTime;

            Vector3d lerpState = Vector3d.Lerp((Vector3d)transform.position, bodyData.position, alpha);

            transform.position = (Vector3)lerpState;

            return;
        }

        transform.position = (Vector3)bodyData.position;
    }

    public void AddForce(Vector3 force, float deltaTime)
    {
        bodyData.velocity += (Vector3d)(transform.TransformVector(force) * deltaTime);
    }
}
