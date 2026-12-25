# 提案：缓存 UI Frame 事件回调注册

## 元信息

- **Change ID**：`fix-frame-event-callback-cache`
- **提案等级**：`light`
- **复盘强度**：`R1 Focused`
- **状态**：已实施并验证（2026-12-23 用户批准继续处理 backlog）
- **日期**：2026-12-23

## Why

`FrameHelper.OnEvent` / `OnClick` / `OnMouseEnter` / `OnMouseLeave` 每次调用都会传入新的 Action 并调用 `DzFrameSetScriptByCode*`；`JassVM.Native` 对每个 `DzAction` 都追加 `NativeCodeDelegates` 并创建一个新的具名 Jass 函数。UI 初始化/刷新反复注册同一控件事件时，具名 Jass 函数和委托只增不减。`FrameHelper.Destroy` 也没有清理回调绑定。

## What Changes

1. 新增内部 `FrameEventRouter`，按 `(frame, eventId)` 缓存稳定派发委托和当前回调。
2. 同一 `(frame, eventId)` 的同模式重复注册只更新当前回调，不再调用原生注册；同步/异步模式变化时才重新注册。
3. `FrameHelper.Destroy(frame)` 清理该 frame 的回调绑定。
4. `FrameHelper.OnEvent/OnClick/OnMouseEnter/OnMouseLeave` 改走路由器，公开签名不变。
5. 增加编译器回归：重复注册只调用原生一次、回调替换派发最新回调、模式变化才重注册、销毁清理绑定。

## Capabilities

### Modified Capabilities

- `ui-control`：UI Frame 事件注册复用同一原生派发入口，销毁清理绑定。

## Impact

- `War3Frame/`：`Src/Core/UI/FrameHelper.cs`，新增 `Src/Core/UI/FrameEventRouter.cs`。
- `Projects/Regression/`：新增 FrameEventRouter 回归。
- 其他区域不受影响。

## 验收标准

1. 同一 frame/event 同模式重复注册，原生 `DzFrameSetScriptByCode*` 只调用一次，回调取最新值。
2. 同步/异步模式切换会重新调用对应原生注册接口。
3. `FrameHelper.Destroy(frame)` 清理绑定；销毁后同 frame 重新注册会重新原生注册。
4. 全量 SDK 回归与 OpenSpec 严格校验通过。
