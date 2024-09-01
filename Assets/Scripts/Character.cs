using UnityEditor.SceneManagement;
using UnityEngine;

namespace Decel
{
    public class Character : MonoBehaviour
    {
        [SerializeField] private LayerMask collisionLayer;
        [SerializeField] private Vector3 moveInput;
        [SerializeField] private float moveSpeed;
        [SerializeField] private float floatingMoveSpeed;
        [SerializeField] private Vector3 airVelocity;
        [SerializeField] private float moveAcceleration;
        [SerializeField] private float floatingMoveAcceleration;
        [SerializeField] private float turnAcceleration;
        [SerializeField] private float floatingHeight;
        [SerializeField] private bool gravity;
        [SerializeField] private bool highGravity;
        [SerializeField] private bool ragdoll;
        [SerializeField] private bool grounded;
        [SerializeField] private float rayToGroundLength;
        [SerializeField] private Vector3 rayDirection;
        [SerializeField] private float jumpHeight;
        [SerializeField] private bool jumping;
        [SerializeField] private bool jump;
        [SerializeField] private float coyoteTime;
        [SerializeField] private float coyoteTimer;
        [SerializeField] private float jumpBufferTime;
        [SerializeField] private float jumpBufferTimer;
        [SerializeField] private Vector3 targetVelocity;
        [SerializeField] private Vector3 velocity;
        [SerializeField] private Vector3 targetDirection;
        [SerializeField] private Quaternion direction;
        [SerializeField] private bool leftHandGripped;
        [SerializeField] private bool rightHandGripped;
        [SerializeField] private bool leftHandGripping;
        [SerializeField] private bool rightHandGripping;
        [SerializeField] private bool tryHandGrip;
        [SerializeField] private float handPushForce;
        [SerializeField] private bool swapingHands;
        [SerializeField] private bool leftHandActive;
        [SerializeField] private bool stopCamera; // for if player jumps off the map
        [SerializeField] private Animator animator;
        [SerializeField] private float slopeLimit;
        [SerializeField] private float stepOffset;
        [SerializeField] private new Rigidbody rigidbody;

        private void Start()
        {
            Physics.autoSimulation = true;
        }

        private void Update()
        {
            moveInput = Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical")), 1);

            if (Input.GetButton("Jump"))
            {
                jump = true;
                jumpBufferTimer = jumpBufferTime;
            }
            else { jumpBufferTimer -= Time.deltaTime; }

            tryHandGrip = Input.GetKey(KeyCode.Mouse1);

            if (grounded)
            {
                targetVelocity = moveInput * moveSpeed;
                velocity = Vector3.MoveTowards(velocity, targetVelocity, moveAcceleration * Time.deltaTime);
            }
            else
            {
                targetVelocity = moveInput * floatingMoveSpeed;
                velocity = Vector3.MoveTowards(velocity, targetVelocity + airVelocity, floatingMoveAcceleration * Time.deltaTime);
            }

            rigidbody.AddForce(velocity);

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastHit hit;
            Physics.Raycast(ray, out hit, 100);

            targetDirection = hit.point - rigidbody.position;
            targetDirection.y = 0;

            direction = Quaternion.RotateTowards(direction, Quaternion.LookRotation(targetDirection), turnAcceleration * Time.deltaTime);

            rigidbody.MoveRotation(direction);
        }
    }
}
