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
        private Mover mover;
        [SerializeField] private PerlinShake.Params hitShakeParams;

        // [SerializeField] private float recoveryPower = 500;
        // public float maxTemperature;
        // public float temperature;
        // [SerializeField] private float gainedTemperature;
        // [SerializeField] private float lossedTemperature;
        // [SerializeField] private float mainThrusterGain = 100;

        [SerializeField] private int health;
        [SerializeField] private UnityEvent damageEvents;

        public int Health { get; set; }
        public int MaxHealth { get; set; }

        private Body body;

        private void Start()
        {
            MaxHealth = health;
            ResetHealth();

            cameraTransform = Camera.main.transform;
            mover = GetComponent<Mover>();
            body = GetComponent<Body>();
        }

        private void Update()
        {
            // UpdateTemperature();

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

        // private void UpdateDetectionRange()
        // {

        // }

        // private void UpdateTemperature()
        // {
        //     gainedTemperature = 0;

        //     maxTemperature = (float)body.bodyData.mass;

        //     lossedTemperature = -recoveryPower * (1 + (temperature - maxTemperature) / maxTemperature);

        //     bool inShadow = false;
        //     //bool inAtmosphere = true;

        //     if (!inShadow)
        //     {
        //         gainedTemperature += 100000000000f / ((float)(ExposureManager.Instance.starBody.bodyData.position - body.bodyData.position).sqrMagnitude);
        //     }

        //     if (mover.mainEngine)
        //     {
        //         gainedTemperature += mainThrusterGain;
        //     }

        //     temperature += (gainedTemperature + lossedTemperature) * Time.deltaTime;
        //     temperature = Mathf.Clamp(temperature, 0, maxTemperature);

        //     if (temperature == maxTemperature)
        //     {
        //         controlable = false;
        //         mover.mainEngine = false;
        //     }
        //     else
        //     {
        //         controlable = true;
        //     }
        // }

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
