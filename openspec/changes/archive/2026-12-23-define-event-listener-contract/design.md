# 设计：事件监听系统契约（D4）

## 标记与契约

- 新增 `EventListenerSystemAttribute`（命名空间 `War3Frame.Systems`），仅允许标注在框架程序集内的 `BaseSystem` 子类上。
- 该标记**只用于生成器编译期诊断**：不写运行时元数据、不改变 `[SystemRegister]` 生成的注册顺序或 `TimedSystemRoot` 调度，也不参与事件匹配。运行时行为仍完全由系统类型和 `[SystemRegister(SystemKind.Interval, order)]` 决定。
- 未标记的系统不会被生成器自动识别为事件监听系统（生成器不知道哪些组件是事件组件）；现有监听系统通过代码审查/`AGENTS.md` 约定补齐标记。
- 带该标记的系统必须同时满足：
  1. `[SystemRegister(SystemKind.Interval, order)]` 且 `order < 132`；
  2. 类型不得实现 `ITimedSystem`（避免声明自定义正间隔或误用 Immediate 计时接口）。
- `EventCleanupSystem` order 132 是清理边界；监听系统与它使用同一 Root 默认节拍，因此事件在同一轮 Root.Update 中先被监听系统看到、再由 132 清理。

## 生成器诊断

- `SystemGenerator` 在收集 `[SystemRegister]` 系统时检查 `[EventListenerSystem]`：
  - 非 `Interval` → 报错；
  - `order >= 132` → 报错；
  - 实现 `ITimedSystem` → 报错；
  - 带 `[EventListenerSystem]` 却未带 `[SystemRegister]` → 报错；
  - 报错位置为类型声明位置，且不输出该系统的 `Root.Add` 注册。
- 复用现有 `WFGEN003`（Invalid system registration）并在消息中指明 `EventListenerSystem` 原因，避免新增发布规则元数据。

## 现有监听系统清单（实施时逐个核对）

- `KillRewardSystem`（order 126，UnitDiedEvent）
- `AbilityPassiveTriggerSystem` / `AbilityPassiveDeathSystem`（order 130）
- 事件相关 `ItemSystem`（order 131）
- `TriggerSystem`（order 131，TriggerEventMarker）

`EventCleanupSystem` 是清理边界，不标注为监听系统。

## 测试计划

- 生成器回归：合法标记通过；缺标记、Immediate、order ≥ 132、实现 ITimedSystem 分别报错且不生成注册。
- 运行时回归：构造两轮 tick，确认监听系统与 EventCleanupSystem 同轮执行，事件不丢失。
- 现有全部 `runtime` / `correctness` 回归保持通过。
