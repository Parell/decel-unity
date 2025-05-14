using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    public class Vessel : MonoBehaviour, IDamageable
    {
        public enum VesselType
        {
            None, Player, Enemy
        }

        public VesselType type;
        [SerializeField] private DockPoint playerDockPoint;
        public bool controlable = true;
        public bool personaEnabled;
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        public bool fireWeapon1;
        public bool fireWeapon2;
        public bool fireWeapon3;
        [SerializeField] private int health;
        [SerializeField] private PerlinShake.Params hitShakeParams;
        [SerializeField] private UnityEvent damageEvents;
        public bool hasInputs;
        public bool docking;

        private float lastTapTime;
        private Transform cameraTransform;
        private Mover mover;
        public CollisionBody body;

        public int Health { get; set; }
        public int MaxHealth { get; set; }

        public void Damage(int amount)
        {
            if (Health != 0)
            {
                Health -= amount;
                Health = Mathf.Clamp(Health, 0, MaxHealth);

                if (type == VesselType.Player)
                {
                    CameraShaker.Shake(new PerlinShake(hitShakeParams, 1));
                }

                if (Health <= 0)
                {
                    if (type == VesselType.Player)
                    {
                        MenuManager.Instance.DeathScreen();
                        controlable = false;
                    }

                    damageEvents.Invoke();
                }
            }

            health = Health;
        }

        public void ResetHealth()
        {
            controlable = true;
            Health = MaxHealth;
        }

        private void Start()
        {
            MaxHealth = health;
            ResetHealth();

            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            body = GetComponent<CollisionBody>();

            if (type == VesselType.Player)
            {
                PhysicsManager.mainBody.bodyData.position = (Vector3d)playerDockPoint.point.position;
                PhysicsManager.mainBody.bodyData.velocity = playerDockPoint.body.bodyData.velocity;
                PhysicsManager.Instance.ResetPosition();
                PhysicsManager.Instance.ResetVelocity();
            }
        }

        private void Update()
        {
            if (!controlable) { return; }

            if (personaEnabled)
            {
                if (type == VesselType.Enemy)
                {
                    // Try to get close to player so you can kill them.
                }
            }
            else
            {
                fireWeapon1 = Input.GetKey(KeyCode.Mouse0);
                fireWeapon2 = Input.GetKey(KeyCode.Space);
                fireWeapon3 = Input.GetKey(KeyCode.Alpha0);

                Inputs();
            }
        }

        private void Inputs() // Interpelate movements
        {
            hasInputs = false;

            if (Input.GetKey(KeyCode.Mouse1))
            {
                hasInputs = true;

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
                hasInputs = true;
                mover.mainEngine = !mover.mainEngine;
            }

            if (Input.GetKey(KeyCode.W))
            {
                hasInputs = true;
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
                hasInputs = true;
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
                hasInputs = true;
                mover.translation.x = 1;
            }
            else if (Input.GetKey(KeyCode.A))
            {
                hasInputs = true;
                mover.translation.x = -1;
            }
            else
            {
                mover.translation.x = 0;
            }

            if (Input.GetKey(KeyCode.R))
            {
                hasInputs = true;
                mover.translation.y = 1;
            }
            else if (Input.GetKey(KeyCode.F))
            {
                hasInputs = true;
                mover.translation.y = -1;
            }
            else
            {
                mover.translation.y = 0;
            }
        }
    }
}
