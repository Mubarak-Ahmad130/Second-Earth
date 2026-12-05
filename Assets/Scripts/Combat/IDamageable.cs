namespace SecondEarth.Combat
{
    // Returns whether damage was accepted so weapons can report a confirmed hit.
    public interface IDamageable
    {
        bool ApplyDamage(float amount);
    }
}
