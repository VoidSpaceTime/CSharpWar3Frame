## REMOVED Requirements

### Requirement: 主 tick 驱动 UI 脏投影

**Reason**: UI 输入与投影属于本地异步表现，不应放在同步主 tick 中执行；改为 Async tick 驱动。
**Migration**: 主 tick 只保留同步逻辑与同步链路；`UIInput.ProjectAll()` 由独立异步 tick 调用，`War3Init` 不再在主 tick 调用 UI 输入或投影。

## ADDED Requirements

### Requirement: 异步 tick 驱动 UI 脏投影

Async tick SHALL 在每个活动 `UIContext` 的根控件存在且原生就绪时调用一次根 `FlushLayout()`，使用本地 `AsyncTime`，即使本 tick 没有任何输入事件；同步主 tick MUST NOT 调用 UI 输入派发或 UI 投影。`FlushLayout` 无脏变化时 MUST 直接返回，不得调用原生 setter；输入派发前仍 SHALL 先执行一次布局刷新以保证命中测试使用最新布局。

#### Scenario: 无输入属性变化

- **WHEN** 在没有鼠标/键盘输入的情况下修改控件 `Position`、`Size`、`Alpha` 或 `Text`
- **THEN** 下一 Async tick 原生投影恰好执行一次
- **AND** 后续无变化 Async tick 不调用任何原生 setter

#### Scenario: 主 tick 不碰 UI

- **WHEN** 同步主 tick 执行
- **THEN** 不调用 `UIInput.Pump` 或 `UIInput.ProjectAll`

#### Scenario: 输入前刷新

- **WHEN** 鼠标事件进入 Async tick 的 `UIInput.Pump`
- **THEN** 派发命中测试前布局已刷新
