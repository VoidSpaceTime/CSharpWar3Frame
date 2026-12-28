using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace War3Frame;

/// <summary>快捷键修饰键标志，只包含 Shift/Control/Alt，避免宿主系统键干扰。</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Shift = 1,
    Control = 2,
    Alt = 4,
}

/// <summary>完整键位组合：一个非修饰主键与修饰键集合。</summary>
public readonly record struct HotkeyKey(UIKey Key = 0, HotkeyModifiers Modifiers = HotkeyModifiers.None);

/// <summary>快捷键命令分发上下文；处理器在所有客户端的同步解析阶段执行。</summary>
public readonly struct HotkeyCommandContext
{
    /// <summary>地图注册的命令编号。</summary>
    public readonly int CommandId;

    /// <summary>触发该命令的本地玩家索引（由按键事件携带）。</summary>
    public readonly int SenderPlayerId;

    public HotkeyCommandContext(int commandId, int senderPlayerId)
    {
        CommandId = commandId;
        SenderPlayerId = senderPlayerId;
    }
}

/// <summary>本地改键遇到键位冲突时的处理策略。</summary>
public enum HotkeyConflictPolicy
{
    /// <summary>目标组合已被占用时不改键并返回失败。</summary>
    Reject,

    /// <summary>与占用目标组合的命令互换键位。</summary>
    Swap,
}

/// <summary>
/// 快捷键命令绑定：本地按键只发送同步命令（hotkey|player|commandId），
/// 全客户端在同步 tick 执行已注册处理器；键位表保存在本地，支持玩家自定义与游戏内捕获。
/// </summary>
public static class HotkeyHelper
{
    /// <summary>快捷键命令使用的同步前缀。</summary>
    public const string SyncPrefix = "hky";

    private const string KeymapVersion = "hky1";

    private sealed class CommandEntry
    {
        public HotkeyKey DefaultKey;
        public HotkeyKey CurrentKey;
        public Action<HotkeyCommandContext> Handler = null!;
    }

    private static readonly Dictionary<int, CommandEntry> _commands = new();
    private static readonly Dictionary<HotkeyKey, int> _keyToCommand = new();
    private static readonly HashSet<UIKey> _pressedMainKeys = new();
    private static readonly HashSet<UIKey> _pressedModifierKeys = new();
    private static readonly HashSet<int> _warnedUnknownCommands = new();

    private static bool _initialized;
    private static bool _captureActive;
    private static Action<HotkeyKey>? _captureOnCaptured;
    private static Action? _captureOnCancel;

    /// <summary>挂接本地按键事件与同步同步前缀（幂等；绑定前自动调用）。</summary>
    public static void EnsureInitialized()
    {
        if (_initialized)
            return;
        _initialized = true;
        UIInput.KeyDown += HandleKeyDown;
        UIInput.KeyUp += HandleKeyUp;
        UISyncBridge.Consume(SyncPrefix, OnSync);
    }

    /// <summary>注册命令及默认键位；commandId 与默认组合必须唯一。</summary>
    public static void Register(HotkeyKey defaultKey, int commandId, Action<HotkeyCommandContext> handler)
    {
        EnsureInitialized();
        ValidateCommand(commandId, handler);
        ValidateKey(defaultKey);
        if (_commands.ContainsKey(commandId))
            throw new InvalidOperationException($"热键命令 {commandId} 已注册");
        foreach (var existing in _commands.Values)
        {
            if (existing.DefaultKey == defaultKey)
                throw new InvalidOperationException($"默认键位 {FormatKey(defaultKey)} 已被其他命令使用");
        }

        var entry = new CommandEntry
        {
            DefaultKey = defaultKey,
            CurrentKey = defaultKey,
            Handler = handler,
        };
        _commands.Add(commandId, entry);
        _keyToCommand[defaultKey] = commandId;
    }

    /// <summary>注册无修饰键的默认键位；等价于 Register(new HotkeyKey(key), ...)。</summary>
    public static void Register(UIKey defaultKey, int commandId, Action<HotkeyCommandContext> handler)
    {
        Register(new HotkeyKey(defaultKey), commandId, handler);
    }

    /// <summary>Register 的别名，便于地图代码按“绑定”语义调用。</summary>
    public static void Bind(HotkeyKey defaultKey, int commandId, Action<HotkeyCommandContext> handler)
        => Register(defaultKey, commandId, handler);

    /// <summary>Register 的无修饰键别名。</summary>
    public static void Bind(UIKey defaultKey, int commandId, Action<HotkeyCommandContext> handler)
        => Register(new HotkeyKey(defaultKey), commandId, handler);

    /// <summary>按 commandId 取消命令注册并清除当前键位映射。</summary>
    public static bool Unregister(int commandId)
    {
        if (!_commands.Remove(commandId, out var entry))
            return false;
        if (_keyToCommand.TryGetValue(entry.CurrentKey, out var mapped) && mapped == commandId)
            _keyToCommand.Remove(entry.CurrentKey);
        _warnedUnknownCommands.Remove(commandId);
        return true;
    }

    /// <summary>按完整键位组合取消绑定到该键位的命令。</summary>
    public static bool Unbind(HotkeyKey key)
    {
        return _keyToCommand.TryGetValue(key, out var commandId) && Unregister(commandId);
    }

    /// <summary>无修饰键的 Unbind 便利入口。</summary>
    public static bool Unbind(UIKey key) => Unbind(new HotkeyKey(key));

    /// <summary>清空全部命令、键位映射与捕获状态（不触发取消回调）。</summary>
    public static void Clear()
    {
        _commands.Clear();
        _keyToCommand.Clear();
        _pressedMainKeys.Clear();
        _pressedModifierKeys.Clear();
        _warnedUnknownCommands.Clear();
        _captureActive = false;
        _captureOnCaptured = null;
        _captureOnCancel = null;
    }

    /// <summary>本地改绑命令键位；冲突时按策略拒绝或与占用命令互换。</summary>
    public static bool Rebind(int commandId, HotkeyKey newKey, HotkeyConflictPolicy conflictPolicy = HotkeyConflictPolicy.Reject)
    {
        EnsureInitialized();
        ValidateKey(newKey);
        if (!_commands.TryGetValue(commandId, out var entry))
            throw new InvalidOperationException($"热键命令 {commandId} 未注册");

        if (entry.CurrentKey == newKey)
            return true;

        if (_keyToCommand.TryGetValue(newKey, out var occupantId))
        {
            if (conflictPolicy == HotkeyConflictPolicy.Reject)
                return false;

            var occupant = _commands[occupantId];
            var oldKey = entry.CurrentKey;
            _keyToCommand.Remove(newKey);
            _keyToCommand[oldKey] = occupantId;
            _keyToCommand[newKey] = commandId;
            occupant.CurrentKey = oldKey;
            entry.CurrentKey = newKey;
            return true;
        }

        if (_keyToCommand.TryGetValue(entry.CurrentKey, out var mapped) && mapped == commandId)
            _keyToCommand.Remove(entry.CurrentKey);
        _keyToCommand[newKey] = commandId;
        entry.CurrentKey = newKey;
        return true;
    }

    /// <summary>恢复单个命令到注册时默认键位；冲突按策略处理。</summary>
    public static bool ResetKeymap(int commandId, HotkeyConflictPolicy conflictPolicy = HotkeyConflictPolicy.Reject)
    {
        EnsureInitialized();
        if (!_commands.TryGetValue(commandId, out var entry))
            throw new InvalidOperationException($"热键命令 {commandId} 未注册");
        return Rebind(commandId, entry.DefaultKey, conflictPolicy);
    }

    /// <summary>恢复全部命令到注册时默认键位。</summary>
    public static void ResetAllKeymaps()
    {
        _keyToCommand.Clear();
        foreach (var pair in _commands)
        {
            pair.Value.CurrentKey = pair.Value.DefaultKey;
            _keyToCommand[pair.Value.DefaultKey] = pair.Key;
        }
    }

    /// <summary>查询命令当前键位。</summary>
    public static bool TryGetKey(int commandId, out HotkeyKey key)
    {
        if (_commands.TryGetValue(commandId, out var entry))
        {
            key = entry.CurrentKey;
            return true;
        }

        key = default;
        return false;
    }

    /// <summary>查询当前键位绑定的命令编号。</summary>
    public static bool TryGetCommand(HotkeyKey key, out int commandId)
        => _keyToCommand.TryGetValue(key, out commandId);

    /// <summary>导出本地键位快照（稳定文本 hky1;id=mods:key;...），供地图自行持久化。</summary>
    public static string ExportKeymap()
    {
        var sb = new StringBuilder(KeymapVersion).Append(';');
        var ids = new List<int>(_commands.Keys);
        ids.Sort();
        foreach (var id in ids)
        {
            var entry = _commands[id];
            sb.Append(id.ToString(CultureInfo.InvariantCulture))
                .Append('=')
                .Append(((int)entry.CurrentKey.Modifiers).ToString(CultureInfo.InvariantCulture))
                .Append(':')
                .Append(((int)entry.CurrentKey.Key).ToString(CultureInfo.InvariantCulture))
                .Append(';');
        }

        return sb.ToString();
    }

    /// <summary>导入键位快照；未知命令与非法项忽略，返回实际应用条数。</summary>
    public static int ImportKeymap(string snapshot)
    {
        EnsureInitialized();
        if (string.IsNullOrWhiteSpace(snapshot))
            throw new ArgumentException("键位快照不能为空", nameof(snapshot));

        var parts = snapshot.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts[0] != KeymapVersion)
                return 0;

        var desired = new SortedDictionary<int, HotkeyKey>();
        for (var i = 1; i < parts.Length; i++)
        {
            var pair = parts[i].Split('=', 2);
            if (pair.Length != 2
                || !int.TryParse(pair[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var commandId)
                || !_commands.ContainsKey(commandId))
                continue;

            var value = pair[1].Split(':', 2);
            if (value.Length != 2
                || !int.TryParse(value[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var modifiers)
                || !int.TryParse(value[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var keyCode))
                continue;

            var key = new HotkeyKey((UIKey)keyCode, (HotkeyModifiers)modifiers);
            if (!IsValidKey(key))
                continue;

            desired[commandId] = key;
        }

        var applied = 0;
        foreach (var pair in desired)
        {
            if (Rebind(pair.Key, pair.Value, HotkeyConflictPolicy.Swap))
                applied++;
        }

        return applied;
    }

    /// <summary>进入游戏内键位捕获：暂停普通过按键派发，把下一次主键与当前修饰键组合交给回调。</summary>
    public static void BeginCapture(Action<HotkeyKey> onCaptured, Action? onCancel = null)
    {
        EnsureInitialized();
        ArgumentNullException.ThrowIfNull(onCaptured);
        _captureOnCaptured = onCaptured;
        _captureOnCancel = onCancel;
        _captureActive = true;
    }

    /// <summary>结束当前捕获；notifyCancel 为 true 时触发取消回调。</summary>
    public static void CancelCapture(bool notifyCancel = false)
    {
        if (!_captureActive)
            return;
        var onCancel = _captureOnCancel;
        _captureActive = false;
        _captureOnCaptured = null;
        _captureOnCancel = null;
        if (notifyCancel)
            InvokeCaptureCallback(onCancel);
    }

    /// <summary>清除可能残留的修饰键按下状态（失焦丢失 KeyUp 后的降级入口）。</summary>
    public static void ResetModifiers() => _pressedModifierKeys.Clear();

    /// <summary>格式化键位组合为可读文本（供地图 UI 显示，非本地化）。</summary>
    public static string FormatKey(HotkeyKey key)
    {
        var parts = new StringBuilder();
        if (key.Modifiers.HasFlag(HotkeyModifiers.Control))
            parts.Append("Ctrl+");
        if (key.Modifiers.HasFlag(HotkeyModifiers.Shift))
            parts.Append("Shift+");
        if (key.Modifiers.HasFlag(HotkeyModifiers.Alt))
            parts.Append("Alt+");
        parts.Append(key.Key);
        return parts.ToString();
    }

    /// <summary>测试隔离：取消事件订阅并清空全部状态。</summary>
    internal static void ResetForTests()
    {
        if (_initialized)
        {
            UIInput.KeyDown -= HandleKeyDown;
            UIInput.KeyUp -= HandleKeyUp;
            _initialized = false;
        }

        Clear();
    }

    private static void HandleKeyDown(UIKeyEvent keyEvent)
    {
        var key = keyEvent.Key;
        if (IsModifierKey(key))
        {
            _pressedModifierKeys.Add(key);
            return;
        }

        // 按住或系统重复 KeyDown 不重复发送命令，等 KeyUp 释放后再触发。
        if (!_pressedMainKeys.Add(key))
            return;

        var combo = new HotkeyKey(key, CurrentModifiers());
        if (_captureActive)
        {
            if (key == UIKey.Escape && combo.Modifiers == HotkeyModifiers.None)
            {
                CancelCapture(notifyCancel: true);
                return;
            }

            var onCaptured = _captureOnCaptured;
            _captureActive = false;
            _captureOnCaptured = null;
            _captureOnCancel = null;
            InvokeCaptureCallback(() => onCaptured?.Invoke(combo));
            return;
        }

        if (_keyToCommand.TryGetValue(combo, out var commandId))
            SendCommand(keyEvent.PlayerIndex, commandId);
    }

    private static void HandleKeyUp(UIKeyEvent keyEvent)
    {
        if (IsModifierKey(keyEvent.Key))
        {
            _pressedModifierKeys.Remove(keyEvent.Key);
            return;
        }

        _pressedMainKeys.Remove(keyEvent.Key);
    }

    private static void SendCommand(int playerId, int commandId)
    {
        var data = SyncHelper.Encode("hotkey", SyncHelper.EncodeInt(playerId), SyncHelper.EncodeInt(commandId));
        UISyncBridge.Send(SyncPrefix, data);
    }

    private static void OnSync(string data)
    {
        if (!SyncHelper.TryDecode(data, out var fields) || fields.Length < 3 || fields[0] != "hotkey")
            return;
        if (!SyncHelper.TryDecodeInt(fields[1], out var playerId)
            || !SyncHelper.TryDecodeInt(fields[2], out var commandId))
            return;

        if (!_commands.TryGetValue(commandId, out var entry))
        {
            if (_warnedUnknownCommands.Add(commandId))
                Console.WriteLine($"[HotkeyHelper] 未注册的热键命令 commandId={commandId}");
            return;
        }

        entry.Handler(new HotkeyCommandContext(commandId, playerId));
    }

    private static HotkeyModifiers CurrentModifiers()
    {
        var modifiers = HotkeyModifiers.None;
        if (_pressedModifierKeys.Contains(UIKey.Control))
            modifiers |= HotkeyModifiers.Control;
        if (_pressedModifierKeys.Contains(UIKey.Shift))
            modifiers |= HotkeyModifiers.Shift;
        if (_pressedModifierKeys.Contains(UIKey.Alt))
            modifiers |= HotkeyModifiers.Alt;
        return modifiers;
    }

    private static bool IsModifierKey(UIKey key)
        => key is UIKey.Shift or UIKey.Control or UIKey.Alt;

    private static void ValidateCommand(int commandId, Action<HotkeyCommandContext> handler)
    {
        if (commandId <= 0)
            throw new ArgumentOutOfRangeException(nameof(commandId), "commandId 必须为正整数");
        ArgumentNullException.ThrowIfNull(handler);
    }

    private static void ValidateKey(HotkeyKey key)
    {
        if (!IsValidKey(key))
            throw new ArgumentOutOfRangeException(nameof(key), $"非法键位组合：{FormatKey(key)}");
    }

    private static bool IsValidKey(HotkeyKey key)
    {
        if (!Enum.IsDefined(key.Key) || IsModifierKey(key.Key))
            return false;
        var raw = (int)key.Modifiers;
        return raw >= 0 && (raw & ~(int)(HotkeyModifiers.Shift | HotkeyModifiers.Control | HotkeyModifiers.Alt)) == 0;
    }

    private static void InvokeCaptureCallback(Action? callback)
    {
        try
        {
            callback?.Invoke();
        }
        catch (Exception exception)
        {
            Console.WriteLine($"[HotkeyHelper] 热键捕获回调异常: {exception.Message}");
        }
    }
}
