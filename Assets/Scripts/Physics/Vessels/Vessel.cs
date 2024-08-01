using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    public class Vessel : MonoBehaviour, IDamageable
    {
        public bool isPlayer;
        public bool controlable;
        public bool autoControl;
        [Space]
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        public bool fireMissile;
        public bool fireLinear;

        private float lastTapTime;
        private Transform cameraTransform;
        private Mover mover;
        [HideInInspector] public Body body;

        public float health { get; set; }
        public float maxHealth { get; set; }
        public UnityEvent damageEvents { get; set; }

        private void Start()
        {
            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            body = GetComponent<Body>();

            ResetHealth();
        }

        private void Update()
        {
            if (!controlable) { return; }

            if (autoControl)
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

                if (mover.mainEngine)
                {
                    cameraTransform.GetComponent<LocalCamera>().CameraShake(0.25f);
                }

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
            health = maxHealth;
        }

        public void Damage(int amount)
        {
            if (health != 0)
            {
                health -= amount;
                health = Mathf.Clamp(health, 0, maxHealth);

                if (health <= 0)
                {
                    if (isPlayer)
                    {
                        MenuManager.Instance.DeathScreen();
                    }

                    damageEvents.Invoke();
                }
            }
        }
    }
}
