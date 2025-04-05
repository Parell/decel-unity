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
        public bool controlable = true;
        public bool personaEnabled;
        [SerializeField] private bool retrograde;
        [SerializeField] private float tapSpeed = 0.3f;
        public bool fireWeapon1;
        public bool fireWeapon2;
        public bool fireWeapon3;
        [SerializeField] private bool docking;
        [SerializeField] private int health;
        [SerializeField] private PerlinShake.Params hitShakeParams;
        [SerializeField] private UnityEvent damageEvents;

        private bool hasInputs;
        private float lastTapTime;
        private DockPoint otherDockPoint;
        private DockPoint dockPoint;
        private Transform cameraTransform;
        private Mover mover;
        private CollisionBody body;
        private bool saved;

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
            dockPoint = GetComponentInChildren<DockPoint>();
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

                if (type == VesselType.Player && !saved && docking && !hasInputs && otherDockPoint != null)
                {
                    mover.targetRotation = Quaternion.RotateTowards(mover.targetRotation, Quaternion.LookRotation(otherDockPoint.point.right, otherDockPoint.point.up), 10 * Time.deltaTime);
                    mover.MoveToPosition(otherDockPoint.point.position, dockPoint.point.position);
                    if (MenuManager.Instance.saveLoadScreen.activeSelf == false
                    && MathExtentions.FastMagnitude(otherDockPoint.point.position - dockPoint.point.position) < 10
                    && MathExtentions.FastMagnitude(otherDockPoint.body.rb.velocity - dockPoint.body.rb.velocity) < 2)
                    {
                        saved = true;
                        SavesManager.Instance.saveData.savedDockingPointIndex = DockingPointManager.Instance.dockPoints.IndexOf(otherDockPoint);
                        SavesManager.Instance.SaveGame();
                        MenuManager.Instance.SaveLoadScreen(true);
                    }
                }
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

        private void OnTriggerStay(Collider other)
        {
            if (otherDockPoint == null) { otherDockPoint = other.GetComponentInParent<DockPoint>(); }
            else { docking = true; }
        }

        private void OnTriggerExit(Collider other)
        {
            docking = false;
            otherDockPoint = null;
            saved = false;
        }
    }
}
