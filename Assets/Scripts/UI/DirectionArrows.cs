using UnityEngine;

public class DirectionArrows : MonoBehaviour
{
    [SerializeField] private Transform currentArrow;
    [SerializeField] private Transform progradeArrow;
    [SerializeField] private Transform retrogradeArrow;
    [SerializeField] private Transform velocityPlane;
    [SerializeField] private int distance;
    private Body bodyFrame;

    private void Start()
    {
        bodyFrame = PhysicsManager.MainBody;
        transform.parent = bodyFrame.transform;
        transform.localPosition = Vector3.zero;
    }

    private void Update()
    {
        Vector3d velocity = Vector3d.zero; /*bodyFrame.GetRelitiveVelocity(bodyFrame.bodyFrame);*/

        currentArrow.position = bodyFrame.transform.forward.normalized * distance + bodyFrame.transform.position;
        progradeArrow.position = (Vector3)velocity.normalized * distance + bodyFrame.transform.position;
        retrogradeArrow.position = -(Vector3)velocity.normalized * distance + bodyFrame.transform.position;

        if (velocity.magnitude > 1d)
        {
            currentArrow.gameObject.SetActive(true);
            progradeArrow.gameObject.SetActive(true);
            retrogradeArrow.gameObject.SetActive(true);
            //velocityPlane.gameObject.SetActive(true);
        }
        else
        {
            currentArrow.gameObject.SetActive(false);
            progradeArrow.gameObject.SetActive(false);
            retrogradeArrow.gameObject.SetActive(false);
            //velocityPlane.gameObject.SetActive(false);
        }

        if (velocity != Vector3d.zero)
        {
            progradeArrow.rotation = (Quaternion)Quaterniond.LookRotation(velocity);
            retrogradeArrow.rotation = (Quaternion)Quaterniond.LookRotation(velocity);
            velocityPlane.rotation = (Quaternion)Quaterniond.LookRotation(velocity);
        }
    }
}
