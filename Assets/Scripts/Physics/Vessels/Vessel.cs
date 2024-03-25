using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public bool controlable;
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        [SerializeField] private Targeter targeter;

        private float lastTapTime;
        private Transform cameraTransform;
        private Mover mover;
        [HideInInspector] public Body body;
        private Quaternion auto;

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            mover.targetRotation = transform.rotation;
            body = GetComponent<Body>();
        }

        private void Update()
        {
            if (!controlable) { return; }

            MoveInput();

            if (targeter)
            {
                AttackInput();
            }
        }

        private void AttackInput()
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                targeter.LaunchMissile();
            }

            if (Input.GetKey(KeyCode.Mouse0))
            {
                mover.targetRotation = Quaternion.LookRotation((targeter.predictedPosition - body.rigidbody.position).normalized, cameraTransform.up);
                targeter.FireLinearGun();

                if (PhysicsManager.timeScaleIndex != 1)
                {
                    PhysicsManager.timeScaleIndex = 1;
                    PhysicsManager.timeScale = PhysicsManager.timeScales[1];
                }
            }
        }

        private void MoveInput()
        {
            if (Input.GetKey(KeyCode.Mouse1))
            {
                if (retrograde)
                {
                    mover.targetRotation = Quaternion.LookRotation(cameraTransform.TransformDirection(Vector3.back), cameraTransform.up);
                }
                else
                {
                    mover.targetRotation = cameraTransform.rotation;
                }

                if (PhysicsManager.timeScaleIndex != 1)
                {
                    PhysicsManager.timeScaleIndex = 1;
                    PhysicsManager.timeScale = PhysicsManager.timeScales[1];
                }
            }

            if (Input.GetKey(KeyCode.LeftShift))
            {
                mover.mainEngine = true;
            }
            else
            {
                mover.mainEngine = false;
            }

            if (Input.GetKey(KeyCode.W))
            {
                if (Input.GetKeyDown(KeyCode.W))
                {
                    mover.translation.z = 1;
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = false;
                    }
                    lastTapTime = Time.time;
                }
            }
            else if (Input.GetKey(KeyCode.S))
            {
                mover.translation.z = -1;
                // if (Input.GetKeyDown(KeyCode.S))
                // {
                //     if ((Time.time - lastTapTime) < tapSpeed)
                //     {
                //         retrograde = true;
                //     }
                //     lastTapTime = Time.time;
                // }
            }
            else
            {
                mover.translation.z = 0;
            }

            if (Input.GetKey(KeyCode.D))
            {
                mover.translation.x = 1;
            }
            else if (Input.GetKey(KeyCode.A))
            {
                mover.translation.x = -1;
            }
            else
            {
                mover.translation.x = 0;
            }

            if (Input.GetKey(KeyCode.R))
            {
                mover.translation.y = 1;
            }
            else if (Input.GetKey(KeyCode.F))
            {
                mover.translation.y = -1;
            }
            else
            {
                mover.translation.y = 0;
            }
        }
    }
}
