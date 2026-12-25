## ADDED Requirements

### Requirement: UI 事件回调注册复用

同一 `(frame, eventId)` 的 Frame 事件注册 SHALL 复用同一原生派发入口：同模式重复注册 MUST 只更新当前回调而不重复调用原生注册；同步/异步模式变化时 SHALL 重新调用对应原生注册接口。`FrameHelper.Destroy(frame)` SHALL 清理该 frame 的回调绑定。

#### Scenario: 重复注册同一事件

- **WHEN** 对同一 frame 与 eventId 连续两次以相同模式调用 `FrameHelper.OnEvent`
- **THEN** 原生注册接口只调用一次，派发时执行最新回调

#### Scenario: 销毁清理

- **WHEN** 对 frame 调用 `FrameHelper.Destroy`
- **THEN** 该 frame 的回调绑定被移除，后续同 frame 注册会重新注册原生
