using Decel.Demo;
using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public bool controlable;
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        [SerializeField] private int missileAmmo;
        [SerializeField] private int totalMissileAmmo = 10;
        [SerializeField] private Transform missileLauncher;
        [SerializeField] private GameObject missilePrefab;
        [SerializeField] private GunTargeter gunTargeter;


        private float lastTapTime;
        private Transform cameraTransform;
        private Mover mover;
        [HideInInspector] public Body body;

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            body = GetComponent<Body>();

            missileAmmo = totalMissileAmmo;
        }

        private void Update()
        {
            if (controlable == true)
            {
                MovementInputs();

                if (Input.GetKeyDown(KeyCode.Space) && missileAmmo > 0)
                {
                    LaunchMissile(missilePrefab);
                    missileAmmo--;
                }

                if (Input.GetKey(KeyCode.Mouse0))
                {
                    gunTargeter.FireLinearGun();
                    mover.targetRotation = Quaternion.LookRotation(gunTargeter.predictedPoint, cameraTransform.up);
                }
            }
        }

        private void MovementInputs()
        {
            if (!controlable) { return; }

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
            }

            if (Input.GetKey(KeyCode.W))
            {
                if (Input.GetKeyDown(KeyCode.W))
                {
                    mover.mainEngine = false;
                    mover.translation.z = 1;
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = false;
                        mover.mainEngine = true;
                    }
                    lastTapTime = Time.time;
                }
            }
            else if (Input.GetKey(KeyCode.S))
            {
                if (Input.GetKeyDown(KeyCode.S))
                {
                    mover.mainEngine = false;
                    mover.translation.z = -1;
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = true;
                        mover.mainEngine = true;
                    }
                    lastTapTime = Time.time;
                }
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

        public void LaunchMissile(GameObject missilePrefab)
        {
            var missileBody = Instantiate(missilePrefab).GetComponent<Body>();

            PhysicsManager.Instance.AddBody(missileBody);
            missileBody.bodyData.position = (Vector3d)transform.TransformPoint(missileLauncher.localPosition);
            missileBody.transform.rotation = missileLauncher.rotation;
            missileBody.bodyData.velocity = body.bodyData.velocity;
            missileBody.Collision(true);

            var missileScript = missileBody.GetComponent<Missile>();
            missileScript.launcherBody = body;
            missileScript.interceptor = true;
            missileScript.FindTarget();
        }
    }
}
