using Decel.Demo;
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
        [SerializeField] private GunTargeter gunTargeter;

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

            if (gunTargeter)
            {
                var direction = (gunTargeter.predictedPosition - body.rigidbody.position).normalized;
                position = direction * distance * 2 + offset;
                predictionArrow.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
            }
        }
    }
}
