using UnityEngine;

namespace Decel
{
    public class Health : MonoBehaviour
    {
        public bool isPlayer;
        [SerializeField] private float health;
        [SerializeField] private float maxHealth;
        private Body body;

        public void Rest()
        {
            health = maxHealth;
        }

        private void Start()
        {
            body = GetComponent<Body>();
            Rest();
        }

        public void TakeDamage(float damage)
        {
            if (health != 0)
            {
                health = health - damage;

                health = Mathf.Clamp(health, 0, maxHealth);

                if (health == 0)
                {
                    if (isPlayer)
                    {
                        MenuManager.Instance.DeathScreen();
                    }
                    else
                    {
                        PhysicsManager.Instance.RemoveBody(body);
                        PoolManager.Deallocate(gameObject);
                    }

                    //Spawn damaged state
                }
            }
        }
    }
}
