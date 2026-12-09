// Assets/Scripts/Combat/Health.cs
// 总注释：生命值组件（实现受伤接口）；提供 Reset / 受伤 / 死亡；同时抛出 C# 事件给运行时系统使用。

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