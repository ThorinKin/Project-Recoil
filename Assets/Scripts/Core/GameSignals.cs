// Assets/Scripts/Core/GameSignals.cs
// 总注释：事件总线；给主流程 / 敌人 / 玩家 / 导演层 / Combo / Fury 传递轻量运行时信号。

using System;
using UnityEngine;

public static class GameSignals
{
    public static Action OnRunStarted;
    public static Action OnRunEnded;

    public static Action<int, int> OnPlayerHpChanged; // current, max
    public static Action<DamageInfo> OnPlayerDied;    // 玩家死亡

    public static Action<EnemyActor, DamageInfo> OnEnemyKilled; // enemy, killing blow

    public static Action<Vector3, Vector3> OnWeaponFired;      // muzzlePos, dir
    public static Action<Vector3, Vector3> OnBulletHitWall;    // point, normal

    public static Action<int> OnComboTierChanged;
    public static Action OnFuryRequested;
    public static Action OnFuryStarted;
    public static Action OnFuryEnded;

    public static Action<Vector3> OnPlayerDashed;
}
