using UnityEngine;

[ExecuteAlways]
public class Body : MonoBehaviour
{
    public BodyData bodyData;
    public GameObject scaledObject;
    //[SerializeField] private bool interpolate = false;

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
        if (!Application.isPlaying)
        {
            if (scaledObject)
            {
                bodyData.position = (Vector3d)scaledObject.transform.position * Constants.SCALE;
            }

            transform.position = (Vector3)bodyData.position;

            return;
        }

        if (scaledObject)
        {
            scaledObject.transform.position = (Vector3)(bodyData.position * Constants.INVERSE_SCALE - OriginController.ScaledOriginPosition);
        }

        //if (interpolate)
        //{
        //    float alpha = (Time.time - Time.fixedTime) / Time.fixedDeltaTime;

        //    Vector3d lerpState = Vector3d.Lerp((Vector3d)transform.position, bodyData.position - OriginController.OriginPosition, alpha);

        //    transform.position = (Vector3)lerpState;

        //    return;
        //}
        transform.position = (Vector3)(bodyData.position - OriginController.OriginPosition);
    }

    public void AddForce(Vector3 force, float deltaTime)
    {
        bodyData.velocity += (Vector3d)(transform.TransformVector(force) * deltaTime);
    }
}
