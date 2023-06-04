using UnityEngine;

public class AttitudeDirections : MonoBehaviour
{
    [SerializeField] private Transform progradeArrow;
    [SerializeField] private Transform retrogradeArrow;
    [SerializeField] private Transform VelocityPlane;
    [SerializeField] private int distance = 1;
    [SerializeField] private Transform target;
    private Body body;

    private void Start()
    {
        transform.parent = target;
        body = target.GetComponent<Body>();
    }

    private void Update()
    {
        transform.localPosition = Vector3.zero;
        var velocity = (Vector3)body.relitiveVelocity;
        var vesselDirection = body.transform.eulerAngles.normalized;
        var vesselPosition = body.transform.position;

        if (velocity.magnitude < 1f)
        {
            progradeArrow.gameObject.SetActive(false);
            retrogradeArrow.gameObject.SetActive(false);
            VelocityPlane.gameObject.SetActive(false);
        }
        else
        {
            progradeArrow.gameObject.SetActive(true);
            retrogradeArrow.gameObject.SetActive(true);
            VelocityPlane.gameObject.SetActive(true);
        }

        progradeArrow.position = vesselDirection + velocity.normalized * distance + vesselPosition;
        retrogradeArrow.position = vesselDirection - velocity.normalized * distance + vesselPosition;
        if (velocity != Vector3.zero)
        {
            progradeArrow.rotation = Quaternion.LookRotation(velocity);
            retrogradeArrow.rotation = Quaternion.LookRotation(velocity);
            VelocityPlane.rotation = Quaternion.LookRotation(velocity);
        }
    }
}
