# 设计：add-ui-keyboard-input（Async 轮询）

## 1. 绑定与可用性

- `DzApi.DzIsChatBoxOpen()`：读取原生聊天框状态。
- 保留 `DzApi.DzTriggerRegisterKeyEventByCode` 既有公开签名与 null-trigger 重载供外部兼容，但 `UIInput` 自身不调用。
- `UIInput.RegisterNative` 探测按键可用性：`DzIsKeyDown`、`DzIsWindowActive`、`DzIsChatBoxOpen` 三者都存在才置 `_keyPollAvailable = true`；任一缺失输出诊断并跳过按键轮询。

## 2. 轮询（`UIInput.PollKeys`）

每次 `UIInput.Pump`（Async tick）入口调用 `PollKeys()`：

```csharp
if (!_keyPollAvailable || !EnableKeyEvents || !UIRuntime.NativeReady) return;
if (!DzApi.DzIsWindowActive() || DzApi.DzIsChatBoxOpen())
{
    Array.Clear(_keyStates, 0, _keyStates.Length);
    return;
}
var player = LocalPlayerIndex();
var time = Game.AsyncTime;
for (var i = 0; i < KeyCodes.Length; i++)
{
    var down = DzApi.DzIsKeyDown(KeyCodes[i]);
    if (down == _keyStates[i]) continue;
    _keyStates[i] = down;
    UIInputQueue.Enqueue(new UIRawInput(
        down ? UIRawKind.KeyDown : UIRawKind.KeyUp,
        0, 0, player, 0, KeyCodes[i], time));
}
```

- 键表沿用 xlik `keyboard.lua` 的 94 键。
- 边沿检测：false→true 生成 `KeyDown`，true→false 生成 `KeyUp`；按住不重复触发 `KeyDown`。
- 窗口失焦/聊天框打开时清空按下状态且不入队，不补发松开事件。
- 轮询与按键事件入队都在 Async tick；不调用 `DzTriggerRegisterKeyEventByCode`。

## 3. 派发模型

```csharp
public enum UIKey { /* 94 键，值与虚拟键码一致 */ }

public sealed class UIKeyEvent
{
    public UIKey Key { get; }
    public int RawKeyCode { get; }
    public int PlayerIndex { get; }
    public float Time { get; }
}

UIContext:
    public event Action<UIKeyEvent>? KeyDown;
    public event Action<UIKeyEvent>? KeyUp;

UIInput（默认上下文门面）:
    public static event Action<UIKeyEvent>? KeyDown { add/remove }
    public static event Action<UIKeyEvent>? KeyUp { add/remove }
```

`UIInput.Pump` 处理队列中的 `KeyDown/KeyUp`：
- 仅本地玩家输入通过，非本地丢弃。
- 通过派发根所属 `UIContext` 的 `KeyDown`/`KeyUp` 事件派发，携带 `Key`、`RawKeyCode`、`PlayerIndex`、`Time`。
- 回调异常捕获并记录，不中断同批后续输入。
- 无根或根销毁时沿用现有丢弃逻辑。

## 4. 轮询查询

`UIInput.IsKeyDown(UIKey)` / `IsKeyDown(int)`：仅在 `UIRuntime.NativeReady` 且 `DzIsKeyDown` 可用时调用原生函数，否则返回 `false`；用于修饰键/组合键即时判断。

## 5. 具名回调缓存（附带修复）

`JassVM.Native.CreateNamedNativeCode` 按委托缓存已创建的具名 JASS 函数 Id：同一委托只创建一次具名函数，避免批量 DzAction 注册撞上宿主函数表上限（实测 ~64 个）。

## 6. 客户端验证设计

- KKWE 客户端设置 `EnableKeyEvents=true`，日志记录 `KeyDown/KeyUp` 的键码与时间。
- 按 `A`、松开产生一次 `KeyDown` + 一次 `KeyUp`（键码 65）；修饰键可经 `IsKeyDown` 查询。
- 打开聊天框或窗口失焦后按键不产生事件；恢复后不补发。
- 两人联机时按键只在本机派发，经 `UISyncBridge` 提交的同步请求在双端一致执行。
- JIT 与 Release 各验证一次；临时验证代码用完清理。
