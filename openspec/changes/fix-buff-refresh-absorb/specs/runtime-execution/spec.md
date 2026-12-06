## ADDED Requirements

### Requirement: 控制 Buff 刷新遵守无敌与免疫吸收
刷新已存在的控制类 Buff（`RefreshDuration` / 叠层刷新）时，贡献值 SHALL 与首次施加一致地经过吸收判定：目标处于无敌或对应免疫期间时贡献为 0；解除后再次刷新 SHALL 恢复为配置值。吸收只影响写入的贡献，MUST NOT 改变 Buff 的持续时间与层数语义；贡献值未变化时 MUST NOT 打 `AttrDirty`。

#### Scenario: 无敌期间施加
- **WHEN** 目标处于无敌，施加控制 Buff
- **THEN** Buff 贡献为 0

#### Scenario: 解除无敌后刷新
- **WHEN** 无敌解除，再次施加/刷新同一个控制 Buff
- **THEN** 贡献更新为配置值

#### Scenario: 无敌期间刷新
- **WHEN** 目标重新进入无敌，再次刷新同一个控制 Buff
- **THEN** 贡献回到 0，无敌结束后不产生延迟控制
