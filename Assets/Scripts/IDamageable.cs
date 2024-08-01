public interface IDamageable
{
    public float health { get; set; }
    public float maxHealth { get; set; }

    public void ResetHealth();
    public void Damage(int amount);
}