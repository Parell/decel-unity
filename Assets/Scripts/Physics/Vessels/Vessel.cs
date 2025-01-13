using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    public class Vessel : MonoBehaviour, IDamageable
    {
        public bool isPlayer;
        public bool controlable;
        public bool aI;
        [Space]
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        public bool fireMissile;
        public bool fireLinear;
        private float lastTapTime;
        private Transform cameraTransform;
        [SerializeField] private PerlinShake.Params hitShakeParams;
        [SerializeField] private int health;
        [SerializeField] private UnityEvent damageEvents;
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

                fireMissile = Input.GetKey(KeyCode.Space);
                fireLinear = Input.GetKey(KeyCode.Mouse0);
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

            if (Input.GetKeyDown(KeyCode.LeftShift))
            {
                mover.mainEngine = !mover.mainEngine;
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
    }
}
