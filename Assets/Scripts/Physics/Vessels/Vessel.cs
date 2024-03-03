using UnityEngine;

namespace Decel
{
    public class Vessel : MonoBehaviour
    {
        public bool controlable;
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        [SerializeField] private int ammo = 2;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private GameObject missilePrefab;
        private float lastTapTime;
        private Transform cameraTransform;
        private Mover mover;
        [HideInInspector] public Body body;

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
                MovementInputs();

                if (Input.GetKeyUp(KeyCode.Space) && ammo > 0)
                {
                    LaunchMissile(missilePrefab);
                    ammo--;
                }
            }
        }

        private void MovementInputs()
        {
            if (!controlable) { return; }

            if (Input.GetMouseButton(1))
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
                        //mover.targetRotation = Quaternion.LookRotation(-(Vector3)body.RelitiveVelocity(body.localBody.bodyData) - Vector3.zero, cameraTransform.up);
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
            missileBody.bodyData.position = (Vector3d)transform.TransformPoint(spawnPoint.localPosition);
            missileBody.transform.rotation = spawnPoint.rotation;
            missileBody.bodyData.velocity = body.bodyData.velocity;
            missileBody.Collision(true);

            var missileScript = missileBody.GetComponent<Missile>();
            missileScript.launcherBody = body;
            missileScript.interceptor = true;
            missileScript.FindTarget();
        }
    }
}
