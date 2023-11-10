using UnityEngine;

namespace Decel
{
    public class DirectionPointers : MonoBehaviour
    {
        // [SerializeField] private Transform currentPointer;
        // [SerializeField] private Transform progradePointer;
        // [SerializeField] private Transform retrogradePointer;
        // [SerializeField] private float distance;
        // private Body body;

        // private void Start()
        // {
        //     SwitchBody(PhysicsManager.MainBody);
        // }

        // private void SwitchBody(Body newBody)
        // {
        //     body = newBody;
        //     distance = PhysicsManager.LocalBounds(body.transform).extents.magnitude * 1.5f;
        // }

        // private void Update()
        // {
        //     var mainBody = PhysicsManager.MainBody;
        //     if (body != mainBody)
        //     {
        //         SwitchBody(mainBody);
        //     }

        //     if (body == null || body.celestialBody == true)
        //     {
        //         return;
        //     }

        //     Vector3d velocity = body.RelitiveVelocity(body.bodyData.referenceBody);

        //     currentPointer.position = body.transform.forward * (distance + 2) + body.transform.position;
        //     progradePointer.position = (Vector3)velocity.normalized * distance + body.transform.position;
        //     retrogradePointer.position = -(Vector3)velocity.normalized * distance + body.transform.position;

        //     if (velocity.magnitude > 1)
        //     {
        //         progradePointer.gameObject.SetActive(true);
        //         retrogradePointer.gameObject.SetActive(true);
        //     }
        //     else
        //     {
        //         progradePointer.gameObject.SetActive(false);
        //         retrogradePointer.gameObject.SetActive(false);
        //     }

        //     if (velocity != Vector3d.zero)
        //     {
        //         currentPointer.rotation = Quaternion.LookRotation(body.transform.forward);
        //         progradePointer.rotation = Quaternion.LookRotation((Vector3)velocity);
        //         retrogradePointer.rotation = Quaternion.LookRotation((Vector3)velocity);
        //     }
        // }
    }
}