## ADDED Requirements

### Requirement: Aura 成员进入与离开广播事件
当 `AuraPolicy.emitMembershipEvents` 为 true 时，`AuraBinder` SHALL 在单位成为成员、离开范围、以及发射器释放时分别创建 `AuraEnteredEvent` / `AuraExitedEvent` 事件实体，并挂 `TriggerEventMarker`（`source` = 跟随 owner，无 owner 时为 `default`；`target` = 成员单位）。重复刷新 MUST NOT 重复广播。未开启该策略时 MUST NOT 产生事件。事件实体 SHALL 由 `EventCleanupSystem`（order 132）统一清理。

#### Scenario: 单位进入
- **WHEN** 开启成员事件的发射器首次把单位纳入范围
- **THEN** 产生一个 `AuraEnteredEvent`，携带发射器与单位

#### Scenario: 重复刷新
- **WHEN** 单位已在成员集合中，发射器再次刷新
- **THEN** 不产生新的进入事件

#### Scenario: 离开与释放
- **WHEN** 单位离开范围，或发射器被释放
- **THEN** 各产生一个 `AuraExitedEvent`，未开启事件时不产生任何事件
