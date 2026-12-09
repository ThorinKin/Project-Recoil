// Assets/Scripts/Core/GameSignals.cs
// 总注释：事件总线

using System;
using UnityEngine;

public static class GameSignals
{
    public static Action OnRunStarted;
    public static Action OnRunEnded;

    public static Action<int, int> OnPlayerHpChanged; // current, max
    public static Action<DamageInfo> OnPlayerDied;    // 玩家死亡

    public static Action<Vector3, Vector3> OnWeaponFired;      // muzzlePos, dir
    public static Action<Vector3, Vector3> OnBulletHitWall;    // point, normal

    public static Action<int> OnComboTierChanged;
    public static Action OnFuryStarted;
    public static Action OnFuryEnded;

    public static Action<Vector3> OnPlayerDashed;
}