using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 统一输入辅助：同时兼容旧 Input API 与新 Input System，
/// 无论 Project Settings 里 Active Input Handling 怎么设置，滚轮/数字键/鼠标键都能读到。
/// </summary>
public static class GameInput
{
    private static bool? _legacyAvailable;

    //旧 Input API 是否可用（只在旧输入被启用时返回 true，且只探测一次）
    public static bool LegacyAvailable
    {
        get
        {
            if (_legacyAvailable == null)
            {
                try
                {
                    float _ = Input.GetAxis("Mouse X");
                    _legacyAvailable = true;
                }
                catch
                {
                    _legacyAvailable = false;
                }
            }
            return _legacyAvailable.Value;
        }
    }

    /// <summary>鼠标滚轮增量（向下滚为负）</summary>
    public static float GetMouseScroll()
    {
        if (LegacyAvailable)
        {
            try
            {
                float legacy = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(legacy) > 0.001f) { return legacy; }
            }
            catch { }
        }

        if (Mouse.current != null)
        {
            //新输入系统的滚轮一格约 120，缩放到与旧接口相近的量级
            return Mouse.current.scroll.ReadValue().y * 0.01f;
        }
        return 0f;
    }

    /// <summary>数字键 1-4 是否在本帧按下</summary>
    public static bool GetDigitKeyDown(int digit)
    {
        if (Keyboard.current != null)
        {
            Key key = digit switch
            {
                1 => Key.Digit1,
                2 => Key.Digit2,
                3 => Key.Digit3,
                4 => Key.Digit4,
                _ => Key.None
            };
            if (key != Key.None && Keyboard.current[key].wasPressedThisFrame) { return true; }
        }

        if (LegacyAvailable)
        {
            try
            {
                return digit switch
                {
                    1 => Input.GetKeyDown(KeyCode.Alpha1),
                    2 => Input.GetKeyDown(KeyCode.Alpha2),
                    3 => Input.GetKeyDown(KeyCode.Alpha3),
                    4 => Input.GetKeyDown(KeyCode.Alpha4),
                    _ => false
                };
            }
            catch { }
        }
        return false;
    }

    /// <summary>鼠标按键按下（0=左键 1=右键 2=中键）</summary>
    public static bool GetMouseButtonDown(int button)
    {
        if (Mouse.current != null)
        {
            bool pressed = button switch
            {
                0 => Mouse.current.leftButton.wasPressedThisFrame,
                1 => Mouse.current.rightButton.wasPressedThisFrame,
                2 => Mouse.current.middleButton.wasPressedThisFrame,
                _ => false
            };
            if (pressed) { return true; }
        }

        if (LegacyAvailable)
        {
            try { return Input.GetMouseButtonDown(button); }
            catch { }
        }
        return false;
    }

    /// <summary>通用按键按下检测（兼容新旧输入系统）</summary>
    public static bool GetKeyDown(KeyCode key)
    {
        if (Keyboard.current != null)
        {
            Key newKey = key switch
            {
                KeyCode.E => Key.E,
                KeyCode.Q => Key.Q,
                KeyCode.R => Key.R,
                KeyCode.F => Key.F,
                KeyCode.Space => Key.Space,
                KeyCode.LeftShift => Key.LeftShift,
                KeyCode.RightShift => Key.RightShift,
                KeyCode.LeftControl => Key.LeftCtrl,
                KeyCode.RightControl => Key.RightCtrl,
                KeyCode.Tab => Key.Tab,
                KeyCode.Escape => Key.Escape,
                KeyCode.Return => Key.Enter,
                _ => Key.None
            };
            if (newKey != Key.None && Keyboard.current[newKey].wasPressedThisFrame) { return true; }
        }

        if (LegacyAvailable)
        {
            try { return Input.GetKeyDown(key); }
            catch { }
        }
        return false;
    }
}
