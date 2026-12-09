## ADDED Requirements

### Requirement: 技能被动连锁有深度上限
技能被动触发 SHALL 读取事件标记的 `chainDepth`：超过 `TriggerChainRules.MaxDepth` 的事件 MUST NOT 触发被动；未超限时 SHALL 以 `chainDepth + 1` 创建被动效果。效果管线由效果实体创建 `DamageRequest` / `HealRequest` / `BuffApplyRequest` 时 SHALL 复制效果实体的 `TriggerChain.depth`，结算系统 SHALL 把请求链深写入下一跳事件标记。`OnDeath` 同样遵守该上限；装备与周期被动从 0 起算。

#### Scenario: 超过上限
- **WHEN** 伤害事件链深大于 `MaxDepth`
- **THEN** 被动不触发、不产生新效果

#### Scenario: 链深传递
- **WHEN** 链深为 3 的伤害事件触发造成伤害的被动
- **THEN** 被动效果实体链深为 4，产生的伤害请求与下一跳事件链深也为 4
