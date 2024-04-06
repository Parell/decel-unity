using UnityEngine;

namespace Decel
{
    public class Health : MonoBehaviour
    {
        public bool isPlayer;
        [SerializeField] private float health;
        [SerializeField] private float maxHealth;
        private Body body;

        private void Start()
        {
            body = GetComponent<Body>();
            health = maxHealth;
        }

        public void Update()
        {
            if (Input.GetKeyUp(KeyCode.H))
            {
                TakeDamage(1);
            }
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

                    PhysicsManager.Instance.RemoveBody(body);
                    Destroy(gameObject);
                    // Trigger ship damaged version dont destroy
                }
            }
        }
    }
}
