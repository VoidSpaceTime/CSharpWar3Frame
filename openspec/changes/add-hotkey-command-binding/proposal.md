# 提案：快捷键命令绑定与玩家自定义热键（含修饰键组合）

## 元信息

- **Change ID**：`add-hotkey-command-binding`
- **提案等级**：`light`（新增公开 Helper + 行为规格 + 回归断言）
- **状态**：待用户审核批准
- **创建**：2026-12-28
- **来源**：xlik 对比 P0-2：技能/物品快捷键绑定；当前只有 `UIInput` 原始按键事件，地图需要自行实现按键 → 同步 → 全员执行

## Why

框架已有事件驱动键盘输入（`UIInput.KeyDown/KeyUp`，本地玩家过滤）和同步通道（`UISyncBridge`），但缺少地图可直接使用的快捷键命令层：

- 地图作者需要为技能/物品/界面动作绑定键位，并保证按键只在本地触发一次、动作在所有客户端同步 tick 执行；
- 直接监听 `UIInput.KeyDown` 并在回调里写 `CastRequest` / `ItemHelper.RequestUse` 会违反多人锁步：只有本地客户端写了 ECS 请求，其他客户端无状态；
- 玩家需要在游戏内自定义热键（改键、恢复默认、导入/导出键位），且不同玩家键位不同不能造成联机不同步；
- 玩家常需要组合键（`Ctrl/Shift/Alt + 主键`）避免与大量单键快捷键冲突；键位数据结构从一开始就应支持修饰键，否则后续改键位格式/API/捕获 UI 会造成破坏性变更。

## What Changes

1. 新增 `War3Frame/Src/Helpers/HotkeyHelper.cs`：
   - `HotkeyModifiers`（Flags）：`None`、`Shift`、`Control`、`Alt`；`HotkeyKey`（只读结构）：主键 `UIKey` + `HotkeyModifiers`；`HotkeyCommandContext`：`CommandId`、`SenderPlayerId`。
   - 命令注册（`Register` / `Bind`）：以 `HotkeyKey defaultKey`（另提供单 `UIKey` 便利重载，等价 `Modifiers=None`）、正整数 `commandId`、`Action<HotkeyCommandContext> handler` 登记命令；`commandId` 全局唯一。
   - **本地键位表与默认键位分离**：同步消息只携带 `commandId`，不携带键位，因此每个客户端可在本地独立改键，不影响其他玩家，也不会导致锁步差异。
   - 组合键：同一主键可绑定不同修饰键组合（如 `Q` 与 `Ctrl+Q` 可并存）；比较包含主键与修饰键集合，忽略按下顺序；重复绑定判定按完整组合判断。
   - 本地改键 API：
     - `bool Rebind(int commandId, HotkeyKey newKey, HotkeyConflictPolicy conflictPolicy = Reject)`；键位冲突支持 `Reject`（拒绝）与 `Swap`（与占用该组合的命令互换键位）。
     - `ResetKeymap(int commandId)`、`ResetAllKeymaps()`。
     - `TryGetKey(int commandId, out HotkeyKey key)`、`TryGetCommand(HotkeyKey key, out int commandId)`。
   - 游戏内改键 UI 支持：
     - `BeginCapture(Action<HotkeyKey> onCaptured, Action? onCancel = null)` / `CancelCapture()`：进入本地捕获模式，暂停普通命令派发；下一次非修饰键本地 KeyDown 作为主键，并带上当前按住的修饰键组成 `HotkeyKey` 交给回调（不触发绑定命令）；单独按 `Esc` 取消并触发 `onCancel`；仅按修饰键不结束捕获。
   - 本地修饰键状态：由本地 `UIKey.Shift/Control/Alt` 的 KeyDown/KeyUp 事件维护；失焦/异常导致 KeyUp 丢失时按已知边界处理（下一非组合键按下前可手动 `ResetModifiers` 或重新捕获时清空）。
   - 键位持久化辅助（框架不做存档系统，只提供快照给地图自行保存）：
     - `string ExportKeymap()` / `int ImportKeymap(string snapshot)`：稳定文本格式（版本 + `commandId=修饰位:主键码` 列表）导出/导入本地键位；未知 commandId 忽略并返回统计。
   - 监听本地 `UIInput.KeyDown` / `KeyUp`：按下时只处理本地玩家事件，按住重复 keydown 去重；命中绑定后发送 `UISyncBridge` 前缀 `hky` 消息 `hotkey|<playerId>|<commandId>`，不在按键回调里直接写 ECS 或调用原生。
   - `UISyncBridge.Consume("hky", ...)` 接收并解码；在同步 tick 查本地命令表并调用对应 `handler(context)`（所有客户端一致执行）；未知命令忽略并输出一次诊断；异常由现有 `UISyncBridge` 隔离。
   - 注册/处理器在 `War3Init` 前或后均可完成（`UISyncBridge` 原生前缀在 `Activate` / 初始化后补注册）。
2. 回归断言（`Projects/Regression/BacklogRuntimeRegression.cs`）：本地按键单次触发、按住重复抑制、远程玩家输入过滤、同步消息分发、未知命令忽略、重复 commandId 拒绝、Unbind/Clear/Rebind 生效、改键后新键触发/旧键不触发、单键与修饰键组合并存、冲突 Reject/Swap、Reset 恢复默认、Capture 捕获含修饰键/Esc 取消/暂停派发/仅按修饰键不结束、Export/Import 往返、非法参数校验。
3. `README.md`：使用要点补充快捷键命令绑定、组合键与游戏内改键示例；不改变既有 `UIInput`/`UISyncBridge` 行为。

## Non-Goals

- 不支持多主键序列（chord/宏，如 `Q→W` 连招计时）；只支持 `修饰键 + 单个主键`。
- 不支持 Windows/Meta 键作为修饰键（仅 Shift/Control/Alt；避免宿主系统键冲突）。
- 不实现“当前选中单位”自动追踪、技能/物品槽自动热键接线或目标选择光标（后续再基于本命令层组合）。
- 不实现持久化/存档系统；只提供键位快照，地图自行用平台存档或本地配置保存。
- 不引入 Win32 输入、不改变键盘/指针事件注册路径、不改变同步传输格式或前缀限流规则。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/Src/Helpers/HotkeyHelper.cs`（新增） | 快捷键命令绑定、组合键、本地键位表、捕获与快照 |
| `Projects/Regression/BacklogRuntimeRegression.cs` | 新增回归断言 |
| `README.md` | 使用要点示例 |
| 其余项目 | 不受影响 |

## 验收标准

1. `dotnet build Projects/test/test.csproj -c Debug` 与 SDK Debug/Release 全量回归通过（计数以实际为准）。
2. 回归覆盖：按下绑定键仅触发一次同步命令；按住重复不重复发送；远程玩家按键忽略；收到命令消息后 handler 在同步解析系统执行且 sender/commandId 正确；Unbind/Clear/Rebind/Reset/Import/Export/Capture 按规格工作；修饰键组合与单键区分正确。
3. 真实双客户端 LAN 验证（可选，若执行）：两端可各自改键（含不同修饰键组合）；一端按绑定组合，两端 handler 均执行并日志一致。
4. `openspec validate add-hotkey-command-binding --strict` 通过。

## 风险与回滚

- 绑定 handler 由地图代码在所有客户端注册一致，否则未注册客户端会忽略未知命令（记录诊断）；文档明确要求。
- 修饰键可能与 War3 自带行为重叠：`Alt` 可能触发血条显示/菜单、`Ctrl/Shift` 可能触发队伍/队列操作；框架不屏蔽游戏原生快捷键，地图默认键位应实测规避。
- 键按住重复以 `KeyDown/KeyUp` 边沿抑制；窗口失焦时框架会过滤按键事件，极端丢失 KeyUp/修饰键状态的风险通过重新捕获/恢复默认作为降级路径。
- 键位仅本地保存，换客户端需导入快照恢复；框架不承诺跨平台自动同步键位。
- 回滚：删除 `HotkeyHelper.cs` 及对应回归/文档段落。
