// Assets/Scripts/Combat/DamageInfo.cs
// 总注释：统一伤害入口

using UnityEngine;

public enum DamageSourceType //伤害类型枚举
{
    Bullet,      // 子弹
    Explosion,   // 爆炸
    Contact,     // 接触/近战/贴身攻击
    Dash,        // 冲刺伤害
}

public struct DamageInfo
{
    public int amount;
    public Vector3 hitPoint;
    public Vector3 hitDir;
    public DamageSourceType sourceType;
    public GameObject sourceObject;
}