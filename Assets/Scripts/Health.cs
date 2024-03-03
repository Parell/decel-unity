using UnityEngine;

namespace Decel
{
    public class Health : MonoBehaviour
    {
        public bool isPlayer;
        [SerializeField] private float health;
        [SerializeField] private float maxHealth;

        private void Start()
        {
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
                    MenuManager.Instance.DeathScreen();
                }
            }
        }
    }
}
