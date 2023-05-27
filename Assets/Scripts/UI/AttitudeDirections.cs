using System.Drawing;
using UnityEngine;

public class AttitudeDirections : MonoBehaviour
{
    [SerializeField] private Transform progradeObject;
    [SerializeField] private Transform retrogradeObject;
    [SerializeField] private int distance = 1;
    [SerializeField] private Transform target;
    private Body body;
    private Mover mover;

    private void Start()
    {
        transform.parent = target;
        body = target.GetComponent<Body>();
        mover = target.GetComponent<Mover>();
    }

    private void Update()
    {
        transform.localPosition = Vector3.zero;
        var velocity = (Vector3)body.bodyData.relitiveVelocity;
        var vesselDirection = body.transform.eulerAngles.normalized;
        var vesselPosition = body.transform.position;

        if (velocity.magnitude < 1f)
        {
            progradeObject.gameObject.SetActive(false);
            retrogradeObject.gameObject.SetActive(false);
        }
        else
        {
            progradeObject.gameObject.SetActive(true);
            retrogradeObject.gameObject.SetActive(true);
        }

        progradeObject.position = vesselDirection + velocity.normalized * distance + vesselPosition;
        retrogradeObject.position = vesselDirection - velocity.normalized * distance + vesselPosition;
        progradeObject.rotation = Quaternion.LookRotation(velocity);
        retrogradeObject.rotation = Quaternion.LookRotation(velocity);
    }
}
