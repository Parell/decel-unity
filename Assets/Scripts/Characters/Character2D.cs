using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    // Draw an arc of 180 degrees with hand IK that follows

    // Walk

    // Jump

    // Float

    // Interact, find nearest interactable move hand IK towards

    // Shoot

    public class Character2D : MonoBehaviour
    {
        [SerializeField] private float m_JumpForce = 400f;
        [Range(0, 1)][SerializeField] private float m_CrouchSpeed = 0.36f;
        [Range(0, 0.3f)][SerializeField] private float m_MovementSmoothing = 0.05f;
        [SerializeField] private bool m_AirControl = false;
        [SerializeField] private LayerMask m_WhatIsGround;
        [SerializeField] private Transform m_GroundCheck;
        [SerializeField] private Transform m_CeilingCheck;

        public UnityEvent OnLandEvent;
        [System.Serializable]
        public class BoolEvent : UnityEvent<bool> { }
        public BoolEvent OnCrouchEvent;
        private bool m_wasCrouching = false;

        private const float k_GroundedRadius = 0.2f;
        private const float k_CeilingRadius = 0.2f;
        private bool m_Grounded;
        private Rigidbody2D m_Rigidbody2D;
        private bool m_FacingRight = true;
        private Vector3 m_Velocity = Vector3.zero;

        private void Awake()
        {
            m_Rigidbody2D = GetComponent<Rigidbody2D>();

            if (OnLandEvent == null)
            {
                OnLandEvent = new UnityEvent();
            }

            if (OnCrouchEvent == null)
            {
                OnCrouchEvent = new BoolEvent();
            }
        }

        private void Update()
        {
            var move = 0;

            if (Input.GetKey(KeyCode.A))
            {
                move = -1;
            }
            else if (Input.GetKey(KeyCode.D))
            {
                move = 1;
            }

            var jump = Input.GetKey(KeyCode.Space);

            Move(move, false, jump);
        }

        private void FixedUpdate()
        {
            bool wasGrounded = m_Grounded;
            m_Grounded = false;

            Collider2D[] colliders = Physics2D.OverlapCircleAll(m_GroundCheck.position, k_GroundedRadius, m_WhatIsGround);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i].gameObject != gameObject)
                {
                    m_Grounded = true;
                    if (!wasGrounded)
                        OnLandEvent.Invoke();
                }
            }
        }

        public void Move(float move, bool crouch, bool jump)
        {
            if (!crouch)
            {
                if (Physics2D.OverlapCircle(m_CeilingCheck.position, k_CeilingRadius, m_WhatIsGround))
                {
                    crouch = true;
                }
            }

            if (m_Grounded || m_AirControl)
            {
                if (crouch)
                {
                    if (!m_wasCrouching)
                    {
                        m_wasCrouching = true;
                        OnCrouchEvent.Invoke(true);
                    }

                    move *= m_CrouchSpeed;
                }
                else
                {
                    if (m_wasCrouching)
                    {
                        m_wasCrouching = false;
                        OnCrouchEvent.Invoke(false);
                    }
                }

                Vector3 targetVelocity = new Vector2(move * 10f, m_Rigidbody2D.velocity.y);
                m_Rigidbody2D.velocity = Vector3.SmoothDamp(m_Rigidbody2D.velocity, targetVelocity, ref m_Velocity, m_MovementSmoothing);

                if (move > 0 && !m_FacingRight)
                {
                    Flip();
                }
                else if (move < 0 && m_FacingRight)
                {
                    Flip();
                }
            }

            if (m_Grounded && jump)
            {
                m_Grounded = false;
                m_Rigidbody2D.AddForce(new Vector2(0f, m_JumpForce));
            }
        }

        private void Flip()
        {
            m_FacingRight = !m_FacingRight;

            Vector3 theScale = transform.localScale;
            theScale.x *= -1;
            transform.localScale = theScale;
        }
    }
}
