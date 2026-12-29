## MODIFIED Requirements

### Requirement: 无 1.27 函数的控制保持事件层响应

对 `Locust`、`Invulnerable`、`Invisible`、`Sorcery`，以及没有单独原生函数的 `CrackFly` 位移，系统 SHALL 继续发布既有的 `ControlStateChangedEvent`（`Pause` 合成位除外），且 MUST NOT 新增原生调用。已有的 `NoAttack`、`Hide`、`Pause` 映射 SHALL 保持不变。`Root`/`NoPath` SHALL 在进入时关闭寻路（`SetUnitPathing(false)`）、解除时恢复（`SetUnitPathing(true)`）；`Root` 另由 `UnitNativeSystem` 的 MoveSpeed compare-sync 投影原生移速 0，解除后恢复 ECS `MoveSpeed` 或捕获的默认基线。`Pause` 合成位额外包含 `AttributeHelper.Freeze`（与 Stun 一致暂停单位）。

#### Scenario: 空分支控制

- **WHEN** 单位收到 `Locust`、`Invulnerable`、`Invisible` 或 `Sorcery` 的 `ControlStateNativeRequest`
- **THEN** 系统删除请求，不调用 `UnitAddAbility`、`PauseUnit` 或 `DzUnitSilence`

#### Scenario: 沉默缺失函数时施法判定仍在

- **WHEN** `Silence` 的原生技能切换未能改变单位命令，但沉默属性有效值仍大于 0
- **THEN** `ControlHelper.CanCast` 仍返回 false

#### Scenario: Root 关闭寻路并投影移速

- **WHEN** 单位进入 `Root` 控制后再解除
- **THEN** 进入时调用 `SetUnitPathing(false)` 且原生移速投影为 0；解除时调用 `SetUnitPathing(true)` 并恢复 ECS `MoveSpeed` 或默认基线

#### Scenario: 状态属性能力走独立投影

- **WHEN** 单位的 `AttributeHelper.Invulnerable` 或 `AttributeHelper.Invisible` 最终值由 0 变正
- **THEN** 由 `UnitAbilityProjectionNativeSystem` 投影原生 `Avul`/`W3FI`，不经 `ControlStateNativeRequest`；`ControlType.Invulnerable`/`ControlType.Invisible` 仍只发事件、不写原生
