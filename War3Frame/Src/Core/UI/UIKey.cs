namespace War3Frame;

/// <summary>UI 键盘键码，整数值与 War3 虚拟键码及 xlik 键码表一致。</summary>
public enum UIKey
{
    Backspace = 8,
    Tab = 9,
    Enter = 13,
    Shift = 16,
    Control = 17,
    Alt = 18,
    CapsLock = 20,
    Escape = 27,
    Space = 32,
    PageUp = 33,
    PageDown = 34,
    End = 35,
    Home = 36,
    Left = 37,
    Up = 38,
    Right = 39,
    Down = 40,
    Insert = 45,
    Delete = 46,
    D0 = 48,
    D1 = 49,
    D2 = 50,
    D3 = 51,
    D4 = 52,
    D5 = 53,
    D6 = 54,
    D7 = 55,
    D8 = 56,
    D9 = 57,
    A = 65,
    B = 66,
    C = 67,
    D = 68,
    E = 69,
    F = 70,
    G = 71,
    H = 72,
    I = 73,
    J = 74,
    K = 75,
    L = 76,
    M = 77,
    N = 78,
    O = 79,
    P = 80,
    Q = 81,
    R = 82,
    S = 83,
    T = 84,
    U = 85,
    V = 86,
    W = 87,
    X = 88,
    Y = 89,
    Z = 90,
    Numpad0 = 96,
    Numpad1 = 97,
    Numpad2 = 98,
    Numpad3 = 99,
    Numpad4 = 100,
    Numpad5 = 101,
    Numpad6 = 102,
    Numpad7 = 103,
    Numpad8 = 104,
    Numpad9 = 105,
    NumpadMultiply = 106,
    NumpadAdd = 107,
    NumpadSubtract = 109,
    NumpadDecimal = 110,
    NumpadDivide = 111,
    F1 = 112,
    F2 = 113,
    F3 = 114,
    F4 = 115,
    F5 = 116,
    F6 = 117,
    F7 = 118,
    F8 = 119,
    F9 = 120,
    F10 = 121,
    F11 = 122,
    F12 = 123,
    NumLock = 144,
    Semicolon = 186,
    EqualsSign = 187,
    Comma = 188,
    Minus = 189,
    Period = 190,
    Slash = 191,
    Tilde = 192,
    LeftBracket = 219,
    Backslash = 220,
    RightBracket = 221,
    Apostrophe = 222
}

/// <summary>一次本地键盘事件：在 Async tick 中派发，只携带事件事实。</summary>
public sealed class UIKeyEvent
{
    /// <summary>创建键盘事件快照。</summary>
    public UIKeyEvent(UIKey key, int rawKeyCode, int playerIndex, float time)
    {
        Key = key;
        RawKeyCode = rawKeyCode;
        PlayerIndex = playerIndex;
        Time = time;
    }

    /// <summary>枚举键码；未知键保留原始数值强转结果。</summary>
    public UIKey Key { get; }

    /// <summary>原始虚拟键码。</summary>
    public int RawKeyCode { get; }

    /// <summary>触发按键的玩家索引。</summary>
    public int PlayerIndex { get; }

    /// <summary>事件发生的本地 Async 时间。</summary>
    public float Time { get; }
}
