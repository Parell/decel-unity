using UnityEngine;

namespace Decel.UI
{
    public class DirectionArrows : MonoBehaviour
    {
        [SerializeField] private Transform currentArrow;
        [SerializeField] private Transform progradeArrow;
        [SerializeField] private Transform retrogradeArrow;
        [SerializeField] private float distance;
        private Body body;

        private void Start()
        {
            SwitchBody(PhysicsManager.MainBody);
        }

        private void SwitchBody(Body newBody)
        {
            body = PhysicsManager.MainBody;

            distance = Body.FindBounds(body.transform).extents.magnitude * 2f;
        }

        private void Update()
        {
            var mainBody = PhysicsManager.MainBody;
            if (body != mainBody)
            {
                SwitchBody(mainBody);
            }

            if (body == null || body.celestialBody == true)
            {
                //Hide
                return;
            }

            Vector3d velocity = body.GetRelitiveVelocity(body.bodyFrame);

            currentArrow.position = body.transform.forward * distance + body.transform.position;
            progradeArrow.position = (Vector3)velocity.normalized * distance + body.transform.position;
            retrogradeArrow.position = -(Vector3)velocity.normalized * distance + body.transform.position;

            if (velocity.magnitude > 1)
            {
                progradeArrow.gameObject.SetActive(true);
                retrogradeArrow.gameObject.SetActive(true);
            }
            else
            {
                progradeArrow.gameObject.SetActive(false);
                retrogradeArrow.gameObject.SetActive(false);
            }

            if (velocity != Vector3d.zero)
            {
                currentArrow.rotation = Quaternion.LookRotation(body.transform.forward);
                progradeArrow.rotation = Quaternion.LookRotation((Vector3)velocity);
                retrogradeArrow.rotation = Quaternion.LookRotation((Vector3)velocity);
            }
        }
    }
}