# 提案：补齐 UI 键盘输入（Async 轮询派发）

## 元信息

- **Change ID**：`add-ui-keyboard-input`
- **提案等级**：`full`
- **复盘强度**：计划 `R2 Targeted`（技术正确性 + 原生/联机边界）
- **状态**：实施中（SDK 已实施，待客户端与联机验证）
- **创建**：2026-12-27
- **来源**：`production-readiness` P1（多人联机 + 需要键盘操作）
- **已确认**：目标宿主为 KKWE；首版不做 long press；实测后改为 Async tick 轮询 `DzIsKeyDown`

## Why

当前 `UIInput` 只完成键盘事件的基础设施（`UIRawKind.KeyDown/KeyUp`、`UIRawInput.Key`、`EnableKeyEvents`），但：

1. `UIInput.Pump` 会直接跳过 `KeyDown/KeyUp`，按键不会派发到任何项目代码。
2. 旧 `RegisterKeys` 为每个按键/状态创建 `JTrigger` 并 `HandleAdd`、传 `sync=true`；在 YDWE 1.27 上实测 `DzTriggerRegisterKeyEventByCode` 直接触发 `0xc0000005`（见 `fix-ui-key-event-optin`）。
3. 项目需要键盘热键（技能/物品/菜单/ESC），多人联机地图还需要按键只触发本地客户端，再经 `UISyncBridge` 提交同步意图。

## xlik 实现与 KKWE 实测结论

只读核对 `C:/Games/xlik`：

- `library/common/keyboard.lua`：94 键键码表，并用 `DzIsKeyDown` 做按下/组合键查询。
- `projects/11test`、`.tmp/_local/demo/map/projects/setup.lua`：`DzTriggerRegisterKeyEventByCode(null, key, isPress, false, callback)`，回调内读 `DzGetTriggerKey()` / `DzGetTriggerKeyPlayer()`，先检查 `DzIsWindowActive()` / `DzIsChatBoxOpen()`。

在 KKWE 客户端实测（含逐种注册方式对比）发现：

- `DzIsKeyDown` 轮询稳定可用（按下/松开可靠变化）。
- `DzTriggerRegisterKeyEventByCode`（null trigger / 真实 trigger / 不同 sync）与字符串版 `DzTriggerRegisterKeyEvent` 的回调在干净构建下均未触发；只有一次复杂组合构建触发过大量回调，无法稳定复现。
- 具名 JASS 回调还存在宿主函数表上限问题（64 个）。按 `CreateNamedNativeCode` 增加按委托缓存后注册不再崩溃。

结论：**键盘输入改为 Async tick 轮询 `DzIsKeyDown`**，不调用任何按键原生注册 API。既规避 YDWE 1.27 的 `0xc0000005`，也避开 KKWE 回调注册不稳定的问题。

## What Changes

1. **绑定层**：新增 `DzApi.DzIsChatBoxOpen()`（供窗口/聊天框过滤）。
2. **按键轮询**（`UIInput`）：
   - `EnableKeyEvents` 默认仍 `false`，项目在初始化前显式开启。
   - `RegisterNative` 探测 `DzIsKeyDown`、`DzIsWindowActive`、`DzIsChatBoxOpen` 三项可用性；任一缺失跳过按键轮询并输出诊断。
   - 每次 `UIInput.Pump`（Async tick）调用 `PollKeys()`：窗口未激活或聊天框打开时清空按下状态且不补发事件；否则遍历 xlik 94 键码调用 `DzIsKeyDown`，仅在状态边沿（false→true 生成 `KeyDown`，true→false 生成 `KeyUp`）入队 `UIRawInput`。
   - 不调用 `DzTriggerRegisterKeyEventByCode` / `DzTriggerRegisterKeyEvent`，不创建按键 trigger 或句柄。
3. **按键派发**：
   - `UIInput.Pump` 不再跳过 `KeyDown/KeyUp`；过滤本地玩家后通过 `UIContext` 派发。
   - 新增 `UIKey`（94 键枚举）与 `UIKeyEvent`（`Key`、`RawKeyCode`、`PlayerIndex`、`Time`）。
   - `UIContext` 新增 `KeyDown` / `KeyUp` 事件；`UIInput` 提供默认上下文的同名静态门面。
   - 按键回调在 Async tick 执行，不得直接改 `Game.Store`（延续 Sync/Async 契约，经 `UISyncBridge` 等队列提交同步意图）。
4. **轮询辅助**：`UIInput.IsKeyDown(UIKey)` / `IsKeyDown(int)` 通过 `DzIsKeyDown` 查询当前按下状态（含修饰键组合），原生不可用时返回 `false`。
5. **测试与验证**：SDK 回归覆盖派发、本地玩家过滤、异常隔离、无根丢弃、键码表对齐与轮询路径断言；目标 KKWE 客户端验证 `EnableKeyEvents=true` 下按/放键产生 `KeyDown/KeyUp`、窗口失焦/聊天框过滤；多人场景复验按键只影响本地并经同步队列一致执行。

## Non-Goals

- 不做文本输入框（EditBox 文本编辑）或输入法（IME）。
- 不做键盘焦点导航（Tab 切控件、方向键移动焦点）；`Focused` 仍按当前鼠标焦点语义。
- 不改鼠标/滚轮/窗口缩放注册路径；保留 `DzApi.DzTriggerRegisterKeyEventByCode` 公开方法兼容旧调用，但框架自身不使用。
- 不修改 YDWE/KKWE 本体或 JAPI 实现。
- 暂不实现 xlik 的长按（long press）状态机；调用方可基于 `KeyDown/KeyUp` 的时间自行组合。
- OS 键重复（按住连发）不产生重复 `KeyDown`；组合键直接查 `IsKeyDown`。

## Capabilities

### New Capabilities

- 无（归属已有 `ui-control`）。

### Modified Capabilities

- `ui-control`：键盘输入默认关闭、显式开启后通过 Async tick 轮询 `DzIsKeyDown` 生成边沿事件；定义键位范围、窗口/聊天框过滤、本地玩家过滤与 `UIContext`/`UIInput` 按键派发接口。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `DzApi`、`UIInput`、`UIContext`、新增 `UIKey`/`UIKeyEvent`；`JassVM/Native.cs` 具名回调缓存 |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/Regression/` | 新增按键派发、过滤与轮询路径回归 |
| `Projects/test` / 目标地图 | 需键盘时在 `War3Init` 前设置 `UIInput.EnableKeyEvents = true` |
| `Vendor/`、模型/资源 | 不受影响 |

## 验收标准

1. `EnableKeyEvents=true` 在 KKWE 客户端不调用按键注册 API、不崩溃；按/放键产生 `KeyDown/KeyUp` 事件。
2. 本地按键按下/松开携带 `Key`/`RawKeyCode`/`PlayerIndex`/`Time` 派发；非本地玩家输入被丢弃。
3. 窗口失焦或聊天框打开时不产生按键事件、不补发。
4. `UIInput.IsKeyDown` 原生可用时返回即时状态，不可用时安全返回 `false` 且不调用无效函数。
5. 新增 SDK 回归通过；全量回归不下降（当前基线 254/254）。
6. `openspec validate add-ui-keyboard-input --strict` 通过。
7. 客户端验证结果按「初始化通过 / 键盘路径通过 / 联机复验」分开记录；未验证项明确保留。

## 风险与回滚

- **采样精度**：Async tick 周期约 20ms，极短点按（<20ms）可能漏检；通常按键按压远长于此。按住不重复触发 `KeyDown` 属预期行为。
- **轮询开销**：每 Async tick 最多 94 次 `DzIsKeyDown` 调用；仅在 `EnableKeyEvents=true` 且窗口激活、聊天框关闭时执行。若实测开销明显，可缩短键表或降频。
- **聊天框过滤依赖**：若宿主缺失 `DzIsChatBoxOpen`，按键轮询整体跳过。
- **回滚**：保持 `EnableKeyEvents=false` 默认即可停用；或回退 `UIInput` 增量改动。
