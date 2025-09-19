namespace Decel
{
    public interface IDamageable
    {
        public int Health { get; set; }
        public int MaxHealth { get; set; }

        public void ResetHealth();
        public void Damage(int amount);
    }
}