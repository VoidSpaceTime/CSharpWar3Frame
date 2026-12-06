## ADDED Requirements

### Requirement: 技能挂载与移除行为在两条路径上一致
技能装配与移除 SHALL 只有一份共享实现：同步入口（`AbilitySlotHelper.AttachAbilityToSlot` / `RemoveAbilityFromSlot`）与请求工作流（`AbilityAttachRequest` / `AbilityRemoveRequest`）MUST 调用同一实现，MUST NOT 各自复制组件写入逻辑。装配成功时 SHALL 恰好触发一次 `AbilityBehaviorTrigger.OnGranted`；移除成功时 SHALL 恰好触发一次 `AbilityBehaviorTrigger.OnRemoved`。挂载校验失败（单位无 `AbilitySlotContainer`、技能实体无效、槽位越界、槽位被占、技能已归属其他单位）时 MUST NOT 写任何组件；同步入口 SHALL 抛 `InvalidOperationException`，请求工作流 SHALL 忽略失败并删除请求，MUST NOT 中断同批其余请求。

#### Scenario: 同步入口触发 OnGranted
- **WHEN** 技能带 `OnGranted` 行为并调用 `AbilitySlotHelper.AttachAbilityToSlot`
- **THEN** 技能进入槽位，且 `OnGranted` 效果实体被创建一次

#### Scenario: 同步入口触发 OnRemoved
- **WHEN** 已装配技能带 `OnRemoved` 行为并调用 `AbilitySlotHelper.RemoveAbilityFromSlot`
- **THEN** 技能解除归属，且 `OnRemoved` 效果实体被创建一次

#### Scenario: 请求工作流与同步入口等价
- **WHEN** 通过 `AbilityAttachRequest` 装配带 `OnGranted` 行为的技能
- **THEN** 技能进入槽位、`OnGranted` 触发一次、请求实体被删除，行为与同步入口相同
