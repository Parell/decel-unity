using UnityEngine;

namespace Decel
{
    public class CharacterMover : MonoBehaviour
    {
        // Corective action to opposite direction of acceleration on colision
        // roll onto face before exiting tucked
        // If no collision transition to braced

        // step height from collision, see if we can walk forward, (maxSnapUpHeight, minStepDepth) 
        // if place to move, then teleport up and move forwards, snap back down after teleport

        // make vessel parent of physics

        // when tucked move left hand IK target to nearest surface. Wait for click to lock joint to targets position and stop searching for new surface points
        // can aim with hand.

        // Movement speed depends on acceleration

        // Astar path in 3d on floor and in open space

        // find lateral gee force for max gee force?

        [SerializeField] private float moveSpeed;
        [SerializeField] private Vector2 moveInput;
        [SerializeField] private Vector3 acceleration;
        [SerializeField] private Vector3 direction;
        [SerializeField] private bool grounded;
        [SerializeField] private Body body;
        [SerializeField] private Transform mainCamera;
        [SerializeField] private Transform frontMarker;
        [SerializeField] private Transform centerMarker;
        [SerializeField] private Transform backMarker;
        [SerializeField] private float bottomOffset;
        [SerializeField] private float collisionRadius;
        [SerializeField] private LayerMask collisionLayer;
        [SerializeField] private Vector3 groundDirection;

        private void Start()
        {
            body = GetComponent<Body>();
            mainCamera = Camera.main.transform;

            // Testing
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            moveInput.x = Input.GetAxisRaw("Horizontal");
            moveInput.y = Input.GetAxisRaw("Vertical");
            moveInput = Vector2.ClampMagnitude(moveInput, 1);
        }

        private void FixedUpdate()
        {
            acceleration = (Vector3)(body.bodyData.measureAcceleration - body.localBody.bodyData.measureAcceleration);

            direction = mainCamera.forward * moveInput.y + mainCamera.right * moveInput.x;

            var directionMagnitude = direction.magnitude;
            direction.z = 0; // if up is on y then z = 0 and if z is up then y = 0
            direction = direction.normalized * directionMagnitude;

            var lookDirection = transform.forward;

            if (direction != Vector3.zero)
            {
                lookDirection = direction;
            }

            if (grounded)
            {
                body.rigidbody.MovePosition(body.rigidbody.position + direction * moveSpeed * Time.fixedDeltaTime);
            }

            var targetGroundDirection = CheckFloorAngle();
            groundDirection = Vector3.Lerp(groundDirection, targetGroundDirection, Time.fixedDeltaTime * 10);
            grounded = CheckIfGrounded(-groundDirection);

            var rotateDown = Vector3.Lerp(transform.up, targetGroundDirection, Time.fixedDeltaTime * 10);
            body.rigidbody.MoveRotation(Quaternion.FromToRotation(transform.up, rotateDown) * transform.rotation);

            var rotateForward = Quaternion.LookRotation(lookDirection, transform.up);
            body.rigidbody.MoveRotation(Quaternion.Slerp(transform.rotation, rotateForward, Time.fixedDeltaTime * 10));
        }

        private bool CheckIfGrounded(Vector3 direction)
        {
            var position = body.rigidbody.position + (direction * bottomOffset);
            var hitColliders = Physics.OverlapSphere(position, collisionRadius, collisionLayer);

            if (hitColliders.Length > 0) { return true; }
            return false;
        }

        private Vector3 CheckFloorAngle()
        {
            RaycastHit hitFront, hitCenter, hitBack;

            Physics.Raycast(frontMarker.position, -frontMarker.transform.up, out hitFront, 1, collisionLayer);
            Physics.Raycast(centerMarker.position, -centerMarker.transform.up, out hitCenter, 1, collisionLayer);
            Physics.Raycast(backMarker.position, -backMarker.transform.up, out hitBack, 1, collisionLayer);

            var hitDirection = transform.up;

            hitDirection += hitFront.normal + hitCenter.normal + hitBack.normal;

            Debug.DrawLine(transform.position, transform.position + (hitDirection.normalized * 5), Color.red);

            return hitDirection.normalized;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 Pos = transform.position + (-transform.up * bottomOffset);
            Gizmos.DrawSphere(Pos, collisionRadius);
        }
    }
}