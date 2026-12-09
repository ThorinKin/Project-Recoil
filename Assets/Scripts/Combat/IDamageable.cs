// Assets/Scripts/Combat/IDamageable.cs
// 总注释：伤害接口，所有可被伤害的对象都应该实现这个接口

public interface IDamageable
{
    bool IsDead { get; }
    void ApplyDamage(in DamageInfo damage);
}