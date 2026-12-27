# 提案：UI 键盘输入改为事件驱动（字符串函数名注册）

## 元信息

- **Change ID**：`event-driven-ui-keyboard`
- **提案等级**：`light`
- **复盘强度**：`R2 Targeted`（技术正确性 + 原生/宿主边界）
- **状态**：待审核
- **创建**：2026-12-28
- **来源**：键盘输入机制复核（用户要求重试事件驱动）

## Why

当前键盘输入是 Async tick 轮询 `DzIsKeyDown` 94 键（20ms 采样）。轮询有 20ms 采样精度与每 tick 94 次原生调用开销；事件驱动在体验与开销上更优。

KKWE 客户端对照实验（`DzTriggerRegisterKeyEventByCode` 与字符串版 `DzTriggerRegisterKeyEvent`）：在 JASS trigger action 内注册后，只有**真实 trigger + 字符串函数名版** `DzTriggerRegisterKeyEvent(trigger, key, status, false, funcName)` 的回调生效（A 键按下/松开产生 `EV-STR-DOWN`/`EV-STR-UP`）；`ByCode` + `DzAction` 与 `ByCode` + 匿名 `Action` 回调均未触发。

## What Changes

1. **具名 JASS 函数名暴露**：`War3` 新增内部方法把 `Action` 创建/复用具名 JASS 函数并返回函数名（复用既有具名函数与委托缓存，避免宿主函数表上限）。
2. **UIInput 按键注册改为事件驱动**：
   - 可用性探测改为 `DzTriggerRegisterKeyEvent`、`DzGetTriggerKey`、`DzGetTriggerKeyPlayer`、`DzIsWindowActive`、`DzIsChatBoxOpen`。
   - `EnableKeyEvents=true` 时在 JASS trigger action 执行上下文中创建按键 trigger，并用两个固定函数名（按下/松开）为 94 键注册：`status=1` / `status=0`、`sync=false`；不使用 `DzTriggerRegisterKeyEventByCode`。
   - 原生回调只在窗口激活且聊天框未打开、触发键码有效时读取键码/玩家并写入 `UIInputQueue`（不直接派发、不写 ECS）。
   - 移除 Async tick 轮询 `PollKeys` 与键状态数组；保留 `UIInput.IsKeyDown`（修饰键/组合键即时查询）。
3. **回归**：更新按键回归断言为事件驱动路径（源码断言注册形态与过滤），保留既有派发/过滤/异常隔离/键码表/`IsKeyDown` 回归；客户端 KKWE 验证按键、聊天框与失焦过滤。

## Non-Goals

- 不改鼠标/滚轮/窗口缩放事件注册。
- 不改 `KeyDown/KeyUp` 派发模型、`UIKey`/`UIKeyEvent`、`IsKeyDown`。
- 不恢复 `DzTriggerRegisterKeyEventByCode`/匿名回调；不实现 long press。
- 不改为 Win32 硬件输入。

## Capabilities

### Modified Capabilities

- `ui-control`：按键事件开启后改为字符串函数名版 `DzTriggerRegisterKeyEvent` 事件驱动注册与窗口/聊天框过滤；移除轮询采样要求。

## Impact

| 区域 | 影响 |
|---|---|
| `War3Frame/` | `UIInput`、`War3`/`JassVM.Native`（函数名暴露与缓存） |
| `War3Frame.Generator/` | 不受影响 |
| `FrameBuild/`、`CSharpWar3Frame/` | 不受影响 |
| `Projects/Regression/` | 更新按键路径回归断言 |
| `Projects/test` | 客户端验证用临时代码（验证后清理） |

## 验收标准

1. KKWE 客户端 `EnableKeyEvents=true`：按 A 一次产生 `KeyDown` + `KeyUp`（键码 65、玩家 0）；不崩溃。
2. 窗口失焦或聊天框打开时不产生按键事件；恢复后不补发。
3. `UIInput.IsKeyDown` 仍可用且原生缺失安全返回。
4. Debug/Release 全量回归通过（基线 256/256）；`openspec validate event-driven-ui-keyboard --strict` 与 `--all --strict` 通过。
5. 客户端日志区分初始化/按键路径/未验证项。

## 风险与回滚

- 字符串函数名注册依赖先执行 JASS trigger action 上下文；实现按实验路径固定在 trigger action 内创建 trigger 并注册。
- 94 键共用 2 个具名 JASS 函数（按下/松开），避免 94×2 具名函数上限问题。
- 若某宿主不提供 `DzTriggerRegisterKeyEvent` 字符串版，探测失败即跳过按键组并输出诊断。
- 回滚：恢复上一个提交的轮询 `PollKeys` 实现（`a595cac` 归档前的 `UIInput` 轮询逻辑）。
