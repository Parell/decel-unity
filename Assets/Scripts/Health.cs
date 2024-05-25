using UnityEngine;
using UnityEngine.Events;

namespace Decel
{
    public class Health : MonoBehaviour
    {
        public bool isPlayer;
        [SerializeField] private float health;
        [SerializeField] private float maxHealth;
        [SerializeField] private UnityEvent damageEvents;

        public void Rest()
        {
            health = maxHealth;
        }

        private void OnEnable()
        {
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

                    damageEvents.Invoke();
                }
            }
        }
    }
}
