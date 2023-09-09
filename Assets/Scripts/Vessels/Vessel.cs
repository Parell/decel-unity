using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public bool controlable;
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        private float lastTapTime;
        private Transform cameraTransform;
        private Mover mover;
        private Body body;

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            body = GetComponent<Body>();
        }

        private void Update()
        {
            if (controlable == true)
            {
                Inputs();
            }
        }

        private void Inputs()
        {
            if (!controlable) { return; }

            if (Input.GetMouseButton(1))
            {
                if (retrograde)
                {
                    mover.targetRotation = Quaternion.LookRotation(cameraTransform.TransformDirection(Vector3.back), Vector3.up);
                }
                else
                {
                    mover.targetRotation = cameraTransform.rotation;
                }
            }

            if (Input.GetKey(KeyCode.W))
            {
                if (Input.GetKeyDown(KeyCode.W))
                {
                    mover.translation.z = 1;
                    retrograde = false;
                }
            }
            else if (Input.GetKey(KeyCode.S))
            {
                if (Input.GetKeyDown(KeyCode.S))
                {
                    mover.translation.z = -1;
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = true;
                        mover.targetRotation = Quaternion.LookRotation(-(Vector3)body.GetRelitiveVelocity(body.bodyFrame), Vector3.up);
                    }
                    lastTapTime = Time.time;
                }
            }
            else
            {
                mover.translation.z = 0;
            }

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                if (mover.mainEngine >= 2)
                {
                    mover.mainEngine = 2;
                }
                else
                {
                    mover.mainEngine++;
                }
            }
            else if (Input.GetKeyDown(KeyCode.LeftControl))
            {
                if (mover.mainEngine <= 0)
                {
                    mover.mainEngine = 0;
                }
                else
                {
                    mover.mainEngine--;
                }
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
