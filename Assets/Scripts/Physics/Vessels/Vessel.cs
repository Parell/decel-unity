using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    public class Vessel : MonoBehaviour, IDamageable
    {
        public bool isPlayer;
        public bool controlable;
        public bool hasInput;
        public bool aI;
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        private float lastTapTime;
        public bool fireMissile;
        public bool fireLinear;
        public bool docking;
        [SerializeField] private DockPoint otherDockPoint;
        [SerializeField] private DockPoint dockPoint;
        private Vector3 lastPositionError;

        [SerializeField] private PerlinShake.Params hitShakeParams;
        [SerializeField] private int health;
        [SerializeField] private UnityEvent damageEvents;
        private Transform cameraTransform;
        private Mover mover;
        private CollisionBody body;

        public int Health { get; set; }
        public int MaxHealth { get; set; }

        private void Start()
        {
            MaxHealth = health;
            ResetHealth();

            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            body = GetComponent<CollisionBody>();
        }

        private void Update()
        {
            if (!controlable) { return; }

            if (aI)
            {
                // carry out commands / station keeping
                // Find enemy
                // Dont fall into gravity wells
                // Reundevue with team mates
                // deside which weapon to use on range and ammo
                // weapon desides wanted range from target
            }
            else
            {
                MoveInput();

                if (docking && !hasInput)
                {
                    Docking();
                }

                fireMissile = Input.GetKey(KeyCode.Space);
                fireLinear = Input.GetKey(KeyCode.Mouse0);
            }
        }

        private void MoveInput()
        {
            hasInput = false;

            if (Input.GetKey(KeyCode.Mouse1))
            {
                hasInput = true;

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

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                hasInput = true;
                mover.mainEngine = !mover.mainEngine;
            }

            if (Input.GetKey(KeyCode.W))
            {
                hasInput = true;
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
                hasInput = true;
                mover.translation.z = -1;
                if (Input.GetKeyDown(KeyCode.S))
                {
                    if ((Time.time - lastTapTime) < tapSpeed)
                    {
                        retrograde = true;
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
                hasInput = true;
                mover.translation.x = 1;
            }
            else if (Input.GetKey(KeyCode.A))
            {
                hasInput = true;
                mover.translation.x = -1;
            }
            else
            {
                mover.translation.x = 0;
            }

            if (Input.GetKey(KeyCode.R))
            {
                hasInput = true;
                mover.translation.y = 1;
            }
            else if (Input.GetKey(KeyCode.F))
            {
                hasInput = true;
                mover.translation.y = -1;
            }
            else
            {
                mover.translation.y = 0;
            }
        }

        public void ResetHealth()
        {
            Health = MaxHealth;
        }

        public void Damage(int amount) // Pass in damage type
        {
            if (Health != 0)
            {
                Health -= amount;
                Health = Mathf.Clamp(Health, 0, MaxHealth);

                if (isPlayer)
                {
                    CameraShaker.Shake(new PerlinShake(hitShakeParams, 1));
                }

                if (Health <= 0)
                {
                    if (isPlayer)
                    {
                        MenuManager.Instance.DeathScreen();
                    }

                    damageEvents.Invoke();
                }
            }

            health = Health;
        }

        private void OnTriggerStay(Collider other)
        {
            if (otherDockPoint == null)
            {
                otherDockPoint = other.GetComponentInParent<DockPoint>();
            }
            else
            {
                docking = true;
            }
        }

        private void OnTriggerExit(Collider other)
        {
            docking = false;
            otherDockPoint = null;
        }

        private void Docking()
        {
            if (otherDockPoint != null)
            {
                mover.targetRotation = Quaternion.RotateTowards(mover.targetRotation, Quaternion.LookRotation(otherDockPoint.point.right, otherDockPoint.point.up), 10 * Time.deltaTime);

                Vector3 error = otherDockPoint.point.position - dockPoint.point.position;
                error.y = -error.y;
                Vector3 errorRateOfChange = (error - lastPositionError) / Time.deltaTime;
                lastPositionError = error;

                mover.translation = Vector3.ClampMagnitude(0.1f * -error - 0.1f * errorRateOfChange, 1);
            }
        }
    }
}
