using UnityEngine;

namespace Decel
{
    public class Pointers : MonoBehaviour
    {
        [SerializeField] private Transform forwardArrow;
        [SerializeField] private Transform progradeArrow;
        [SerializeField] private Transform retrogradeArrow;
        [SerializeField] private float distance;

        private Body body;

        private void Start()
        {
            body = PhysicsManager.mainBody;
        }

        private void Update()
        {
            if (!PredictionManager.Instance || !PredictionManager.Instance.referenceFrameBody) { return; }

            var velocity = (Vector3)(body.bodyData.velocity - PredictionManager.Instance.referenceFrameBody.bodyData.velocity);

            if (velocity.magnitude < 1f)
            {
                progradeArrow.gameObject.SetActive(false);
                retrogradeArrow.gameObject.SetActive(false);
            }
            else if (!progradeArrow.gameObject.activeSelf)
            {
                progradeArrow.gameObject.SetActive(true);
                retrogradeArrow.gameObject.SetActive(true);
            }

            var offset = body.transform.position;
            velocity = velocity.normalized;

            var position = body.transform.forward * distance + offset;
            forwardArrow.SetPositionAndRotation(position, Quaternion.LookRotation(body.transform.forward));
            position = velocity * distance + offset;
            progradeArrow.SetPositionAndRotation(position, Quaternion.LookRotation(velocity));
            position = -velocity * distance + offset;
            retrogradeArrow.SetPositionAndRotation(position, Quaternion.LookRotation(velocity));
        }
    }
}
