// Assets/Scripts/Player/PlayerInputReader.cs
// 总注释：挂玩家预制体。玩家输入读取；读取 WASD 移动，预留开火/冲刺输入。

using UnityEngine;

public sealed class PlayerInputReader : MonoBehaviour 
{
    public Vector2 MoveInput { get; private set; }
    public bool FireHeld { get; private set; }
    public bool DashPressedThisFrame { get; private set; }

    private void Update()
    {
        float x = 0f;
        float y = 0f;

        if (Input.GetKey(KeyCode.A))
        {
            x -= 1f;
        }
        if (Input.GetKey(KeyCode.D))
        {
            x += 1f;
        }
        if (Input.GetKey(KeyCode.S))
        {
            y -= 1f;
        }
        if (Input.GetKey(KeyCode.W))
        {
            y += 1f;
        }

        Vector2 move = new Vector2(x, y);
        if (move.sqrMagnitude > 1f)
        {
            move.Normalize();
        }

        MoveInput = move;
        FireHeld = Input.GetMouseButton(0);
        DashPressedThisFrame = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
    }

    private void OnDisable() 
    {
        MoveInput = Vector2.zero;
        FireHeld = false;
        DashPressedThisFrame = false;
    }
}