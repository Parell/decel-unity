using UnityEngine;

namespace Decel.Demo
{
    public class GunTargeter : MonoBehaviour
    {
        [SerializeField] private Gun[] linearGuns;
        [SerializeField] private GunAim[] linearGunAims;
        [SerializeField] private Body target;
        [SerializeField] private Transform predictedTransform;
        public Vector3 predictedPoint;
        [SerializeField] private LayerMask layerMask;

        private Body body;

        private void Start()
        {
            body = GetComponent<Body>();
        }

        private void Update()
        {
            predictedPoint = PredictMotion(0);
            predictedTransform.position = predictedPoint;
        }

        public void FireLinearGun()
        {
            // find target

            if (target != null)
            {
                for (int i = 0; i < linearGuns.Length; i++)
                {
                    linearGunAims[i].aimPosition = predictedPoint;
                    if (linearGunAims[i].IsAimed)
                    {
                        linearGuns[i].FireSingleShot();
                    }
                }
            }
        }

        private Vector3 PredictMotion(int index)
        {
            var position = linearGuns[index].transform.position;
            var velocity = linearGuns[index].rigidbody.GetPointVelocity(position);

            // Aim for closest edge

            var predictedPosition = position + velocity + 0.5f * (Vector3)body.bodyData.acceleration;
            var predictedTargetPosition = target.rigidbody.position + target.rigidbody.velocity + 0.5f * (Vector3)target.bodyData.acceleration;

            var timeToHit = (predictedTargetPosition - predictedPosition).magnitude / linearGuns[index].muzzleVelocity;

            var relitiveVelocity = target.rigidbody.velocity - velocity;
            var relitiveAcceleration = (Vector3)(target.bodyData.acceleration - body.bodyData.acceleration);

            return target.rigidbody.position + relitiveVelocity * timeToHit + 0.5f * relitiveAcceleration * timeToHit * timeToHit;
        }
    }
}
