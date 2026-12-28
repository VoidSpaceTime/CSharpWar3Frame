# 提案：修复 KKWE 下鼠标/滚轮/移动/窗口缩放原生回调不触发

## 元信息

- **Change ID**：`fix-ui-pointer-native-registration`
- **提案等级**：`light`
- **复盘强度**：`R2 Targeted`（技术正确性 + 原生/宿主边界）
- **状态**：已实施并通过客户端验证，待提交归档
- **创建**：2026-12-28
- **来源**：P3.1/P3.2 真实 OS 鼠标与 resize 回调验证

## Why

KKWE 客户端实测（`InputProbeScenario`：真实 OS 鼠标移动/点击/双击/拖拽/滚轮与窗口 resize）日志除 `INPUT-PROBE-READY` 外没有任何事件，而同一 UI 路径用 `UIInputQueue` 注入点击/按键时事件正常派发。

键盘输入此前也发现 KKWE 下 `DzTriggerRegisterKeyEventByCode` + `DzAction` 回调不触发，而真实 trigger + 字符串函数名版 `DzTriggerRegisterKeyEvent(trigger, key, status, false, funcName)` 在 JASS trigger action 内注册可正常触发。当前 `UIInput` 的鼠标按键/移动/滚轮/窗口缩放仍使用：
- `DzTriggerRegisterMouseEventByCode` / `DzTriggerRegisterMouseMoveEventByCode` / `DzTriggerRegisterMouseWheelEventByCode` / `DzTriggerRegisterWindowResizeEventByCode`
- `DzAction` 具名回调、`sync=true`

与键盘修复前的问题同类，属于目标宿主（KKWE）上的原生事件注册路径缺陷。

## What Changes

1. `UIInput.RegisterNative` 对指针/移动/滚轮/窗口缩放改为与键盘相同的注册方式：
   - 可用性探测改用字符串函数名版 `DzTriggerRegisterMouseEvent`、`DzTriggerRegisterMouseMoveEvent`、`DzTriggerRegisterMouseWheelEvent`、`DzTriggerRegisterWindowResizeEvent`（滚轮仍要求 `DzGetWheelDelta`）。
   - 在 JASS trigger action 上下文中创建真实 trigger，用 `War3.GetOrCreateNamedCodeName(Action)` 的具名回调注册；全部使用 `sync=false`（本地输入，不直接同步到其他玩家）。
   - 保持回调只入队：按键按下/松开/移动/滚轮/缩放仍通过 `UIInputQueue` 向 Async tick 派发。
2. 保留 `DzApi` 既有 ByCode/字符串重载公开 API 兼容，框架自身不再调用 ByCode 系列鼠标/缩放注册。
3. 更新 `ui-control` 规约“UI 原生事件按组独立探测”的描述（字符串函数名注册、trigger action 上下文、`sync=false`）。
4. 临时 `InputProbeScenario` 验证真实 OS 鼠标/滚轮/拖拽/双击与窗口 resize 回调；验证完成后清理临时探针。

## Non-Goals

- 不改 `KeyDown/KeyUp` 派发、`UIInputQueue`、`UIInput.Pump` 或 UI 布局/命中契约。
- 不引入 Win32 原始输入。
- 不改变 `sync=true/false` 在同步协议层的语义。

## Capabilities

### Modified Capabilities

- `ui-control`：指针/移动/滚轮/窗口缩放原生事件注册改为字符串函数名版并在 trigger action 上下文中 `sync=false` 注册。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `Src/Core/UI/UIInput.cs` |
| `Projects/Regression/` | 更新/新增注册路径源码断言 |
| `Projects/test/` | 临时输入探针（验证后清理） |
| `War3Frame.Generator/`、`FrameBuild/`、`CSharpWar3Frame/`、`Vendor/` | 不受影响 |

## 验收标准

1. KKWE 客户端真实 OS 操作产生 `INPUT-MOUSE-DOWN/UP/DOUBLE/WHEEL/DRAG/MOVE` 与 `INPUT-RESIZE` 日志。
2. 客户端 UI 注入回归（垂直切片 `SLICE ui click/key`）与 SDK 全量回归不下降（基线 260/260）。
3. `openspec validate fix-ui-pointer-native-registration --strict` 与 `--all --strict` 通过。

## 风险与回滚

- 与键盘一致，字符串函数名注册依赖 JASS trigger action 上下文；若宿主不执行 bootstrap trigger action，鼠标事件同样静默不注册（键盘已有同类剩余风险）。
- 事件回调在原生线程只读取数据并入队，不直接写 ECS。
- 回滚：恢复 `UIInput` 原来的 ByCode 注册（`DzAction` + `sync=true`）。
