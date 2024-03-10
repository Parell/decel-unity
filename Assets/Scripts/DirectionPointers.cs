using UnityEngine;

namespace Decel
{
    public class DirectionPointers : MonoBehaviour
    {
        [SerializeField] private Transform forwardArrow;
        [SerializeField] private Transform progradeArrow;
        [SerializeField] private Transform retrogradeArrow;
        [SerializeField] private Transform predictionArrow;
        [SerializeField] private float distance;
        [SerializeField] private Body referenceFrame;
        [SerializeField] private Targeter targeter;

        private Body body;

        private void Start()
        {
            body = PhysicsManager.mainBody;
        }

        private void LateUpdate()
        {
            var velocity = (Vector3)(body.bodyData.velocity - referenceFrame.bodyData.velocity).normalized;
            var offset = body.rigidbody.position;

            var position = body.transform.forward * distance + offset;
            forwardArrow.SetPositionAndRotation(position, Quaternion.LookRotation(body.transform.forward));

            position = velocity * distance + offset;
            progradeArrow.SetPositionAndRotation(position, Quaternion.LookRotation(velocity));

            position = -velocity * distance + offset;
            retrogradeArrow.SetPositionAndRotation(position, Quaternion.LookRotation(velocity));

            if (targeter)
            {
                var direction = (targeter.predictedPosition - body.rigidbody.position).normalized;
                position = direction * distance + offset;
                predictionArrow.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            }
        }
    }
}
