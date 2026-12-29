## MODIFIED Requirements

### Requirement: 技能被动连锁有深度上限
技能被动触发 SHALL 读取事件标记的 `chainDepth`：超过 `TriggerChainRules.MaxDepth` 的事件 MUST NOT 触发被动；未超限时 SHALL 以 `chainDepth + 1` 创建被动效果。效果管线由效果实体创建 `DamageRequest` / `HealRequest` / `BuffApplyRequest` 时 SHALL 复制效果实体的 `TriggerChain.depth`，结算系统 SHALL 把请求链深写入下一跳事件标记。`OnDeath` 同样遵守该上限；装备与周期被动从 0 起算；`OnUnequip` SHALL 继承物品卸下/销毁来源的链深，来源链深超过 `MaxDepth` 时 MUST NOT 展开被动效果。

#### Scenario: 超过上限
- **WHEN** 伤害事件链深大于 `MaxDepth`
- **THEN** 被动不触发、不产生新效果

#### Scenario: 边界深度
- **WHEN** 伤害事件链深等于 `MaxDepth`
- **THEN** 被动仍触发并创建链深为 `MaxDepth + 1` 的效果

#### Scenario: 链深传递
- **WHEN** 链深为 3 的伤害事件触发造成伤害的被动
- **THEN** 被动效果实体链深为 4，产生的伤害请求与下一跳事件链深也为 4

#### Scenario: 卸下被动继承来源链深并受限
- **WHEN** 物品因链深为 17 的消耗/销毁被卸下，拥有者配置 `OnUnequip` 被动
- **THEN** 卸下事件保留链深 17，`OnUnequip` 被动不展开新效果；普通销毁链深为 0 时正常触发
