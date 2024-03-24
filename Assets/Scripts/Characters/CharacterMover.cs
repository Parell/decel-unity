using UnityEngine;

namespace Decel
{
    public class CharacterMover : MonoBehaviour
    {
        [SerializeField] private float smoothTime;
        [SerializeField] private Vector2 moveInput;
        private Vector3 moveDirection;
        [SerializeField] private float dragMultiplier;
        [SerializeField] private float moveSpeed;
        [SerializeField] private float weightRatio;
        [SerializeField] private float maxAcceleration;
        [SerializeField] private bool braced;

        [SerializeField] private bool grounded;
        [Range(0, 1)]
        [SerializeField] private float surfaceAlignment;
        [SerializeField] private float colliderSize;
        [SerializeField] private Transform groundPoint;
        [SerializeField] private LayerMask groundLayerMask;

        private Body body;
        private Transform mainCamera;
        private RaycastHit groundHit;
        private Vector3 rotationVelocity;
        private Vector3 acceleration;

        private void Start()
        {
            body = GetComponent<Body>();
            mainCamera = Camera.main.transform;

            body.rigidbody.constraints = RigidbodyConstraints.FreezeRotation;
        }

        private void Update()
        {
            moveInput.x = Input.GetAxisRaw("Horizontal");
            moveInput.y = Input.GetAxisRaw("Vertical");
            moveInput = Vector2.ClampMagnitude(moveInput, 1);

            moveDirection = mainCamera.forward * moveInput.y + mainCamera.right * moveInput.x;
            moveDirection = Vector3.ProjectOnPlane(moveDirection, groundHit.normal).normalized;
        }

        private void FixedUpdate()
        {
            CheckGround();
            acceleration = (Vector3)(body.localBody.bodyData.collisionVelocityChange - body.bodyData.collisionVelocityChange);

            if (grounded)
            {
                weightRatio = Mathf.Clamp(maxAcceleration / acceleration.magnitude, 0, 1);

                var drag = (Vector3)(body.localBody.bodyData.velocity - body.bodyData.velocity) * Time.fixedDeltaTime * dragMultiplier;

                var accelerationRotation = Quaternion.FromToRotation(transform.up, acceleration.normalized) * transform.rotation;
                var surfaceRotation = Quaternion.FromToRotation(transform.up, groundHit.normal) * transform.rotation;
                var groundRotation = Quaternion.Lerp(accelerationRotation, surfaceRotation, surfaceAlignment);

                var lookRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, groundHit.normal).normalized, groundRotation * Vector3.up); ;

                if (moveDirection != Vector3.zero)
                {
                    lookRotation = Quaternion.LookRotation(moveDirection, groundRotation * Vector3.up);
                }

                body.rigidbody.MoveRotation(QuaternionExtensions.SmoothDamp(transform.rotation, lookRotation, ref rotationVelocity, smoothTime));

                body.AddForce(transform.InverseTransformDirection(moveDirection * moveSpeed * weightRatio + drag) / Time.fixedDeltaTime * body.rigidbody.mass);
            }
            else
            {
                //braced = true;
            }
        }

        private void CheckGround()
        {
            if (Physics.CheckSphere(groundPoint.position, colliderSize, groundLayerMask))
            {
                Physics.Raycast(groundPoint.position, -transform.up, out groundHit, 5f, groundLayerMask);

                grounded = true;
            }
            else
            {
                groundHit.normal = -acceleration;
                grounded = false;
            }
        }
    }
}