using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    public class Damageable : MonoBehaviour, IDamageable
    {
        [System.Serializable]
        public class HealthEvent
        {
            public bool always;
            [Range(0, 100)]
            public int healthPercentage;
            public UnityEvent events;
        }

        public bool simpleDamage = true;
        [SerializeField] private int health = 1;
        [SerializeField] private HealthEvent[] healthEvents;
        [SerializeField] private PerlinShake.Parameters shakeParameters;
        public Fragment[] fragments;
        private Vessel vessel;
        private Body body;

        public int Health { get; set; }
        public int MaxHealth { get; set; }

        private void OnEnable()
        {
            vessel = GetComponent<Vessel>();
            body = GetComponent<Body>();

            if (MaxHealth == 0) { MaxHealth = health; }
            ResetHealth();

            if (simpleDamage)
            {
            }
            else
            {
                fragments = GetComponentsInChildren<Fragment>();

                for (int i = 0; i < fragments.Length; i++)
                {
                    if (fragments[i].MaxHealth == 0) { fragments[i].MaxHealth = fragments[i].health; }
                    fragments[i].ResetHealth();

                    var bounds = fragments[i].GetComponent<MeshRenderer>().bounds;
                    fragments[i].parentsBody = body;

                    //(int)(health * (fragments[i].weight / (float)body.bodyData.mass))
                    fragments[i].MaxHealth = 100;
                    fragments[i].Health = fragments[i].MaxHealth;

                    int index = 0;
                    for (int j = 0; j < fragments.Length; j++)
                    {
                        if (fragments[i] == fragments[j]) { continue; }

                        var otherBounds = fragments[j].GetComponent<MeshRenderer>().bounds;

                        bounds.Expand(0.05f);
                        otherBounds.Expand(0.05f);
                        if (!bounds.Intersects(otherBounds)) { continue; }

                        fragments[i].connectedNodes.Add(fragments[j]);
                        index++;
                        if (index >= 2) { break; }
                    }
                }
            }
        }

        private void Update()
        {
            // Test random damage
            // if (Time.frameCount % 60 == 0)
            // {
            //     int index = Random.Range(0, fragments.Length);
            //     fragments[index].Damage(50);
            // }

            // Save fragments
        }

        public void Damage(int amount)
        {
            if (Health == 0 || simpleDamage == false) { return; }

            Health -= amount;
            Health = Mathf.Clamp(Health, 0, MaxHealth);

            if (vessel != null && vessel.control)
            {
                CameraShaker.Shake(new PerlinShake(shakeParameters, 0.5f));
            }

            if (Health <= 0)
            {
                Health = 0;

                if (vessel != null && vessel.control)
                {
                    MenuManager.Instance.DeathScreen();
                    vessel.controlable = false;
                }
                else
                {
                    if (body != null && body.type == BodyType.Missile)
                    {
                        var projectile = GetComponent<Projectile>();
                        if (projectile != null)
                        {
                            projectile.DestroyFromCollision();
                        }
                    }
                    else if (body != null && body.type == BodyType.Vessel)
                    {
                        if (body != null && PhysicsManager.Instance != null && PhysicsManager.bodies.Contains(body))
                        {
                            PhysicsManager.Instance.RemoveBody(body);
                        }

                        PoolManager.Deallocate(gameObject);
                    }
                }
            }

            for (int i = 0; i < healthEvents.Length; i++)
            {
                if (healthEvents[i].always)
                {
                    healthEvents[i].events.Invoke();
                    continue;
                }

                float remainingHealthPercent = MaxHealth > 0 ? (Health / (float)MaxHealth) * 100f : 0f;
                if (remainingHealthPercent <= healthEvents[i].healthPercentage)
                {
                    healthEvents[i].events.Invoke();
                }
            }

            health = Health;
        }

        public void ResetHealth()
        {
            health = MaxHealth;
            Health = MaxHealth;
            if (vessel) { vessel.controlable = true; }
        }
    }
}
