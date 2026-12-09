// Assets/Scripts/Combat/Health.cs
// עֵͣʵ˽ӿڣṩ Reset /  / ͬʱ׳ C# ¼ʱϵͳʹá

using System;
using UnityEngine;
using UnityEngine.Events;

public sealed class Health : MonoBehaviour, IDamageable
{
    [SerializeField] private int maxHp = 5;
    [SerializeField] private UnityEvent onDamaged;
    [SerializeField] private UnityEvent onDead;

    private int _currentHp;

    public bool IsDead { get; private set; }
    public int CurrentHp => _currentHp;
    public int MaxHp => maxHp;

    public event Action<DamageInfo> Damaged;
    public event Action<DamageInfo> Died;

    private void Awake()
    {
        ResetHealth();
    }

    public void ResetHealth()
    {
        _currentHp = Mathf.Max(1, maxHp);
        IsDead = false;
    }

    public void SetMaxHpRuntime(int value, bool resetCurrentHp = true)
    {
        maxHp = Mathf.Max(1, value);

        if (resetCurrentHp)
        {
            _currentHp = maxHp;
            IsDead = false;
            return;
        }

        _currentHp = Mathf.Clamp(_currentHp, 0, maxHp);
        if (_currentHp > 0)
        {
            IsDead = false;
        }
    }

    public void ApplyDamage(in DamageInfo damage)
    {
        if (IsDead)
        {
            return;
        }

        _currentHp -= Mathf.Max(0, damage.amount);
        if (_currentHp < 0)
        {
            _currentHp = 0;
        }

        onDamaged?.Invoke();
        Damaged?.Invoke(damage);

        if (_currentHp <= 0)
        {
            IsDead = true;
            onDead?.Invoke();
            Died?.Invoke(damage);
        }
    }
}